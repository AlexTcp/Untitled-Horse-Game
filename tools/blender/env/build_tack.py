"""The tack room: what hangs on its wall and what lies on its bench (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_tack.py [-- tack_bridle tack_bench ...]
Axes and shapes: see envkit.py.

What hangs has its hook in the origin and the wall at z = 0, and is seen from +z: `tack_bridle`, `tack_halter`, `tack_silks`
(a rider's jacket seen from behind and the cap over it; the game paints the nodes `Body`, `Sleeves` and `Cap`, whose `UV0` runs
from 0 to 1 over what is seen), `tack_hook` for them, `tack_pin` for paper, and `tack_sign` for the names of the families. `tack_rail` is a board for hooks, 4.4 m long.
What stands on the bench has its foot at y = 0: `tack_saddle` on its stand, side on, `tack_box`, `tack_soap`, `tack_rugs`,
`tack_jar`, and `tack_slate` (node `Slate` for the game to write on). `tack_bench` is a piece of the bench, 4.4 m long, with
the top at y = 0. Everything in the colours of the house is of `Door` and `Trim`.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
from envkit import Part

LONG = 4.4


def finish(name, parts, budget, reach=0.35, strength=0.8, floor=False):
    k.shade_by_occlusion(parts, strength, reach=reach, floor=floor)
    k.write(name, parts, budget)


def bow(a, b, sag, steps=8, out=0.0, z=None):
    """A line from a to b that hangs down in the middle by `sag` and comes toward us by `out`."""
    points = []
    for i in range(steps + 1):
        t = i / steps
        belly = 4 * t * (1 - t)
        points.append((k.lerp(a[0], b[0], t), k.lerp(a[1], b[1], t) - sag * belly, k.lerp(a[2], b[2], t) + out * belly))
    return points


def round_line(points, steps=6):
    """A smooth line through the points (Catmull-Rom)."""
    out = []
    for i in range(len(points) - 1):
        p0, p1, p2, p3 = points[max(0, i - 1)], points[i], points[i + 1], points[min(len(points) - 1, i + 2)]
        for j in range(steps):
            t = j / steps
            out.append(tuple(0.5 * (2 * p1[c] + (p2[c] - p0[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t * t + (3 * p1[c] - p0[c] - 3 * p2[c] + p3[c]) * t ** 3) for c in range(3)))
    out.append(tuple(points[-1]))
    return out


FRONT = (0, 0, 1)


def band(part, points, width, mat, thick=0.004, tone=1.0):
    """A strap that lies flat to the wall."""
    part.strap(points, width, thick, mat, up=FRONT, tone=tone)


def ring(part, x, y, z, r, thick, mat, sides=6, steps=14):
    part.tube([(x + r * math.cos(2 * math.pi * i / steps), y + r * math.sin(2 * math.pi * i / steps), z) for i in range(steps)], thick, mat, sides, closed=True, up=FRONT)


def buckle(part, x, y, z, w=0.026, h=0.020):
    """A small brass frame round a strap."""
    part.tube([(x - w / 2, y - h / 2, z), (x + w / 2, y - h / 2, z), (x + w / 2, y + h / 2, z), (x - w / 2, y + h / 2, z)], 0.0022, "Brass", 4, closed=True, up=FRONT)


# ------------------------------------------------------------------------------------------------------ what hangs on it

def hook():
    part = Part("Hook")
    part.box((-0.016, 0.016), (-0.052, 0.042), (0.0, 0.006), "Brass", 0.003, "z")
    part.tube(round_line([(0, -0.030, 0.005), (0, -0.034, 0.030), (0, -0.018, 0.056), (0, 0.012, 0.064)], 5), 0.0055, "Brass", 7, ends="b")
    part.ball((0, 0.016, 0.064), 0.0095, "Brass", 9, 6)
    part.tube(round_line([(0, 0.022, 0.005), (0, 0.040, 0.026), (0, 0.066, 0.036)], 4), 0.0045, "Brass", 6, ends="b")
    part.ball((0, 0.070, 0.037), 0.0075, "Brass", 8, 5)
    finish("tack_hook", [part], 520, reach=0.1, strength=0.4)


def pin():
    part = Part("Pin")
    with part.at((0, 0, 0), (90, 0, 0)):
        part.lathe([(0.0135, 0.0), (0.0130, 0.0035), (0.0100, 0.0072), (0.0050, 0.0092), (0.0, 0.0097)], "Brass", 12, 60)
    finish("tack_pin", [part], 130, reach=0.05, strength=0.1)


def sign():
    """A small painted sign on two brass screws. The game letters it, as the names on the board beside the paddock."""
    part = Part("Sign")
    w, h, r = 0.47, 0.126, 0.013
    outline = []
    for (cx, cy), start in (((w / 2, 0.0), 180), ((-w / 2, 0.0), 270), ((-w / 2, -h), 0), ((w / 2, -h), 90)):
        # Hollow corners, anticlockwise from the upper right
        outline += [(cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for a in (start + 90, start + 60, start + 30, start)]
    part.plate(outline, (0.0, 0.017), "Plate")
    for s in (-1, 1):
        with part.at((s * (w / 2 - 0.018), -h / 2, 0.017), (90, 0, 0)):
            part.lathe([(0.0062, 0.0), (0.0052, 0.0022), (0.0, 0.0030)], "Brass", 9, 50)
    finish("tack_sign", [part], 160, reach=0.05, strength=0.2)


def bridle():
    """A racing bridle on a round bracket, with a browband in the colours of the house and a sheepskin noseband."""
    part = Part("Bridle")
    with part.at((0, 0, 0), (90, 0, 0)):
        part.lathe([(0.060, 0.0), (0.060, 0.012), (0.050, 0.014), (0.050, 0.062), (0.044, 0.068), (0.0, 0.068)], "Wood", 16, 35, tone=0.9)
    # The headpiece over the bracket
    over = [(-0.066, -0.085, 0.040)] + [(0.0545 * math.cos(math.radians(a)), 0.0545 * math.sin(math.radians(a)), 0.038) for a in range(190, -11, -20)] + [(0.066, -0.085, 0.040)]
    part.strap(over, 0.034, 0.004, "Leather", up=(-1, 0, 0), tone=1.05)
    for s in (-1, 1):
        cheek = round_line([(s * 0.067, -0.070, 0.046), (s * 0.080, -0.190, 0.050), (s * 0.090, -0.340, 0.052), (s * 0.086, -0.500, 0.050)], 5)
        band(part, cheek, 0.021, "Leather", tone=1.12)
        buckle(part, s * 0.0685, -0.092, 0.050, 0.030, 0.024)
        buckle(part, s * 0.0895, -0.400, 0.055)
        ring(part, s * 0.086, -0.537, 0.052, 0.037, 0.0046, "Steel")
    # Browband, with a stripe down its middle
    brow = [(0.094 * math.cos(math.radians(a)), -0.150 - 0.020 * math.sin(math.radians(a)), 0.050 + 0.042 * math.sin(math.radians(a))) for a in range(180, -1, -20)]
    band(part, brow, 0.036, "Door", 0.005)
    band(part, [(x, y, z + 0.0035) for x, y, z in brow], 0.011, "Trim", 0.004)
    # Throat latch and noseband
    band(part, round_line([(-0.084, -0.165, 0.046), (-0.062, -0.270, 0.040), (0.0, -0.318, 0.038), (0.062, -0.270, 0.040), (0.084, -0.165, 0.046)], 5), 0.012, "Leather", 0.003, tone=0.95)
    fleece = [(0.096 * math.cos(math.radians(a)), -0.418 - 0.030 * math.sin(math.radians(a)), 0.052 + 0.050 * math.sin(math.radians(a))) for a in range(174, 5, -12)]
    rng = k.seeded("fleece")
    part.tube(fleece, 0.027, "Cloth", 9, ends="ab", up=(0, 1, 0), scales=[0.80] + [k.lerp(0.92, 1.12, rng.random()) for _ in fleece[2:]] + [0.80], tone=0.98)
    part.tube(bow((-0.078, -0.540, 0.052), (0.078, -0.540, 0.052), 0.010), 0.0066, "Steel", 7)
    # The reins: a long loop, with rubber where the hands go
    reins = round_line([(-0.086, -0.570, 0.050), (-0.112, -0.680, 0.044), (-0.108, -0.800, 0.038), (-0.050, -0.905, 0.034), (0.0, -0.925, 0.034), (0.050, -0.905, 0.034), (0.108, -0.800, 0.038), (0.112, -0.680, 0.044), (0.086, -0.570, 0.050)], 5)
    n = len(reins)
    band(part, reins[:n // 4 + 1], 0.016, "Leather", tone=1.05)
    band(part, reins[n // 4:n - n // 4], 0.020, "Rubber", 0.006, tone=1.2)
    band(part, reins[n - n // 4 - 1:], 0.016, "Leather", tone=1.05)
    finish("tack_bridle", [part], 2600)


def halter():
    """A leather halter with its brass plate, and a shank coiled over the same hook."""
    part = Part("Halter")
    for s in (-1, 1):
        band(part, round_line([(0.0, 0.006, 0.052), (s * 0.030, -0.040, 0.044), (s * 0.072, -0.150, 0.040), (s * 0.088, -0.270, 0.042)], 5), 0.025, "Leather", tone=1.12)
        ring(part, s * 0.090, -0.292, 0.044, 0.021, 0.0040, "Brass", 5, 10)
        band(part, [(s * 0.090, -0.312, 0.044), (s * 0.093, -0.360, 0.045), (s * 0.090, -0.408, 0.046)], 0.025, "Leather", tone=1.12)
        ring(part, s * 0.088, -0.428, 0.047, 0.021, 0.0040, "Brass", 5, 10)
        band(part, round_line([(s * 0.082, -0.300, 0.040), (s * 0.050, -0.360, 0.030), (0.0, -0.395, 0.026)], 4), 0.020, "Leather", 0.004, tone=0.9)
    nose = [(0.088 * math.cos(math.radians(a)), -0.432 - 0.018 * math.sin(math.radians(a)), 0.048 + 0.045 * math.sin(math.radians(a))) for a in range(172, 7, -15)]
    band(part, nose, 0.027, "Leather", 0.005, tone=1.12)
    band(part, bow((-0.082, -0.446, 0.040), (0.082, -0.446, 0.040), 0.055), 0.022, "Leather", 0.004, tone=0.9)
    # The plate with its name, on the near cheek
    with part.at((0.0925, -0.360, 0.0505), (0, 0, 88)):
        part.box((-0.040, 0.040), (-0.0085, 0.0085), (0.0, 0.0024), "Brass", 0.001, "z")
    # The shank, in three turns, and its chain
    rng = k.seeded("shank")
    turns = []
    for lap in range(3):
        a, b, lean = 0.060 + 0.012 * lap, 0.250 + 0.022 * lap, 0.030 * (lap - 1)
        for i in range(18):
            t = 2 * math.pi * i / 18
            turns.append((lean * (1 - math.cos(t)) / 2 + a * math.sin(t), -b * (1 - math.cos(t)) + 0.004 * rng.uniform(-1, 1) + 0.010, 0.060 + 0.010 * lap + 0.006 * math.cos(t)))
    part.tube(turns, 0.0072, "Door", 7, ends="ab", up=FRONT)
    tail = round_line([turns[-1], (0.030, -0.120, 0.090), (0.052, -0.330, 0.088), (0.046, -0.560, 0.080)], 5)
    part.tube(tail[1:], 0.0072, "Door", 7, ends="ab", up=FRONT)
    part.tube([(0.046, -0.562, 0.080), (0.045, -0.640, 0.078)], 0.0052, "Brass", 6, ends="ab", up=FRONT)
    ring(part, 0.045, -0.660, 0.078, 0.016, 0.0036, "Brass", 5, 10)
    finish("tack_halter", [part], 2600)


def silks():
    """The jacket of a rider on a hanger, seen from behind, and the cap over the hook."""
    wood, body, sleeves, cap, trim = Part("Hanger"), Part("Body"), Part("Sleeves"), Part("Cap"), Part("Trim")
    top, low = -0.075, -0.640

    def fall(x, v):
        """How far a fold comes forward: shallow at the shoulders, deeper toward the hem."""
        deep = 0.004 + 0.016 * (1 - v) ** 1.3
        return deep * (math.sin(x * 34 + 0.6) + 0.45 * math.sin(x * 71 + 2.2 + 3 * v))

    def back(u, v):
        s = 2 * u - 1
        wide = k.lerp(0.205, 0.232, k.smooth(min(1, v * 1.15)))          # half of it, at the hem and at the shoulders
        x = s * wide
        slope = 0.062 * max(0.0, abs(s) - 0.22) / 0.78 * k.smooth(max(0.0, (v - 0.55) / 0.45))
        y = k.lerp(low + 0.012 * math.sin(s * 5), top + 0.030, v) - slope
        z = 0.030 + 0.050 * math.sqrt(max(0.0, 1 - s * s * 0.96)) * k.lerp(1.0, 0.72, v) + fall(x, v)
        return x, y, z

    body.grid(back, 30, 18, "Cloth", uvs=True, tone=lambda u, v: 0.90 + 0.10 * min(1, 6 * min(u, 1 - u)))
    # Its front half, against the wall
    body_back = Part("Lining")
    body_back.grid(lambda u, v: (back(u, v)[0], back(u, v)[1], 0.022), 8, 4, "Cloth", tone=0.55)
    for s in (-1, 1):
        shoulder, cuff = (s * 0.196, top - 0.036, 0.020), (s * 0.322, -0.560, 0.024)

        def arm(u, v, s=s, a=shoulder, b=cuff):
            t = 1 - v
            # Round at the shoulder, where it is sewn in
            r = k.lerp(0.068, 0.041, k.smooth(t)) * (1 + 0.025 * math.sin(t * 19 + s) + 0.02 * math.sin(t * 43)) * math.sqrt(min(1.0, 0.18 + t / 0.12))
            around = 2 * math.pi * (u - 0.5)
            # u = 0.5 is the outside of the arm
            along = (b[0] - a[0], b[1] - a[1])
            long = math.hypot(*along)
            out = (-along[1] / long * s, along[0] / long * s)
            swing = 0.012 * math.sin(math.pi * t)
            c = (k.lerp(a[0], b[0], t) + s * swing, k.lerp(a[1], b[1], t), k.lerp(a[2], b[2], t))
            side = r * math.cos(around)
            deep = r * 0.42 * math.sin(around) * s
            return c[0] + out[0] * s * side * s, c[1] + out[1] * s * side * s, c[2] + deep

        sleeves.grid(arm, 16, 18, "Cloth", wrap=True, uvs=True, flip=True, tone=0.98)
        trim.tube([(cuff[0] - s * 0.002, cuff[1] + 0.008, cuff[2]), (cuff[0] + s * 0.004, cuff[1] - 0.026, cuff[2])], 0.036, "White", 12, ends="ab", up=FRONT, tone=0.98)
    # Collar, and the hanger in it
    with trim.at((0, top + 0.012, 0.052)):
        trim.lathe([(0.066, -0.020), (0.060, 0.016), (0.054, 0.020), (0.050, 0.010)], "White", 16, 30, squash=(1.0, 0.62))
    wood.tube(round_line([(-0.185, top - 0.050, 0.040), (-0.100, top - 0.012, 0.042), (0, top + 0.036, 0.045), (0.100, top - 0.012, 0.042), (0.185, top - 0.050, 0.040)], 5), 0.011, "Wood", 8, ends="ab")
    wood.tube(round_line([(0, top + 0.040, 0.046), (0.002, -0.004, 0.050), (0.020, 0.018, 0.052), (0.004, 0.038, 0.052), (-0.016, 0.022, 0.052)], 5), 0.0030, "Steel", 5, ends="ab", up=FRONT)

    # The cap hangs above by its strap, back toward us
    def dome(u, v):
        a = math.radians(90 + 360 * (0.5 - u))
        up = v * math.pi / 2
        r = 0.104 * math.cos(up) ** 0.75
        return r * math.cos(a), 0.118 + 0.128 * math.sin(up), 0.118 + r * 1.12 * math.sin(a)

    cap.grid(dome, 24, 8, "Cloth", wrap=True, uvs=True)
    trim.ball((0, 0.250, 0.118), 0.011, "White", 8, 5)
    trim.tube([(0.1055 * math.cos(2 * math.pi * i / 20), 0.119, 0.118 + 0.118 * math.sin(2 * math.pi * i / 20)) for i in range(20)], 0.0065, "White", 5, closed=True)
    finish("tack_silks", [wood, body, body_back, sleeves, cap, trim], 4200, reach=0.12, strength=0.5)


def rail():
    """A board for hooks along the wall."""
    part = Part("Rail")
    part.box((-LONG / 2, LONG / 2), (-0.060, 0.060), (0.0, 0.024), "Frame", 0.007, "zxX", along="x")
    for y in (-0.047, 0.047):
        part.tube([(-LONG / 2, y, 0.0245), (LONG / 2, y, 0.0245)], 0.0035, "Brass", 5)
    finish("tack_rail", [part], 80, reach=0.1, strength=0.3)


# --------------------------------------------------------------------------------------------------------------- the bench

def bench():
    """Three thick boards, worn at the front, on a frame with a painted front."""
    rng = k.seeded("tack_bench")
    part = Part("Bench")
    cuts = (-0.310, -0.110, 0.092, 0.310)
    for a, b in zip(cuts, cuts[1:]):
        # Two boards end to end in every row, so that no two joints meet
        joint = rng.uniform(-1.2, 1.2)
        for x0, x1 in ((-LONG / 2, joint - 0.002), (joint + 0.002, LONG / 2)):
            part.box((x0 + 0.0005, x1 - 0.0005), (-0.062, 0.0), (a + 0.002, b - 0.002), "Wood", 0.007, "", k.vary(rng, 0.10, 0.03, 1.04), along="x")
    part.box((-LONG / 2, LONG / 2), (-0.170, -0.0635), (0.230, 0.272), "Door", 0.004, "xX", 0.95, along="x")
    part.box((-LONG / 2, LONG / 2), (-0.186, -0.1705), (0.225, 0.284), "Trim", 0.003, "xX", 0.95, along="x")
    # Drawers under it, each with a brass handle and a frame for a label, and boards below
    n = 8
    part.face([(-LONG / 2, -1.0, 0.222), (LONG / 2, -1.0, 0.222), (LONG / 2, -0.187, 0.222), (-LONG / 2, -0.187, 0.222)], "Door", tone=0.80)
    for i in range(n):
        a, b = k.lerp(-LONG / 2, LONG / 2, i / n) + 0.022, k.lerp(-LONG / 2, LONG / 2, (i + 1) / n) - 0.022
        tone = k.vary(rng, 0.10, 0.02, 0.98)
        part.box((a, b), (-0.402, -0.212), (0.2225, 0.246), "Door", 0.007, "z", tone, along="x")
        part.box((a + 0.026, b - 0.026), (-0.378, -0.236), (0.2465, 0.254), "Door", 0.006, "z", tone, along="x")
        x = (a + b) / 2
        part.tube(round_line([(x - 0.062, -0.312, 0.254), (x - 0.056, -0.318, 0.276), (x, -0.324, 0.284), (x + 0.056, -0.318, 0.276), (x + 0.062, -0.312, 0.254)], 3), 0.0062, "Brass", 7, ends="ab", up=(0, 1, 0))
        for s in (-1, 1):
            part.box((x + s * 0.064 - 0.013, x + s * 0.064 + 0.013), (-0.326, -0.300), (0.2545, 0.2585), "Brass", 0.002, "z")
        part.box((x - 0.046, x + 0.046), (-0.286, -0.254), (0.2545, 0.2570), "Brass", 0.001, "z")
        part.face([(x - 0.041, -0.281, 0.2574), (x + 0.041, -0.281, 0.2574), (x + 0.041, -0.259, 0.2574), (x - 0.041, -0.259, 0.2574)], "Trim")
        part.box((a, b), (-0.99, -0.446), (0.2225, 0.236), "Door", 0.006, "z", k.vary(rng, 0.08, 0.02, 0.92), along="y")
    finish("tack_bench", [part], 2900, reach=0.3)


def saddle():
    """A racing saddle on its stand, side on: the horse would look to the right."""
    part = Part("Saddle")
    # The stand: a rounded bar on two feet
    for x in (-0.150, 0.150):
        part.beam((x, 0.0, -0.110), (x * 0.86, 0.250, -0.022), 0.030, 0.022, "Wood", 0.004, ends="a", tone=0.95)
        part.beam((x, 0.0, 0.110), (x * 0.86, 0.250, 0.022), 0.030, 0.022, "Wood", 0.004, ends="a", tone=0.95)
        part.box((x - 0.013, x + 0.013), (0.070, 0.092), (-0.080, 0.080), "Wood", 0.003, "zZ", 0.9)
    part.tube([(-0.215, 0.262, 0), (0.215, 0.262, 0)], 0.034, "Wood", 10, ends="ab", tone=0.95)

    def top(x):
        """The line of the seat: a low cantle at the left, the pommel at the right."""
        t = (x + 0.01) / 0.20
        return 0.308 + (0.058 * t * t if t < 0 else 0.060 * t ** 2.2)

    def shell(u, v, grow=0.0):
        s = 2 * u - 1
        arc = abs(s) * 0.345
        x0 = k.lerp(-0.205, 0.195, v)
        down = k.smooth(max(0.0, (arc - 0.085) / 0.26))
        # The flap is cut forward, narrower and round at its foot
        x = k.lerp(x0, 0.088 + 0.104 * (2 * v - 1) * math.sqrt(max(0.03, 1 - (max(0.0, arc - 0.225) / 0.123) ** 2)), k.smooth(min(1.0, max(0.0, (arc - 0.075) / 0.150))))
        bend = min(arc / 0.075, 1.35)
        z = 0.075 * math.sin(bend) + max(0.0, arc - 0.101) * 0.22 + grow
        y = top(k.lerp(x0, 0.0, down * 0.7)) - 0.075 * (1 - math.cos(bend)) - max(0.0, arc - 0.101) * 0.975 + grow * 0.5
        return x, y, -z if s < 0 else z

    part.grid(lambda u, v: shell(u, v), 26, 14, "Leather", flip=True, tone=lambda u, v: 1.10 if abs(2 * u - 1) < 0.27 else 0.92)
    part.grid(lambda u, v: tuple(c - d for c, d in zip(shell(u, v), (0, 0.007, 0))), 16, 6, "Leather", tone=0.5)
    # Leathers and irons
    for s in (-1, 1):
        part.strap(round_line([(0.050, 0.262, s * 0.098), (0.052, 0.190, s * 0.122), (0.050, 0.110, s * 0.136)], 4), 0.020, 0.005, "Leather", up=(0, 0, s), tone=1.25)
        iron = round_line([(0.006, 0.030, s * 0.140), (0.010, 0.072, s * 0.140), (0.050, 0.108, s * 0.140), (0.090, 0.072, s * 0.140), (0.094, 0.030, s * 0.140)], 4)
        part.tube(iron, 0.0052, "Steel", 7, up=(0, 0, 1), ends="ab")
        part.box((0.004, 0.096), (0.020, 0.031), (s * 0.140 - 0.017, s * 0.140 + 0.017), "Steel", 0.003)
        part.ball((0.050, 0.265, s * 0.101), 0.0065, "Brass", 8, 5)
    # The girth, folded over the seat
    part.strap(round_line([(-0.092, 0.235, 0.104), (-0.088, 0.300, 0.082), (-0.084, 0.330, 0.0), (-0.088, 0.300, -0.082), (-0.092, 0.235, -0.104)], 5), 0.062, 0.006, "Door", up=(0, 0, 1))
    finish("tack_saddle", [part], 2600, reach=0.25, strength=0.8, floor=True)


def box():
    """A box to carry, with the brushes in it."""
    part = Part("Box")
    x, z, h = 0.180, 0.100, 0.125
    part.box((-x, x), (0.0, 0.012), (-z, z), "Wood", 0.0, "y", 0.8)
    for s in (-1, 1):
        part.box((-x, x), (0.0125, h), sorted((s * z, s * (z - 0.012))), "Door", 0.003, "y", along="x")
        part.box(sorted((s * x, s * (x - 0.013))), (0.0125, 0.215), (-z + 0.0125, z - 0.0125), "Door", 0.003, "y", 0.95, along="y")
    part.tube([(-x - 0.012, 0.190, 0), (x + 0.012, 0.190, 0)], 0.0125, "Wood", 9, ends="ab", tone=1.1)
    # Brushes on their edges, bristles up, and a comb
    for i, (at, mat, tall, turn) in enumerate(((-0.118, "Wood", 0.150, 5), (-0.048, "Leather", 0.158, -4), (0.030, "Wood", 0.146, 3))):
        with part.at((at, 0.014, 0.014 * (i - 1)), (0, 0, turn)):
            part.box((-0.024, 0.000), (0.0, tall), (-0.062, 0.062), mat, 0.007, "", 1.15)
            part.box((0.0005, 0.026), (0.010, tall - 0.012), (-0.054, 0.054), "Straw" if i != 1 else "Black", 0.004, "x", 0.9)
    with part.at((0.112, 0.014, 0.0), (0, 0, -8)):
        part.box((-0.006, 0.006), (0.0, 0.142), (-0.050, 0.050), "Steel", 0.002)
        for i in range(5):
            part.box((0.0065, 0.022), (0.030 + i * 0.022, 0.034 + i * 0.022), (-0.046, 0.046), "Steel", 0.0)
    finish("tack_box", [part], 600, reach=0.25, strength=0.9, floor=True)


def soap():
    """An open tin of saddle soap with its lid beside it, a sponge, and a cloth."""
    part = Part("Soap")
    part.lathe([(0.052, 0.0), (0.054, 0.004), (0.054, 0.034), (0.051, 0.036), (0.050, 0.030)], "Brass", 18, 30)
    part.lathe([(0.050, 0.0295), (0.030, 0.0275), (0.0, 0.0262)], "Trim", 18, 60, tone=0.95)
    with part.at((0.108, 0.004, 0.030), (0, 20, -5)):
        part.lathe([(0.055, 0.0), (0.056, 0.012), (0.054, 0.015), (0.0, 0.016)], "Brass", 18, 30)
        part.lathe([(0.036, 0.0165), (0.0, 0.0166)], "Door", 14, 30)
    with part.at((-0.105, 0.0, 0.032), (0, -24, 0)):
        part.box((-0.056, 0.056), (0.0, 0.046), (-0.036, 0.036), "Straw", 0.014, "", 1.05)
    finish("tack_soap", [part], 600, reach=0.12, strength=0.8, floor=True)


def rugs():
    """Three folded rugs in the colours of the house."""
    rng = k.seeded("rugs")
    part = Part("Rugs")
    y = 0.0
    for i, (mat, trim, high) in enumerate((("Door", "Trim", 0.066), ("Trim", "Door", 0.058), ("Door", "Trim", 0.062))):
        half, deep, turn = 0.235 - 0.008 * i, 0.165, rng.uniform(-3, 3)
        with part.at((rng.uniform(-0.008, 0.008), y, 0), (0, turn, 0)):
            # Folded twice: the front shows two rolls, one over the other
            for lap in range(2):
                r = high / 4
                cy = r + lap * 2 * r
                section = [(deep, cy - r * 0.98)] + [(deep + r * math.sin(math.radians(a)), cy - r * 0.98 * math.cos(math.radians(a))) for a in range(20, 180, 20)] + [(deep, cy + r * 0.98)]
                for (z0, y0), (z1, y1) in zip(section, section[1:]):
                    part._facing([(-half, y0, z0), (half, y0, z0), (half, y1, z1), (-half, y1, z1)], mat, None, k.Vector((0, (y0 + y1) / 2 - cy, 0.5 * (z0 + z1) - deep + 0.004)), 1.0)
                for s in (-1, 1):
                    part._facing([(s * half, cy - r * 0.98, -deep), (s * half, cy - r * 0.98, deep + r * 0.7), (s * half, cy + r * 0.98, deep + r * 0.7), (s * half, cy + r * 0.98, -deep)], mat, None, k.Vector((s, 0, 0)), 0.86)
            part.face([(-half, high * 0.99, deep), (half, high * 0.99, deep), (half, high * 0.99, -deep), (-half, high * 0.99, -deep)], mat, tone=1.02)
            for s in (-1, 1):       # a braid near each end
                x = s * (half - 0.032)
                part.strap([(x, high * 0.995 + 0.0015, -deep)] + [(x, high * 0.995 + 0.0015, deep * 0.9), (x, high * 0.80, deep + high / 4 + 0.0015), (x, high * 0.10, deep + high / 4 + 0.0015)], 0.016, 0.002, trim, up=(0, 1, 0))
        y += high
    finish("tack_rugs", [part], 420, reach=0.3, strength=0.9, floor=True)


def jar():
    """A jar with pencils, a hoof pick and a brush in it."""
    part = Part("Jar")
    part.lathe([(0.040, 0.0), (0.045, 0.004), (0.045, 0.088), (0.040, 0.098), (0.041, 0.108), (0.037, 0.108), (0.036, 0.090)], "Trim", 16, 35, tone=0.96)
    part.lathe([(0.0455, 0.030), (0.0455, 0.056)], "Door", 16, 35)
    part.lathe([(0.036, 0.0895), (0.0, 0.089)], "Black", 12, 40)
    for (x, z), (dx, dz), long, mat, r in (((-0.012, 0.006), (-0.022, 0.004), 0.128, "Brass", 0.0044), ((0.010, -0.004), (0.018, -0.010), 0.140, "Pad", 0.0044), ((0.004, 0.014), (0.006, 0.020), 0.112, "Navy", 0.0044), ((-0.004, -0.014), (-0.008, -0.022), 0.150, "Wood", 0.0060)):
        part.tube([(x, 0.080, z), (x + dx, 0.080 + long, z + dz)], r, mat, 6, ends="b")
    part.ball((-0.012, 0.236, -0.036), 0.013, "Straw", 8, 5, squash=1.6)
    finish("tack_jar", [part], 480, reach=0.12, strength=0.8, floor=True)


def slate():
    """A slate in a wooden frame. It stands upright here; the game leans it back."""
    stand, face = Part("Stand"), Part("Slate")
    w, h, r = 0.460, 0.360, 0.030
    face.face([(-w / 2 + r, r, 0.006), (w / 2 - r, r, 0.006), (w / 2 - r, h - r, 0.006), (-w / 2 + r, h - r, 0.006)], "Black")
    stand.box((-w / 2, w / 2), (0.0, r), (-0.012, 0.014), "Wood", 0.004, "", 1.05, along="x")
    stand.box((-w / 2, w / 2), (h - r, h), (-0.012, 0.014), "Wood", 0.004, "", 1.08, along="x")
    for s in (-1, 1):
        stand.box(sorted((s * w / 2, s * (w / 2 - r))), (r + 0.0005, h - r - 0.0005), (-0.0115, 0.0135), "Wood", 0.004, "yY", 1.05, along="y")
    stand.face([(w / 2 - r, r, -0.010), (-w / 2 + r, r, -0.010), (-w / 2 + r, h - r, -0.010), (w / 2 - r, h - r, -0.010)], "Wood", tone=0.7)
    stand.tube([(-w / 2 + 0.05, h, 0.0), (-0.02, h + 0.045, 0.004), (0.02, h + 0.045, 0.004), (w / 2 - 0.05, h, 0.0)], 0.0022, "Leather", 5)
    finish("tack_slate", [stand, face], 420, reach=0.08, strength=0.5)


k.run({"tack_hook": hook, "tack_pin": pin, "tack_sign": sign, "tack_bridle": bridle, "tack_halter": halter, "tack_silks": silks, "tack_rail": rail, "tack_bench": bench,
       "tack_saddle": saddle, "tack_box": box, "tack_soap": soap, "tack_rugs": rugs, "tack_jar": jar, "tack_slate": slate})
