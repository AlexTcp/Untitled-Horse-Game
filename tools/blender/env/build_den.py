"""The room with the trophies, where a season ends (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_den.py [-- den_wall den_chair ...]
Axes and shapes: see envkit.py.

A panelled room in winter. `den_wall` is one bay of its long wall, `BAY` metres wide: panels up to `DADO`, and the crown under
the ceiling at `TOP`; what is between them the game hangs with cloth. `den_breast` stands out from it by `DEEP`, with a field
over the mantel for a portrait. `den_hearth` belongs before it (z = 0 is the face of the breast), and `den_grate`,
`den_fender` and `den_irons` have the same middle. `den_window` has its glass left out: the game puts the night there.
`den_curtain` hangs at the left side of a window, its outer edge at x = 0; turned round it is the right one.

Wood has two materials, `Walnut` for boards that stand and `WalnutX` for those that lie, so that the game can let the grain
run along them.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
from envkit import Part, Vector

k.MATERIALS.update({
    "Walnut": ("#6B4127", 0.42, 0.0),
    "WalnutX": ("#6B4127", 0.42, 0.0),
    "Velvet": ("#6E1F2B", 0.92, 0.0),
    "Snow": ("#DCE6F5", 0.95, 0.0),
    "Ash": ("#8B8580", 0.95, 0.0),
    "Shade": ("#F6E7C2", 0.80, 0.0),
    "Berry": ("#B3262B", 0.40, 0.0),
    "Fir": ("#3E6242", 0.85, 0.0),
})

BAY, DADO, TOP = 0.90, 0.86, 3.00
HALF = BAY / 2
BREAST, DEEP = 0.85, 0.30                       # half its width, and how far it stands out
OPEN, HIGH = 0.385, 0.70                        # the opening of the fireplace: half its width, and its height over the slab
SLAB = 0.045
SHELF = 1.21                                    # the top of the mantel


def finish(name, parts, budget, reach=0.5, strength=0.85, floor=True):
    k.shade_by_occlusion(parts, strength, reach=reach, floor=floor)
    k.write(name, parts, budget)


# ------------------------------------------------------------------------------------------------------------ joinery

def rect(part, x0, x1, y0, y1, z, mat, tone=1.0):
    part.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat, tone=tone)


def run(part, x0, x1, section, mat, z=0.0, tone=1.0):
    """A moulding along the wall. section: how far out and how high, from the bottom up."""
    part.sweep([(x0, 0, z), (x1, 0, z)], [(-out, y) for out, y in reversed(section)], mat, ring=False, tone=tone, crease=30)


def around(part, half, deep, section, mat, tone=1.0, back=0.0):
    """The same moulding round three sides of something that stands out from the wall."""
    part.sweep([(-half, 0, back), (-half, 0, deep), (half, 0, deep), (half, 0, back)], [(-out, y) for out, y in reversed(section)], mat, ring=False, tone=tone, crease=30)


def framed(part, x0, x1, y0, y1, section, mat, z=0.0, tone=1.0):
    """A moulding round an opening. section: how far in and how high over z, from the outside in."""
    part.sweep([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [(a, b) for a, b in reversed(section)], mat, up=(0, 0, 1), closed=True, ring=False, tone=tone, crease=30)


def panel(part, rng, x0, x1, y0, y1, z, slope=0.045, mat="Walnut"):
    """A raised panel in a frame whose face is at z."""
    framed(part, x0, x1, y0, y1, [(0.0, 0.0), (0.004, 0.005), (0.010, 0.003), (0.014, -0.006), (0.017, -0.017)], mat, z, 0.96)
    framed(part, x0, x1, y0, y1, [(0.017, -0.017), (0.017 + slope, -0.004)], mat, z, 0.90)
    e = 0.017 + slope
    rect(part, x0 + e, x1 - e, y0 + e, y1 - e, z - 0.004, mat, k.vary(rng, 0.10, 0.03))


CROWN = [(0.002, 2.755), (0.016, 2.759), (0.020, 2.772), (0.014, 2.786), (0.014, 2.822), (0.030, 2.832), (0.046, 2.858), (0.080, 2.892), (0.116, 2.914), (0.124, 2.932), (0.140, 2.938), (0.140, 2.982), (0.002, 2.998)]
SKIRT = [(0.040, 0.002), (0.040, 0.118), (0.035, 0.132), (0.030, 0.146), (0.024, 0.156)]
CHAIR_RAIL = [(0.024, DADO - 0.070), (0.034, DADO - 0.065), (0.040, DADO - 0.052), (0.041, DADO - 0.042), (0.056, DADO - 0.034), (0.061, DADO - 0.020), (0.056, DADO - 0.007), (0.030, DADO), (0.002, DADO)]


def wall():
    rng = k.seeded("den_wall")
    part = Part("Wall")
    z = 0.024
    run(part, -HALF, HALF, SKIRT, "WalnutX", tone=0.88)
    rect(part, -HALF, HALF, 0.156, 0.245, z, "WalnutX", 0.97)
    high = DADO - 0.150
    rect(part, -HALF, HALF, high, DADO - 0.070, z, "WalnutX", 1.0)
    for x0, x1 in ((-HALF, -HALF + 0.045), (-0.045, 0.045), (HALF - 0.045, HALF)):
        rect(part, x0, x1, 0.245, high, z, "Walnut", 0.98)
    for x0, x1 in ((-HALF + 0.045, -0.045), (0.045, HALF - 0.045)):
        panel(part, rng, x0, x1, 0.245, high, z)
    run(part, -HALF, HALF, CHAIR_RAIL, "WalnutX", tone=1.06)
    run(part, -HALF, HALF, CROWN, "WalnutX", tone=1.0)
    finish("den_wall", [part], 420, reach=0.25, strength=0.9)


def breast():
    rng = k.seeded("den_breast")
    part = Part("Breast")
    w, d = BREAST, DEEP
    for s in (-1, 1):
        part._facing([(s * w, 0.0, 0.0), (s * w, 0.0, d), (s * w, 2.76, d), (s * w, 2.76, 0.0)], "Walnut", None, Vector((s, 0, 0)), 0.92)
        a, b = sorted((s * w, s * (OPEN + 0.03)))
        rect(part, a, b, 0.0, 1.24, d, "Walnut", 0.95)
    rect(part, -OPEN - 0.03, OPEN + 0.03, SLAB + HIGH + 0.02, 1.24, d, "WalnutX", 0.95)
    around(part, w, d, SKIRT, "WalnutX", 0.88)
    # Over the mantel: a broad field between two pilasters
    x, low, high = 0.665, 1.335, 2.640
    rect(part, -w, w, 1.24, low, d, "WalnutX", 0.98)
    rect(part, -w, w, high, 2.76, d, "WalnutX", 0.98)
    for s in (-1, 1):
        a, b = sorted((s * w, s * x))
        rect(part, a, b, low, high, d, "Walnut", 0.98)
        a, b = sorted((s * (w - 0.026), s * (x + 0.046)))
        part.box((a, b), (1.300, 1.392), (d + 0.001, d + 0.034), "WalnutX", 0.004, "z", 1.0)
        part.box((a + 0.012, b - 0.012), (1.392, 2.560), (d + 0.001, d + 0.024), "Walnut", 0.003, "zyY", 1.05)
        for i in range(4):
            c = k.lerp(a + 0.012, b - 0.012, (i + 0.5) / 4)
            rect(part, c - 0.0085, c - 0.001, 1.43, 2.52, d + 0.0246, "Walnut", 0.50)
            rect(part, c - 0.001, c + 0.0075, 1.43, 2.52, d + 0.0246, "Walnut", 1.22)
        part.box((a - 0.004, b + 0.004), (2.560, 2.600), (d + 0.001, d + 0.034), "WalnutX", 0.006, "z", 1.08)
        part.box((a - 0.012, b + 0.012), (2.600, 2.632), (d + 0.001, d + 0.044), "WalnutX", 0.006, "z", 1.04)
    framed(part, -x, x, low, high, [(0.0, 0.0), (0.008, 0.016), (0.022, 0.020), (0.036, 0.010), (0.042, -0.004), (0.050, -0.012)], "Walnut", d, 1.06)
    framed(part, -x, x, low, high, [(0.050, -0.012), (0.058, -0.007), (0.064, -0.012)], "Brass", d, 0.95)
    rect(part, -x + 0.064, x - 0.064, low + 0.064, high - 0.064, d - 0.012, "Walnut", k.vary(rng, 0.03, 0.01, 0.92))
    around(part, w, d, CROWN, "WalnutX")
    finish("den_breast", [part], 900, reach=0.35, strength=0.9)


# ----------------------------------------------------------------------------------------------------------- the fire

def hearth():
    rng = k.seeded("den_hearth")
    part = Part("Hearth")
    # The slab, and the bricks behind it
    part.box((-0.86, 0.86), (0.0, SLAB), (0.0, 0.52), "Limestone", 0.010, "yz", 0.86)
    part.face([(-OPEN, SLAB, 0.0), (OPEN, SLAB, 0.0), (0.27, SLAB, -0.42), (-0.27, SLAB, -0.42)], "Slate", tone=0.62)
    top = SLAB + HIGH + 0.10

    def bricks(a, b, count):
        """A wall of them from a to b on the floor plan, seen from the fire."""
        a, b = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1]))
        long = (b - a).length
        way = (b - a) / long
        n = Vector((-way.z, 0, way.x))
        n = n if n.z > 0 else -n
        rows = 12
        for r in range(rows):
            y0, y1 = SLAB + (top - SLAB) * r / rows, SLAB + (top - SLAB) * (r + 1) / rows
            cuts = [0.0] + [min(1.0, (i + (0.5 if r % 2 else 1.0)) / count) for i in range(count)] + ([1.0] if r % 2 else [])
            for c0, c1 in zip(cuts, cuts[1:]):
                if c1 - c0 < 0.02:
                    continue
                # Soot lies thickest over the middle of the back.
                soot = 0.95 - 0.55 * (r / rows) ** 0.7
                p, q = a + way * (long * c0 + 0.004), a + way * (long * c1 - 0.004)
                part._facing([(p.x, y0 + 0.004, p.z), (q.x, y0 + 0.004, q.z), (q.x, y1 - 0.003, q.z), (p.x, y1 - 0.003, p.z)], "Brick", None, n, k.vary(rng, 0.22, 0.04, soot))
        p, q = a - n * 0.006, b - n * 0.006
        part._facing([(p.x, SLAB, p.z), (q.x, SLAB, q.z), (q.x, top, q.z), (p.x, top, p.z)], "Brick", None, n, 0.30)

    bricks((-0.27, -0.42), (0.27, -0.42), 3)
    bricks((-OPEN, 0.0), (-0.27, -0.42), 2)
    bricks((0.27, -0.42), (OPEN, 0.0), 2)
    part.face([(-OPEN, top, 0.0), (-0.27, top, -0.42), (0.27, top, -0.42), (OPEN, top, 0.0)][::-1], "Slate", tone=0.12)
    # Slips of black marble round the opening
    y = SLAB + HIGH
    for s in (-1, 1):
        a, b = sorted((s * OPEN, s * 0.449))
        part.box((a, b), (SLAB + 0.001, y), (0.0, 0.030), "Black", 0.0, "zyY", 1.15)
    part.box((-0.449, 0.449), (y + 0.0005, 0.812), (0.0, 0.030), "Black", 0.0, "zY", 1.15)
    # The legs and the frieze of stone
    for s in (-1, 1):
        a, b = sorted((s * 0.440, s * 0.655))
        part.box((a, b), (SLAB + 0.001, 0.165), (0.0, 0.112), "Limestone", 0.006, "zy", 1.0)
        a, b = sorted((s * 0.450, s * 0.645))
        part.box((a, b), (0.166, 0.800), (0.0, 0.090), "Limestone", 0.004, "zyY", 0.98)
        framed(part, a + 0.030, b - 0.030, 0.215, 0.760, [(0.0, 0.0), (0.006, 0.006), (0.014, 0.005), (0.020, 0.001)], "Limestone", 0.0905, 1.05)
        rect(part, a + 0.050, b - 0.050, 0.235, 0.740, 0.0912, "Limestone", 0.86)
        part.box((a - 0.004, b + 0.004), (0.801, 1.040), (0.0, 0.102), "Limestone", 0.004, "zY", 1.0)
        with part.at((s * 0.5475, 0.920, 0.102), (90, 0, 0)):
            part.lathe([(0.078, 0.0), (0.076, 0.008), (0.066, 0.011), (0.060, 0.005), (0.034, 0.004), (0.030, 0.012), (0.018, 0.018), (0.0, 0.020)], "Limestone", 20, 40, tone=1.04)
    part.box((-0.452, 0.452), (0.813, 1.040), (0.0, 0.086), "Limestone", 0.004, "zxXY", 0.97)
    # A racing plate for luck, with its ends up
    part.box((-0.175, 0.175), (0.835, 1.020), (0.0865, 0.104), "Limestone", 0.005, "z", 1.04)
    shoe = [(0.062 * math.sin(math.radians(a)) * (1.0 if abs(a) < 100 else 0.96), 0.925 - 0.066 * math.cos(math.radians(a)), 0.110) for a in range(-152, 153, 16)]
    part.strap(shoe, 0.022, 0.012, "Brass", up=(0, 0, 1), tone=1.1)
    # The mantel
    around(part, 0.640, 0.090, [(0.008, 1.041), (0.018, 1.048), (0.018, 1.062), (0.034, 1.074), (0.050, 1.098), (0.062, 1.108), (0.062, 1.122)], "Limestone", 1.0)
    for i in range(33):
        x = k.lerp(-0.690, 0.690, i / 32)
        part.box((x - 0.013, x + 0.013), (1.124, 1.150), (0.152, 0.170), "Limestone", 0.0, "zyY", 1.08)
    around(part, 0.640, 0.090, [(0.062, 1.122), (0.062, 1.151)], "Limestone", 0.72)
    around(part, 0.640, 0.090, [(0.062, 1.151), (0.092, 1.152), (0.112, 1.158), (0.128, 1.166), (0.150, 1.167), (0.156, 1.174), (0.156, 1.202), (0.149, SHELF)], "Limestone", 1.05)
    part.face([(-0.789, SHELF, 0.0), (-0.789, SHELF, 0.239), (0.789, SHELF, 0.239), (0.789, SHELF, 0.0)], "Limestone", tone=1.06)
    finish("den_hearth", [part], 2600, reach=0.35, strength=0.85)


def log(part, rng, a, b, r, mat="Bark", cut="Straw", sides=10, tone=1.0):
    """A split of wood from a to b, a little crooked, with both its ends seen."""
    a, b = Vector(a), Vector(b)
    points, scales = [], []
    bend = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * r * 0.28
    for i in range(6):
        t = i / 5
        points.append(tuple(a.lerp(b, t) + bend * (4 * t * (1 - t))))
        scales.append(rng.uniform(0.92, 1.08))
    part.tube(points, r, mat, sides, scales=scales, spin=rng.uniform(0, 30), tone=lambda i, e: k.vary(rng, 0.20, 0.03, tone))
    for p, q, s in ((points[0], points[1], scales[0]), (points[-1], points[-2], scales[-1])):
        out = (Vector(p) - Vector(q)).normalized()
        side = out.cross(Vector((0, 1, 0)) if abs(out.y) < 0.9 else Vector((1, 0, 0))).normalized()
        up = side.cross(out)
        # Growth rings: a pale face, a darker one, and the heart
        for share, lift, shade in ((1.0, 0.0006, 0.72), (0.86, 0.0014, 1.02), (0.58, 0.0020, 0.90), (0.40, 0.0026, 1.02), (0.14, 0.0032, 0.70)):
            ring = [Vector(p) + out * lift + (side * math.cos(2 * math.pi * i / sides) + up * math.sin(2 * math.pi * i / sides)) * r * s * share for i in range(sides)]
            part._facing(ring, cut, [out] * sides, out, shade * tone)


def grate():
    rng = k.seeded("den_grate")
    iron, wood, ash = Part("Dogs"), Part("Logs"), Part("Ash")
    for s in (-1, 1):
        x = s * 0.245
        iron.box((x - 0.013, x + 0.013), (0.118, 0.146), (-0.345, 0.030), "Black", 0.003, "", 0.9)
        iron.tube([(x - 0.062, SLAB + 0.002, 0.040), (x - 0.050, 0.095, 0.036), (x, 0.132, 0.034), (x + 0.050, 0.095, 0.036), (x + 0.062, SLAB + 0.002, 0.040)], 0.011, "Black", 7, up=(0, 0, 1))
        iron.box((x - 0.010, x + 0.010), (SLAB + 0.001, 0.117), (-0.338, -0.316), "Black", 0.0, "yY", 0.8)
        with iron.at((x, 0.130, 0.036)):
            iron.lathe([(0.020, 0.0), (0.024, 0.012), (0.014, 0.024), (0.012, 0.060), (0.020, 0.074), (0.023, 0.098), (0.013, 0.122), (0.011, 0.170), (0.017, 0.178), (0.017, 0.186), (0.012, 0.194), (0.030, 0.216), (0.036, 0.240), (0.030, 0.264), (0.012, 0.282), (0.008, 0.292), (0.0, 0.300)], "Brass", 14, 40, tone=1.05)
    for a, b, r in (((-0.300, 0.196, -0.250), (0.315, 0.190, -0.262), 0.054), ((-0.325, 0.194, -0.128), (0.300, 0.200, -0.140), 0.052), ((-0.290, 0.186, -0.030), (0.310, 0.182, -0.046), 0.044),
                    ((-0.245, 0.282, -0.215), (0.225, 0.300, -0.150), 0.046), ((-0.190, 0.360, -0.180), (0.285, 0.262, -0.085), 0.038)):
        log(wood, rng, a, b, r)
    ash.grid(lambda u, v: (0.33 * (2 * u - 1), SLAB + 0.004 + 0.046 * math.sin(math.pi * u) ** 0.6 * math.sin(math.pi * min(1.0, v * 1.02)) ** 0.7 * (0.8 + 0.2 * math.sin(u * 23 + v * 11)), k.lerp(-0.010, -0.390, v)), 16, 9, "Ash", tone=lambda u, v: 0.8 + 0.2 * math.sin(u * 31 + v * 17))
    finish("den_grate", [iron, wood, ash], 2400, reach=0.25, strength=0.7)


def fender():
    part = Part("Fender")
    for y, r in ((0.150, 0.011), (0.066, 0.007)):
        part.tube([(-0.800, SLAB + y, 0.120), (-0.800, SLAB + y, 0.485), (0.800, SLAB + y, 0.485), (0.800, SLAB + y, 0.120)], r, "Brass", 8, ends="ab", tone=1.05)
    for i in range(17):
        x = k.lerp(-0.800, 0.800, i / 16)
        big = i in (0, 8, 16)
        with part.at((x, SLAB, 0.485)):
            part.lathe([(0.013 if big else 0.006, 0.0), (0.012 if big else 0.005, 0.020), (0.006 if big else 0.0042, 0.030), (0.006 if big else 0.0042, 0.139)], "Brass", 7, 40)
            if big:
                part.ball((0, 0.182, 0), 0.021, "Brass", 12, 8, tone=1.08)
    for s in (-1, 1):
        for z in (0.12, 0.30):
            part.tube([(s * 0.800, SLAB, z), (s * 0.800, SLAB + 0.140, z)], 0.005, "Brass", 6)
    finish("den_fender", [part], 1500, reach=0.1, strength=0.5)


def irons():
    """Poker, shovel and brush on their stand."""
    part = Part("Irons")
    part.lathe([(0.105, 0.0), (0.105, 0.010), (0.090, 0.018), (0.040, 0.026), (0.013, 0.050), (0.009, 0.070), (0.009, 0.560), (0.016, 0.570), (0.016, 0.580), (0.007, 0.596), (0.020, 0.622), (0.018, 0.640), (0.0, 0.652)], "Brass", 16, 40)
    for s in (-1, 1):
        part.tube([(0, 0.520, 0), (s * 0.050, 0.528, 0.004), (s * 0.090, 0.540, 0.016)], 0.005, "Brass", 6, ends="b")
    part.tube([(0, 0.520, 0), (0, 0.530, 0.050), (0, 0.542, 0.080)], 0.005, "Brass", 6, ends="b")
    for x, z, kind in ((-0.090, 0.022, 0), (0.090, 0.022, 1), (0.0, 0.084, 2)):
        with part.at((x, 0, z)):
            part.tube([(0, 0.130, 0), (0, 0.500, 0)], 0.0055, "Black", 6, tone=1.1)
            part.lathe([(0.007, 0.500), (0.011, 0.512), (0.012, 0.560), (0.008, 0.590), (0.014, 0.602), (0.012, 0.616), (0.0, 0.622)], "Brass", 9, 40)
            if kind == 0:
                part.tube([(0, 0.150, 0), (0, 0.090, 0), (0.012, 0.068, 0)], 0.006, "Black", 6, ends="b")
                part.tube([(0, 0.135, 0), (0.030, 0.128, 0), (0.032, 0.108, 0)], 0.005, "Black", 6, ends="b")
            elif kind == 1:
                part.plate([(-0.040, 0.050), (0.040, 0.050), (0.044, 0.140), (0.012, 0.158), (-0.012, 0.158), (-0.044, 0.140)], (-0.003, 0.003), "Black", tone=1.15)
            else:
                part.lathe([(0.030, 0.040), (0.026, 0.110), (0.013, 0.124)], "Straw", 10, 40, tone=0.75)
                part.lathe([(0.0145, 0.118), (0.0145, 0.142), (0.006, 0.148)], "Brass", 9, 40)
    finish("den_irons", [part], 1000, reach=0.12, strength=0.6)


def basket():
    """A great iron ring full of birch."""
    rng = k.seeded("den_basket")
    part = Part("Basket")
    middle, r = 0.330, 0.305
    for z in (-0.13, 0.13):
        part.tube([(r * math.cos(2 * math.pi * i / 36), middle + r * math.sin(2 * math.pi * i / 36), z) for i in range(36)], 0.011, "Black", 7, closed=True, up=(0, 0, 1), tone=1.1)
        for s in (-1, 1):
            part.tube([(s * 0.150, 0.075, z), (s * 0.200, 0.010, z), (s * 0.235, 0.010, z)], 0.011, "Black", 6, ends="b", tone=1.1)
    for a in range(200, 341, 20):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        part.tube([(r * c, middle + r * s, -0.13), (r * c, middle + r * s, 0.13)], 0.008, "Black", 6)
    # Logs lie as they fall: rows, each in the gaps of the one below
    placed = []
    for row in range(5):
        y = 0.098 + row * 0.092
        for i in range(-3, 4):
            x = (i + (0.5 if row % 2 else 0.0)) * 0.106
            size = rng.uniform(0.044, 0.053)
            if math.hypot(x, y - middle) + size > r - 0.012 or y > 0.42:
                continue
            placed.append((x, y, size))
    for x, y, size in placed:
        push = rng.uniform(-0.03, 0.03)
        log(part, rng, (x, y, -0.20 + push), (x + rng.uniform(-0.01, 0.01), y, 0.20 + push), size, "Trim", "Straw", 12, 0.92)
    finish("den_basket", [part], 4400, reach=0.15, strength=0.75)


# ------------------------------------------------------------------------------------------------------- the furniture

def chair():
    """A wing chair in buttoned leather. It looks to +z."""
    part = Part("Chair")
    # Legs
    for x, z in ((-0.300, 0.310), (0.300, 0.310)):
        with part.at((x, 0, z)):
            part.lathe([(0.012, 0.0), (0.017, 0.010), (0.017, 0.026), (0.013, 0.034)], "Brass", 9, 40)
            part.lathe([(0.013, 0.034), (0.020, 0.060), (0.028, 0.130), (0.031, 0.165), (0.022, 0.172), (0.031, 0.186), (0.031, 0.215)], "Walnut", 12, 35, tone=0.85)
    for s in (-1, 1):
        part.beam((s * 0.285, 0.0, -0.400), (s * 0.275, 0.215, -0.310), 0.045, 0.045, "Walnut", 0.006, ends="a", tone=0.85)
    # The frame, the seat
    part.box((-0.355, 0.355), (0.215, 0.330), (-0.350, 0.350), "Pad", 0.020, "", 0.92)
    part.block([Vector(p) for p in ((-0.262, 0.331, -0.260), (0.262, 0.331, -0.260), (-0.255, 0.455, -0.260), (0.255, 0.455, -0.260), (-0.262, 0.331, 0.385), (0.262, 0.331, 0.385), (-0.255, 0.470, 0.375), (0.255, 0.470, 0.375))], "Pad", 0.040, "", 1.06)
    for y in (0.335,):
        part.tube([(-0.262, y, 0.386), (0.262, y, 0.386)], 0.006, "Pad", 6, tone=0.7)
    # The back leans; its leather is buttoned in diamonds
    with part.at((0, 0.420, -0.262), (-11, 0, 0)):
        wide, tall = 0.285, 0.760
        nu, nv = 24, 30

        def pad(u, v):
            x, y = wide * (2 * u - 1), tall * v
            a, b = x / 0.130, y / 0.150
            # Hollows where the buttons are, creases between them
            p, q = (a + b) % 1.0, (a - b) % 1.0
            crease = min(min(p, 1 - p), min(q, 1 - q))
            swell = 0.030 * min(1.0, crease * 3.2) ** 0.55
            round_off = min(1.0, (1 - abs(2 * u - 1)) * 5.0) ** 0.5 * min(1.0, (1 - v) * 9.0) ** 0.5
            crown = 0.028 * (1 - (2 * u - 1) ** 2)
            return x, y + (0.030 * math.cos((2 * u - 1) * math.pi / 2) if v == 1.0 else 0.030 * v * math.cos((2 * u - 1) * math.pi / 2)), 0.018 + (0.034 + swell + crown) * round_off

        part.grid(pad, nu, nv, "Pad", tone=1.04)
        for j in range(1, 10):
            for i in range(-4, 5):
                a, b = i / 2, j / 2
                x, y = a * 0.130, b * 0.150
                if (i + j) % 2 or abs(x) > 0.24 or y > 0.70:
                    continue
                spot = pad((x / wide + 1) / 2, y / tall)
                part.ball((spot[0], spot[1], spot[2] + 0.003), 0.0095, "Pad", 7, 4, tone=0.72, squash=0.8)
        part.box((-0.300, 0.300), (-0.060, 0.770), (-0.060, 0.016), "Pad", 0.024, "", 0.80)
    # Wings: a padded board at each side of the head, with piping round its edge
    for s in (-1, 1):
        with part.at((s * 0.302, 0.600, -0.290), (0, -90 + s * 8, 0)):
            edge = [(0.020, -0.050), (0.200, -0.050), (0.300, 0.010), (0.318, 0.090), (0.286, 0.210), (0.236, 0.330), (0.206, 0.440), (0.160, 0.530), (0.090, 0.580), (-0.040, 0.590), (-0.130, 0.560), (-0.060, 0.200)]
            part.plate(edge, (-0.034, 0.034), "Pad", crease=50, tone=0.96)
            for z in (-0.034, 0.034):
                part.tube([(x, y, z) for x, y in edge[1:-1]], 0.0085, "Pad", 6, up=(0, 0, 1), tone=0.80)
        # Rolled arms with a round front
        x = s * 0.326
        part.box(sorted((x - 0.034, x + 0.034)), (0.330, 0.600), (-0.300, 0.325), "Pad", 0.012, "y", 0.94)
        arm = [(x + s * 0.004, 0.600, -0.300), (x + s * 0.004, 0.608, 0.000), (x + s * 0.004, 0.600, 0.330)]
        part.tube(arm, 0.062, "Pad", 14, ends="ab", tone=1.05)
        with part.at((x + s * 0.004, 0.600, 0.331), (90, 0, 0)):
            part.lathe([(0.060, 0.0), (0.052, 0.008), (0.030, 0.010), (0.0, 0.012)], "Pad", 14, 40, tone=0.9)
            for i in range(14):
                a = 2 * math.pi * i / 14
                part.ball((0.054 * math.cos(a), 0.008, 0.054 * math.sin(a)), 0.0052, "Brass", 6, 4)
    for i in range(24):
        part.ball((k.lerp(-0.335, 0.335, i / 23), 0.236, 0.351), 0.0055, "Brass", 6, 4)
    finish("den_chair", [part], 7200, reach=0.35, strength=0.95)


def lamp():
    """A reading lamp that stands on the floor. The game lights its shade."""
    part, shade = Part("Lamp"), Part("Screen")
    part.lathe([(0.140, 0.0), (0.140, 0.012), (0.126, 0.022), (0.060, 0.032), (0.018, 0.052), (0.011, 0.080), (0.011, 0.700), (0.018, 0.712), (0.018, 0.728), (0.010, 0.742), (0.010, 1.330), (0.020, 1.342), (0.020, 1.360), (0.008, 1.372), (0.008, 1.440)], "Brass", 16, 40)
    shade.lathe([(0.215, 1.330), (0.200, 1.375), (0.150, 1.520), (0.122, 1.600)], "Shade", 28, 60)
    part.lathe([(0.217, 1.326), (0.218, 1.342)], "Velvet", 28, 60)
    part.lathe([(0.1225, 1.594), (0.1235, 1.606)], "Velvet", 28, 60)
    part.tube([(0.034, 1.360, 0.0), (0.050, 1.290, 0.0), (0.050, 1.240, 0.0)], 0.0022, "Brass", 5)
    part.ball((0.050, 1.232, 0.0), 0.009, "Brass", 8, 5)
    finish("den_lamp", [part, shade], 1000, reach=0.2, strength=0.5)


def shelf():
    """A low bookcase: forty years of chart books, and a few that somebody has read."""
    rng = k.seeded("den_shelf")
    part, books = Part("Shelf"), Part("Books")
    w, h, d = 0.78, 0.80, 0.33
    part.box((-w, w), (0.0, 0.075), (0.002, d - 0.020), "WalnutX", 0.004, "yz", 0.82)
    part.box((-w - 0.020, w + 0.020), (h - 0.034, h), (0.002, d + 0.014), "WalnutX", 0.008, "z", 1.08)
    part.box((-w + 0.002, w - 0.002), (h - 0.072, h - 0.035), (d - 0.045, d - 0.012), "WalnutX", 0.004, "zxX", 0.98)
    part.face([(-w, 0.075, 0.012), (w, 0.075, 0.012), (w, h - 0.04, 0.012), (-w, h - 0.04, 0.012)], "Walnut", tone=0.34)
    ups = [-w, -w / 3, w / 3, w]
    for i, x in enumerate(ups):
        a, b = (x, x + 0.030) if i == 0 else (x - 0.030, x) if i == 3 else (x - 0.013, x + 0.013)
        part.box((a, b), (0.0755, h - 0.0345), (0.002, d - 0.006), "Walnut", 0.003, "zyY", 0.98)
    for i in range(3):
        a, b = ups[i] + (0.0305 if i == 0 else 0.0135), ups[i + 1] - (0.0305 if i == 2 else 0.0135)
        part.box((a, b), (0.398, 0.420), (0.002, d - 0.020), "WalnutX", 0.002, "zxX", 0.95)
        part.box((a, b), (0.0755, 0.090), (0.002, d - 0.020), "WalnutX", 0.0, "zxXy", 0.9)
        for y0, y1 in ((0.0905, 0.396), (0.4205, h - 0.076)):
            x = a + 0.004
            stack = rng.random() < 0.42
            stop = b - (0.17 if stack else rng.uniform(0.004, 0.05))
            # Rows of the same red or green are chart books, one for each year.
            row = rng.choice([("Pad", 0.95), ("Door", 0.95), ("Leather", 1.25), ("Navy", 1.1)])
            while x < stop - 0.02:
                same = rng.random() < 0.62
                thick = 0.030 if same else rng.uniform(0.016, 0.040)
                tall = min(y1 - y0 - 0.012, 0.262 if same else rng.uniform(0.185, 0.285))
                mat, tone = row if same else rng.choice([("Pad", 0.9), ("Door", 1.0), ("Navy", 1.0), ("Leather", 1.3), ("Cloth", 0.82), ("Panel", 1.6), ("Straw", 0.75)])
                front = d - 0.036 - (0.0 if same else rng.uniform(0.0, 0.026))
                books.box((x, x + thick - 0.0012), (y0, y0 + tall), (0.060, front), mat, 0.0028, "yz", k.vary(rng, 0.10, 0.02, tone))
                for share in ((0.14, 0.80) if same else (rng.uniform(0.1, 0.3), rng.uniform(0.65, 0.85))):
                    y = y0 + tall * share
                    books.face([(x + 0.002, y, front + 0.0006), (x + thick - 0.0032, y, front + 0.0006), (x + thick - 0.0032, y + (0.030 if share > 0.5 and same else 0.007), front + 0.0006), (x + 0.002, y + (0.030 if share > 0.5 and same else 0.007), front + 0.0006)], "Brass", tone=1.05)
                x += thick
            if stack:
                y = y0
                for _ in range(rng.randint(2, 4)):
                    thick = rng.uniform(0.022, 0.040)
                    if y + thick > y1 - 0.03:
                        break
                    long = rng.uniform(0.130, 0.156)
                    c = b - 0.086 + rng.uniform(-0.004, 0.004)
                    mat = rng.choice(["Pad", "Door", "Navy", "Leather", "Cloth"])
                    books.box((c - long / 2, c + long / 2), (y, y + thick - 0.001), (0.080, d - 0.045), mat, 0.003, "z", k.vary(rng, 0.10, 0.02, 1.0))
                    y += thick
    finish("den_shelf", [part, books], 4600, reach=0.25, strength=0.95)


# ---------------------------------------------------------------------------------------------------------- the window

WX, WY0, WY1 = 0.58, 0.86, 2.56


def window():
    part, sash, snow = Part("Window"), Part("Sash"), Part("Drift")
    deep = -0.24
    # Reveal, casing, sill
    for s in (-1, 1):
        part._facing([(s * WX, WY0, 0.0), (s * WX, WY0, deep), (s * WX, WY1, deep), (s * WX, WY1, 0.0)], "Walnut", None, Vector((-s, 0, 0)), 0.88)
    part._facing([(-WX, WY1, 0.0), (WX, WY1, 0.0), (WX, WY1, deep), (-WX, WY1, deep)], "WalnutX", None, Vector((0, -1, 0)), 0.7)
    part.face([(-WX, WY0, 0.0), (WX, WY0, 0.0), (WX, WY0, deep), (-WX, WY0, deep)], "WalnutX", tone=1.05)
    framed(part, -WX - 0.105, WX + 0.105, WY0 - 0.105, WY1 + 0.105, [(0.0, 0.0), (0.0, 0.030), (0.008, 0.038), (0.026, 0.036), (0.034, 0.026), (0.080, 0.024), (0.088, 0.030), (0.098, 0.026), (0.105, 0.012), (0.105, 0.0)], "Walnut", 0.0, 1.02)
    part.box((-WX - 0.150, WX + 0.150), (WY0 - 0.055, WY0 - 0.004), (0.001, 0.115), "WalnutX", 0.012, "z", 1.10)
    # Two sashes of six panes, painted white, one behind the other
    mid = (WY0 + WY1) / 2
    for low, high, z in ((WY0, mid + 0.022, -0.150), (mid - 0.022, WY1, -0.192)):
        sash.box((-WX + 0.001, -WX + 0.050), (low + 0.001, high - 0.001), (z, z + 0.038), "White", 0.004, "z", 0.97)
        sash.box((WX - 0.050, WX - 0.001), (low + 0.001, high - 0.001), (z, z + 0.038), "White", 0.004, "z", 0.97)
        for y0, y1 in ((low + 0.0015, low + 0.050), (high - 0.046, high - 0.0015)):
            sash.box((-WX + 0.0505, WX - 0.0505), (y0, y1), (z + 0.0005, z + 0.0375), "White", 0.004, "zxX", 1.0)
        xs = [k.lerp(-WX + 0.050, WX - 0.050, i / 3) for i in range(4)]
        ys = [low + 0.050, (low + high) / 2, high - 0.046]
        for x in xs[1:3]:
            sash.box((x - 0.010, x + 0.010), (ys[0] + 0.0005, ys[2] - 0.0005), (z + 0.006, z + 0.030), "White", 0.003, "zyY", 1.0)
        for i in range(3):
            sash.box((xs[i] + 0.0105, xs[i + 1] - 0.0105), (ys[1] - 0.010, ys[1] + 0.010), (z + 0.006, z + 0.030), "White", 0.003, "zxX", 1.0)
            # Snow has blown into the lower corners
            for j in range(2):
                a, b = xs[i] + 0.004, xs[i + 1] - 0.004
                c = ys[j] + (0.008 if j else -0.002)
                rng = k.seeded(f"drift{i}{j}{low:.2f}")
                left, right, deepest = rng.uniform(0.050, 0.110), rng.uniform(0.035, 0.085), rng.uniform(0.012, 0.022)
                line = [(k.lerp(a, b, t / 12), c + deepest + (left * max(0.0, 1 - t / 5.0) ** 2.2 + right * max(0.0, (t - 7.0) / 5.0) ** 2.2)) for t in range(13)]
                snow.ribbon([(x, c) for x, _ in line], line, (z + 0.001, z + 0.008), "Snow", back=False, inside=False, outside=False)
    # The rod for the curtains
    part.tube([(-WX - 0.36, 2.735, 0.075), (WX + 0.36, 2.735, 0.075)], 0.013, "Brass", 9, ends="ab")
    for s in (-1, 1):
        part.ball((s * (WX + 0.385), 2.735, 0.075), 0.030, "Brass", 12, 8)
        part.box(sorted((s * (WX + 0.262), s * (WX + 0.284))), (2.690, 2.760), (0.001, 0.066), "Brass", 0.003, "z")
    finish("den_window", [part, sash, snow], 2400, reach=0.25, strength=0.7, floor=False)


def curtain():
    """Velvet, caught up by a cord at the side of the window."""
    part = Part("Curtain")
    top, tie, low = 2.715, 1.230, 0.030

    def wide(y):
        if y > tie:
            t = (y - tie) / (top - tie)
            return k.lerp(0.165, 0.500, k.smooth(min(1.0, t * 1.02)) ** 0.85)
        t = (tie - y) / (tie - low)
        return k.lerp(0.165, 0.285, k.smooth(min(1.0, t * 1.9)))

    folds = 6.5

    def spot(u, v):
        y = k.lerp(low, top, v)
        w = wide(y)
        near = math.exp(-((y - tie) / 0.16) ** 2)
        a = u * math.pi * 2 * folds + 0.5 * math.sin(v * 7 + u * 3) + 0.35 * math.sin(v * 13)
        wave = math.sin(a) + 0.28 * math.sin(2 * a + 1.1)
        fold = k.lerp(0.036, 0.018, near) * (0.75 + 0.25 * math.sin(u * 9 + 2))
        # Drawn aside, the folds lean toward the cord.
        x = u * w + 0.010 * math.cos(a) * (1 - near)
        return x, y - 0.030 * math.sin(u * math.pi) * near, 0.075 + fold * wave + 0.020 * near

    part.grid(spot, 78, 34, "Velvet", tone=lambda u, v: 0.80 + 0.32 * (0.5 + 0.5 * math.sin(u * math.pi * 2 * folds + 0.5 * math.sin(v * 7 + u * 3) + 0.35 * math.sin(v * 13))))
    part.tube([(-0.012, tie + 0.050, 0.020), (0.010, tie + 0.010, 0.118), (0.085, tie - 0.018, 0.142), (0.160, tie - 0.002, 0.125), (0.186, tie + 0.020, 0.060)], 0.011, "Brass", 7, ends="ab", tone=1.05)
    part.ball((0.030, tie - 0.020, 0.140), 0.020, "Brass", 9, 6)
    with part.at((0.030, tie - 0.150, 0.140)):
        part.lathe([(0.022, 0.0), (0.017, 0.080), (0.010, 0.120)], "Brass", 10, 40, tone=0.95)
    for i in range(8):
        x = 0.500 * (i + 0.5) / 8
        part.tube([(x + 0.0, 2.735 + 0.021 * math.sin(2 * math.pi * j / 10), 0.075 + 0.021 * math.cos(2 * math.pi * j / 10)) for j in range(10)], 0.0032, "Brass", 5, closed=True, up=(1, 0, 0))
    finish("den_curtain", [part], 6400, reach=0.12, strength=0.75)


# --------------------------------------------------------------------------------------------------- what stands about

def clock():
    part = Part("Clock")
    part.box((-0.135, 0.135), (0.0, 0.022), (-0.058, 0.066), "WalnutX", 0.005, "y", 0.9)
    part.box((-0.120, 0.120), (0.0225, 0.040), (-0.050, 0.056), "WalnutX", 0.005, "y", 1.0)
    outline = [(-0.106, 0.0405), (0.106, 0.0405), (0.106, 0.165)] + [(0.106 * math.cos(math.radians(a)), 0.165 + 0.106 * math.sin(math.radians(a))) for a in range(15, 180, 15)] + [(-0.106, 0.165)]
    part.plate(outline, (-0.042, 0.044), "Walnut", crease=40, tone=1.05)
    with part.at((0, 0.165, 0.044), (90, 0, 0)):
        part.lathe([(0.090, 0.0), (0.088, 0.010), (0.080, 0.013), (0.076, 0.006)], "Brass", 26, 50, tone=1.05)
        part.lathe([(0.076, 0.005), (0.0, 0.005)], "Trim", 26, 50, tone=1.02)
        part.ball((0, 0.012, 0), 0.0055, "Brass", 7, 4)
    for i in range(12):
        a = math.radians(i * 30)
        c, s = math.sin(a), math.cos(a)
        long = 0.013 if i % 3 == 0 else 0.007
        part.beam((0.066 * c, 0.165 + 0.066 * s, 0.0496), ((0.066 - long) * c, 0.165 + (0.066 - long) * s, 0.0496), 0.0040 if i % 3 == 0 else 0.0026, 0.0006, "Black", up=(0, 0, 1))
    # Ten minutes past nine, in the evening
    for angle, long, wide in ((275, 0.038, 0.0058), (60, 0.056, 0.0040)):
        a = math.radians(angle)
        part.beam((0, 0.165, 0.0515), (long * math.sin(a), 0.165 + long * math.cos(a), 0.0515), wide, 0.0010, "Black", up=(0, 0, 1))
    part.lathe([(0.010, 0.271), (0.014, 0.278), (0.006, 0.286), (0.013, 0.298), (0.0, 0.310)], "Brass", 10, 40)
    finish("den_clock", [part], 700, reach=0.08, strength=0.6)


def candle():
    part, wax = Part("Stick"), Part("Candle")
    part.lathe([(0.052, 0.0), (0.052, 0.006), (0.040, 0.014), (0.018, 0.024), (0.010, 0.036), (0.009, 0.060), (0.018, 0.070), (0.020, 0.084), (0.010, 0.098), (0.008, 0.140), (0.014, 0.150), (0.026, 0.158), (0.026, 0.164), (0.014, 0.166), (0.014, 0.180), (0.0105, 0.180)], "Brass", 14, 40)
    wax.lathe([(0.0100, 0.170), (0.0100, 0.322), (0.0085, 0.327), (0.0, 0.325)], "Cloth", 10, 40, tone=1.05)
    wax.tube([(0, 0.324, 0), (0.001, 0.336, 0)], 0.0010, "Black", 4, ends="b")
    finish("den_candle", [part, wax], 500, reach=0.06, strength=0.4)


def garland():
    """Fir along the edge of the mantel, with red berries. Its middle hangs a little lower than its ends."""
    rng = k.seeded("den_garland")
    part = Part("Garland")
    half = 0.800

    def line(t):
        x = k.lerp(-half, half, t)
        swag = abs(math.sin(t * math.pi * 3))
        return Vector((x, 0.010 - 0.080 * swag ** 0.9, 0.022 + 0.014 * swag))

    # The rope it is bound on, and twigs all round it
    part.tube([tuple(line(i / 48)) for i in range(49)], 0.017, "Fir", 6, tone=0.42)
    count = 430
    for i in range(count):
        t = (i + rng.random()) / count
        at = line(t)
        along = (line(min(1, t + 0.01)) - line(max(0, t - 0.01))).normalized() * rng.choice((-1, 1))
        out = Vector((rng.uniform(-0.25, 0.25), rng.uniform(-0.75, 0.75), rng.uniform(0.15, 0.9))).normalized()
        way = (along * rng.uniform(0.4, 0.9) + out * rng.uniform(0.5, 1.0)).normalized()
        long = rng.uniform(0.060, 0.108)
        side = way.cross(Vector((0, 0, 1)) if abs(way.z) < 0.85 else Vector((0, 1, 0))).normalized()
        tone = k.vary(rng, 0.45, 0.10, 0.95)
        # A twig: needles in pairs, shorter toward its tip
        for j in range(5):
            s = j / 5
            root = at + way * long * s
            needle = 0.029 * (1.05 - s * 0.70)
            for sign in (-1, 1):
                tip = root + (side * sign * 0.85 + way * 0.75).normalized() * needle
                a, b = root - way * 0.0062, root + way * 0.0062
                n = (way.cross(side) if way.cross(side).z > 0 else -way.cross(side)) + Vector((0, 0.3, 0.5))
                part._facing([a, b, tip], "Fir", [n.normalized()] * 3, Vector((0, 0.1, 1)), tone)
    for i in range(39):
        t = (i + 0.5 + rng.uniform(-0.3, 0.3)) / 39
        at = line(t) + Vector((0, rng.uniform(-0.018, 0.018), 0.046 + rng.uniform(0, 0.014)))
        part.ball(tuple(at), rng.uniform(0.0085, 0.0120), "Berry", 7, 4, tone=k.vary(rng, 0.2, 0.0, 1.05))
    for t in (0.0, 1 / 3, 2 / 3, 1.0):
        x, y, z = line(t)
        # Bows of the ribbon that holds it
        for s in (-1, 1):
            part.strap([(x, y, z + 0.056), (x + s * 0.034, y + 0.024, z + 0.070), (x + s * 0.062, y + 0.006, z + 0.062), (x + s * 0.030, y - 0.013, z + 0.064), (x, y, z + 0.057)], 0.025, 0.0016, "Velvet", up=(0, 0.4, 1), tone=1.25)
            part.strap([(x, y, z + 0.056), (x + s * 0.018, y - 0.045, z + 0.062), (x + s * 0.034, y - 0.105, z + 0.052)], 0.022, 0.0016, "Velvet", up=(0, 0.1, 1), tone=1.1)
        part.ball((x, y, z + 0.063), 0.012, "Velvet", 8, 5, tone=1.2)
    finish("den_garland", [part], 8000, reach=0.05, strength=0.55, floor=False)


def lamplet():
    """The small brass lamp over a painting."""
    part, glow = Part("Lamplet"), Part("Glow")
    part.tube([(0, 0.0, 0.0), (0, 0.050, 0.030), (0, 0.075, 0.090), (0, 0.060, 0.135)], 0.0055, "Brass", 7)
    with part.at((0, 0, 0), (90, 0, 0)):
        part.lathe([(0.020, 0.0), (0.018, 0.006), (0.0, 0.008)], "Brass", 12, 40)
    arc = [(0.030 * math.cos(math.radians(a)), 0.030 * math.sin(math.radians(a))) for a in range(-20, 201, 20)]
    part.sweep([(-0.190, 0.040, 0.142), (0.190, 0.040, 0.142)], arc, "Brass", ring=False, ends="", tone=1.05)
    part.sweep([(-0.190, 0.040, 0.142), (0.190, 0.040, 0.142)], [(x * 0.94, y * 0.94) for x, y in reversed(arc)], "Trim", ring=False, tone=1.0)
    for s in (-1, 1):
        with part.at((s * 0.190, 0.040, 0.142), (0, 90 * s, 0)):
            part.plate([(x, y) for x, y in arc], (0.0, 0.003), "Brass")
    glow.tube([(-0.150, 0.040, 0.142), (0.150, 0.040, 0.142)], 0.010, "Shade", 8, ends="ab")
    finish("den_lamplet", [part, glow], 420, reach=0.05, strength=0.3, floor=False)


def crate():
    """A packing case with straw in it, and the lid beside it: somebody is moving out."""
    rng = k.seeded("den_crate")
    part = Part("Crate")
    w, h, d = 0.36, 0.44, 0.27
    for i in range(4):
        y0, y1 = 0.012 + i * 0.106, 0.012 + i * 0.106 + 0.098
        for s in (-1, 1):
            part.box((-w, w), (y0, y1), sorted((s * d, s * (d - 0.018))), "Straw", 0.003, "", k.vary(rng, 0.16, 0.03, 0.74), along="x")
            part.box(sorted((s * w, s * (w - 0.018))), (y0 + 0.001, y1 - 0.001), (-d + 0.0185, d - 0.0185), "Straw", 0.003, "zZ", k.vary(rng, 0.16, 0.03, 0.70), along="z")
    for s in (-1, 1):
        for t in (-1, 1):
            part.box(sorted((s * (w - 0.004), s * (w - 0.058))), (0.006, 0.436), sorted((t * (d + 0.0005), t * (d + 0.018))), "Straw", 0.003, "z" if t > 0 else "Z", 0.82, along="y")
    part.face([(-w + 0.02, 0.02, d - 0.02), (w - 0.02, 0.02, d - 0.02), (w - 0.02, 0.02, -d + 0.02), (-w + 0.02, 0.02, -d + 0.02)], "Straw", tone=0.3)
    # Straw to the rim and over it
    for i in range(150):
        x, z = rng.uniform(-w + 0.03, w - 0.03), rng.uniform(-d + 0.03, d - 0.03)
        a = rng.uniform(0, math.pi)
        long = rng.uniform(0.06, 0.13)
        y = 0.385 + 0.055 * (1 - (x / w) ** 2) + rng.uniform(-0.03, 0.03)
        dx, dz = math.cos(a) * long / 2, math.sin(a) * long / 2
        tip = rng.uniform(-0.02, 0.05)
        part.strap([(x - dx, y, z - dz), (x, y + 0.012, z), (x + dx, y + tip, z + dz)], 0.007, 0.0016, "Straw", tone=k.vary(rng, 0.30, 0.05, 1.05), ends="")
    part.face([(-w + 0.02, 0.375, d - 0.02), (w - 0.02, 0.375, d - 0.02), (w - 0.02, 0.375, -d + 0.02), (-w + 0.02, 0.375, -d + 0.02)], "Straw", tone=0.62)
    with part.at((-0.52, 0.0, 0.04), (0, 0, -16)):
        for i in range(5):
            part.box((-0.012, 0.006), (0.020 + i * 0.124, 0.020 + i * 0.124 + 0.116), (-0.26, 0.26), "Straw", 0.003, "", k.vary(rng, 0.16, 0.03, 0.76), along="z")
        for z in (-0.18, 0.18):
            part.box((0.0065, 0.022), (0.012, 0.640), (z - 0.028, z + 0.028), "Straw", 0.003, "x", 0.84, along="y")
    finish("den_crate", [part], 3600, reach=0.3, strength=0.9)


k.run({"den_wall": wall, "den_breast": breast, "den_hearth": hearth, "den_grate": grate, "den_fender": fender, "den_irons": irons, "den_basket": basket, "den_chair": chair,
       "den_lamp": lamp, "den_shelf": shelf, "den_window": window, "den_curtain": curtain, "den_clock": clock, "den_candle": candle, "den_garland": garland, "den_lamplet": lamplet, "den_crate": crate})
