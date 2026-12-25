"""Trees, a clipped hedge and a flower bed (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_plants.py [-- tree_a hedge ...]
Axes and shapes: see envkit.py. Trees stand on the origin.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
import foliage
from envkit import Part, Vector

BURGUNDY, CREAM, BLUSH, GOLD = "#8E2A3A", "#F6EBD0", "#E2A9A0", "#E9C46A"


def limb(part, path, radii, sides=6, tone=0.92):
    part.tube(path, radii[0], "Bark", sides, "", tone, scales=[r / radii[0] for r in radii])


def trunk(part, rng, path, radii, sides=8, flare=1.75):
    """A trunk that spreads into roots at the foot."""
    turn = rng.random() * 6.28

    def ring(p, r, foot):
        out = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
            lobe = 1 + foot * (0.45 + 0.55 * math.cos(3 * a + turn))
            out.append(Vector((p[0] + r * lobe * math.cos(a), p[1], p[2] - r * lobe * math.sin(a))))
        return out

    x, y, z = path[0]
    r = radii[0]
    levels = [((x, y - 0.05, z), r, flare - 1), ((x, y + r * 0.55, z), r, (flare - 1) * 0.42), ((x, y + r * 1.7, z), r, 0.08)]
    levels += [(p, q, 0.0) for p, q in zip(path[1:], radii[1:])]
    rows = [ring(*level) for level in levels]

    def spot(u, v):
        return rows[round(v * (len(rows) - 1))][round(u * sides) % sides]

    part.grid(spot, sides, len(rows) - 1, "Bark", wrap=True, tone=lambda u, v: 0.80 + 0.20 * k.smooth(v * 2.2))


def tree_a():
    """A broad old shade tree, about as wide as it is tall."""
    rng = k.seeded("tree_a")
    t = Part("TreeA")
    trunk(t, rng, [(0, 0, 0), (0.06, 1.3, 0.0), (0.0, 2.5, 0.05)], [0.46, 0.38, 0.42], 9)
    for path, radii in (([(0.05, 2.2, 0.05), (0.85, 3.3, 0.35), (2.3, 4.6, 0.8)], (0.29, 0.22, 0.13)),
                        ([(-0.05, 2.2, 0), (-0.95, 3.2, 0.45), (-2.5, 4.3, 0.9)], (0.28, 0.21, 0.13)),
                        ([(0, 2.3, 0), (0.15, 3.8, -0.5), (0.3, 5.4, -1.0)], (0.29, 0.23, 0.15)),
                        ([(0, 2.3, 0.05), (-0.15, 3.4, 0.7), (0.1, 4.6, 1.9)], (0.22, 0.17, 0.10))):
        limb(t, path, radii, tone=0.72)
    crown = foliage.Clumps(rng, [((0.2, 7.6, -0.1), (3.0, 2.6, 2.9)), ((3.0, 5.7, 0.8), (2.3, 2.0, 2.2)), ((-2.8, 6.0, 0.6), (2.4, 2.1, 2.2)),
                        ((0.4, 5.1, 2.8), (2.4, 1.8, 1.9)), ((1.3, 5.8, -2.7), (2.5, 2.0, 2.0)), ((-1.8, 5.3, -2.5), (2.3, 1.9, 1.9)),
                        ((-3.9, 4.6, -0.3), (1.6, 1.4, 1.6))], 8)
    foliage.cover(t, crown, 1320)
    k.write("tree_a", [t], 1500)


def tree_b():
    """A round maple, neat and dense."""
    rng = k.seeded("tree_b")
    t = Part("TreeB")
    trunk(t, rng, [(0, 0, 0), (-0.03, 1.2, 0.02), (0.04, 2.2, 0.0)], [0.31, 0.25, 0.25], 8)
    for path, radii in (([(0.04, 2.0, 0), (0.6, 3.0, 0.3), (1.4, 4.0, 0.6)], (0.18, 0.13, 0.08)),
                        ([(0.02, 2.0, 0), (-0.6, 2.9, 0.25), (-1.4, 3.9, 0.5)], (0.18, 0.13, 0.08)),
                        ([(0.03, 2.0, 0), (0.0, 3.4, -0.2), (0.1, 5.0, -0.4)], (0.20, 0.16, 0.10))):
        limb(t, path, radii, tone=0.72)
    crown = foliage.Clumps(rng, [((0.0, 6.6, 0.0), (2.2, 2.2, 2.1)), ((1.7, 4.8, 0.6), (1.75, 1.7, 1.7)), ((-1.7, 4.6, 0.5), (1.75, 1.6, 1.7)),
                        ((0.1, 4.0, 1.6), (1.75, 1.4, 1.4)), ((0.1, 4.7, -1.6), (2.0, 1.8, 1.6))], 8)
    foliage.cover(t, crown, 1260, tint=(0.97, 0.98, 0.90))
    k.write("tree_b", [t], 1500)


def tree_c():
    """A tall lime tree with a high oval crown."""
    rng = k.seeded("tree_c")
    t = Part("TreeC")
    trunk(t, rng, [(0, 0, 0), (0.06, 1.7, 0.0), (0.0, 3.2, 0.03), (0.03, 5.6, 0.0), (0.05, 7.8, 0.0)], [0.37, 0.31, 0.28, 0.19, 0.10], 8)
    for path, radii in (([(0.0, 2.9, 0), (0.8, 4.1, 0.3), (1.6, 5.4, 0.5)], (0.17, 0.13, 0.08)),
                        ([(0.0, 3.2, 0), (-0.8, 4.4, 0.35), (-1.5, 5.6, 0.6)], (0.16, 0.12, 0.08))):
        limb(t, path, radii, tone=0.72)
    crown = foliage.Clumps(rng, [((0.1, 11.4, 0.0), (1.6, 2.0, 1.6)), ((0.9, 9.3, 0.6), (1.8, 1.8, 1.7)), ((-1.0, 8.7, -0.2), (1.8, 2.0, 1.8)),
                        ((1.4, 6.8, -0.2), (1.7, 1.7, 1.7)), ((-1.4, 6.2, 0.7), (1.6, 1.6, 1.6)), ((0.3, 5.9, 1.5), (1.6, 1.4, 1.4)),
                        ((-0.1, 7.0, -1.5), (1.7, 1.8, 1.4))], 7, 0.46)
    foliage.cover(t, crown, 1340, tint=(0.90, 0.95, 0.92))
    k.write("tree_c", [t], 1500)


def tree_d():
    """A Lombardy poplar: a tall flame of upright plumes."""
    rng = k.seeded("tree_d")
    t = Part("TreeD")
    trunk(t, rng, [(0, 0, 0), (0.02, 0.9, 0.0), (0.0, 2.4, 0.0)], [0.27, 0.22, 0.18], 8, 1.9)
    crown = foliage.Clumps(rng, [((0.05, 13.4, 0.0), (0.60, 3.0, 0.60)), ((0.35, 10.9, 0.15), (0.80, 3.0, 0.80)), ((-0.38, 9.6, -0.1), (0.85, 3.3, 0.85)),
                        ((0.42, 7.4, -0.35), (0.90, 3.1, 0.90)), ((0.32, 5.0, 0.50), (0.90, 2.9, 0.90)), ((-0.50, 5.2, 0.15), (0.90, 3.1, 0.90)),
                        ((0.10, 4.2, -0.50), (0.85, 2.4, 0.85))], 6, 0.34, melt=0.09, base=0.9, tall=2.6)
    foliage.cover(t, crown, 1400, tint=(0.86, 0.93, 0.90))
    k.write("tree_d", [t], 1500)


def hedge():
    """A clipped hedge, 2 m long. Tiles along x without a seam: its bumps and its light repeat with the same length."""
    rng = k.seeded("hedge")
    h = Part("Hedge")
    foliage.clipped(h, rng, [(-1 + 2 * i / 14, 0, 0) for i in range(15)], 0.70, 0.98, 0.15, tiled=True)
    k.write("hedge", [h], 650)


def flowerbed():
    """A bed 3 m long and 1.2 m deep in a low stone edging, planted in wavy bands that rise towards the back."""
    rng = k.seeded("flowerbed")
    bed = Part("FlowerBed")
    a, d = 1.5, 0.6
    for z in (-1, 1):
        for i in range(4):  # edging stones
            x0 = -a + i * 2 * a / 4
            zz = (d - 0.11, d) if z > 0 else (-d, -d + 0.11)
            bed.box((x0 + 0.004, x0 + 2 * a / 4 - 0.004), (0, 0.12), zz, "Stone", 0.0, "y", k.vary(rng, 0.12, 0.02))
    for x in (-1, 1):
        for i in range(2):
            xx = (a - 0.11, a) if x > 0 else (-a, -a + 0.11)
            bed.box(xx, (0, 0.12), (-0.485 + 0.485 * i, -0.004 + 0.485 * i), "Stone", 0.0, "y", k.vary(rng, 0.12, 0.02))
    bed.face([(-1.4, 0.08, 0.5), (1.4, 0.08, 0.5), (1.4, 0.08, -0.5), (-1.4, 0.08, -0.5)], "Soil")
    plants = []
    for n in range(6):  # geraniums at the back
        x = -1.15 + 2.30 * n / 5 + rng.uniform(-0.03, 0.03)
        plants.append(((x, 0.08, -0.23), 0.28, rng.uniform(0.38, 0.48), 5, (BURGUNDY, BURGUNDY, "#A5404A"), 0.088))
    for n in range(7):  # lower, paler plants in the gaps before them
        x = -1.19 + 2.38 * n / 6 + rng.uniform(-0.03, 0.03)
        plants.append(((x, 0.08, 0.09), 0.235, rng.uniform(0.23, 0.29), 3, (CREAM, BLUSH, CREAM), 0.082))
    foliage.bedding(bed, rng, plants, 452)
    for n in range(22):  # and a low edging
        x = -1.33 + 2.66 * n / 21
        z = 0.36 + 0.05 * (n % 2) + rng.uniform(-0.015, 0.015)
        foliage.bloom(bed, rng, (x, 0.17, z), (rng.uniform(-0.2, 0.2), 1, 0.45), 0.052, rng.choice((GOLD, GOLD, CREAM)), 5, False)
    bed.grid(lambda u, v: (-1.38 + 2.76 * u, (0.09, 0.17, 0.09)[round(v * 2)] + 0.012 * math.sin(u * 60), 0.485 - 0.21 * v), 10, 2, "Leaf",
             tone=lambda u, v: k.times((0.80, 0.94, 0.86), 0.62 + 0.16 * math.sin(u * 47)))
    k.shade_by_occlusion([bed], 0.6, reach=0.4)
    k.write("flowerbed", [bed], 1500)


MODELS = {"tree_a": tree_a, "tree_b": tree_b, "tree_c": tree_c, "tree_d": tree_d, "hedge": hedge, "flowerbed": flowerbed}

if __name__ == "__main__":
    k.run(MODELS)
