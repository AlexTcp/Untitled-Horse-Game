"""The relief of a fit thoroughbred seen from the side: muscles, tendons, veins and the bones of the face, for horse.gdshader.

    python tools/textures/horse.py

Writes assets/textures/horse_relief.png, worked out from the lists below (numpy, scipy and Pillow). Places are measured as in
tools/blender/horse_shape.py: metres forward of the middle of the body, and height. The picture covers FROM to TO; the shader lays
it on both sides of the horse from its resting place.

Red and green hold the slope of the surface (forward and up, 0.5 is level, 1.0 a slope of SLOPE), blue how far a place lies out of
its surroundings (0.5 level): furrows are dark and the backs of the muscles light. Alpha holds the hair: light and dark strands that
follow the way it lies (assets/models/horse_hair.json).
"""
import json
import os

import numpy as np
from PIL import Image
from scipy.interpolate import splev, splprep
from scipy.ndimage import distance_transform_edt, gaussian_filter, map_coordinates
from PIL import ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "textures")
FROM, TO = (-1.0, 0.0), (1.75, 2.2)
WIDE = 2048
CELL = (TO[0] - FROM[0]) / WIDE
HIGH = int(round((TO[1] - FROM[1]) / CELL))
SLOPE = 0.9


def H(s, u):
    """A place on the head: metres down the face from the poll, and out of it (`horse_shape.H`)."""
    return 1.150 + .655 * s + .756 * u, 1.930 - .756 * s + .655 * u


# ---- muscles: height in millimetres, how far in from its edge it goes on rising (m), and the outline ----------------------

MUSCLES = [
    # Shoulder.
    ("supraspinatus", 5, .046, [(.515, 1.560), (.570, 1.555), (.660, 1.445), (.752, 1.290), (.792, 1.180), (.742, 1.160), (.665, 1.285), (.565, 1.440), (.508, 1.525)]),
    ("infraspinatus", 6, .054, [(.440, 1.540), (.487, 1.520), (.560, 1.425), (.655, 1.272), (.722, 1.165), (.660, 1.130), (.578, 1.245), (.485, 1.390), (.425, 1.485)]),
    ("deltoid", 4, .042, [(.548, 1.262), (.652, 1.128), (.645, 1.065), (.592, 1.048), (.540, 1.115), (.512, 1.215)]),
    ("triceps long", 14, .090, [(.355, 1.440), (.418, 1.425), (.495, 1.330), (.545, 1.215), (.522, 1.110), (.478, 1.015), (.424, .962), (.388, .990), (.358, 1.110), (.330, 1.290)]),
    ("triceps side", 11, .055, [(.505, 1.140), (.572, 1.082), (.606, 1.010), (.576, .940), (.510, .922), (.462, .952), (.482, 1.045)]),
    ("arm", 6, .034, [(.640, 1.072), (.694, 1.060), (.672, .985), (.616, .930), (.596, .985)]),
    ("breast", 12, .070, [(.740, 1.150), (.812, 1.160), (.812, 1.060), (.760, .975), (.690, .925), (.662, .960), (.705, 1.045)]),
    # Trunk.
    ("latissimus", 5, .100, [(.285, 1.520), (.335, 1.420), (.312, 1.250), (.340, 1.080), (.250, 1.100), (.110, 1.270), (-.020, 1.410), (.030, 1.490), (.170, 1.530)]),
    ("back", 5, .060, [(-.215, 1.600), (-.080, 1.590), (.080, 1.590), (.230, 1.620), (.245, 1.520), (.100, 1.462), (-.060, 1.455), (-.200, 1.480), (-.262, 1.530)]),
    ("lower chest", 7, .055, [(.405, 1.000), (.360, 1.058), (.200, 1.040), (.040, 1.012), (-.040, .990), (.060, .900), (.240, .840), (.390, .840)]),
    ("flank", 7, .110, [(-.030, 1.330), (.030, 1.150), (-.050, 1.030), (-.190, 1.040), (-.270, 1.120), (-.262, 1.240), (-.170, 1.360)]),
    # Quarters.
    ("gluteus", 11, .140, [(-.225, 1.500), (-.280, 1.660), (-.420, 1.700), (-.560, 1.660), (-.625, 1.545), (-.560, 1.420), (-.470, 1.362), (-.370, 1.382), (-.268, 1.432)]),
    ("tensor", 12, .055, [(-.250, 1.442), (-.312, 1.420), (-.385, 1.330), (-.420, 1.190), (-.432, 1.065), (-.392, 1.020), (-.340, 1.100), (-.285, 1.260)]),
    ("biceps femoris", 18, .100, [(-.608, 1.535), (-.558, 1.405), (-.465, 1.338), (-.422, 1.255), (-.440, 1.110), (-.460, .985), (-.520, .915), (-.582, .950), (-.625, 1.090), (-.655, 1.280), (-.668, 1.440)]),
    ("semitendinosus", 14, .065, [(-.665, 1.520), (-.712, 1.490), (-.785, 1.350), (-.815, 1.200), (-.785, 1.040), (-.730, .930), (-.662, .865), (-.622, .912), (-.638, 1.060), (-.668, 1.230), (-.682, 1.390)]),
    ("vastus", 7, .045, [(-.398, 1.150), (-.325, 1.060), (-.352, .985), (-.402, .945), (-.448, .975), (-.430, 1.070)]),
    ("kneecap", 6, .030, [(-.360, .965), (-.416, .985), (-.450, .945), (-.434, .895), (-.386, .895)]),
    # Gaskin and hock.
    ("long extensor", 9, .036, [(-.425, .905), (-.510, .905), (-.572, .832), (-.632, .742), (-.672, .655), (-.622, .645), (-.555, .705), (-.480, .785)]),
    ("side extensor", 6, .022, [(-.540, .905), (-.602, .872), (-.652, .782), (-.684, .700), (-.664, .678), (-.624, .755), (-.575, .832)]),
    ("gastrocnemius", 10, .038, [(-.600, .935), (-.675, .912), (-.722, .850), (-.722, .775), (-.684, .752), (-.644, .820)]),
    ("point of hock", 5, .022, [(-.802, .632), (-.752, .668), (-.728, .604), (-.744, .545), (-.798, .565)]),
    ("hock", 4, .024, [(-.712, .628), (-.642, .620), (-.648, .556), (-.712, .548)]),
    # Foreleg.
    ("radial extensor", 9, .030, [(.562, .940), (.606, .865), (.596, .755), (.585, .640), (.568, .548), (.538, .560), (.540, .680), (.535, .800), (.540, .900)]),
    ("common extensor", 4, .016, [(.528, .915), (.536, .800), (.539, .680), (.533, .565), (.517, .565), (.515, .700), (.508, .820), (.507, .905)]),
    ("flexors", 9, .032, [(.502, .915), (.505, .800), (.511, .680), (.511, .565), (.485, .555), (.466, .660), (.445, .765), (.428, .870), (.455, .925)]),
    ("knee", 4, .026, [(.585, .520), (.582, .440), (.555, .418), (.512, .418), (.498, .450), (.498, .515), (.532, .535)]),
    ("behind the knee", 5, .016, [(.504, .518), (.500, .468), (.474, .464), (.464, .498), (.478, .522)]),
    # Neck.
    ("brachiocephalic", 11, .056, [(1.050, 1.745), (1.034, 1.672), (.952, 1.528), (.872, 1.372), (.806, 1.215), (.752, 1.240), (.768, 1.360), (.832, 1.512), (.912, 1.650), (.992, 1.768)]),
    ("sternocephalic", 5, .024, [(1.056, 1.655), (1.034, 1.590), (.955, 1.468), (.884, 1.332), (.842, 1.215), (.820, 1.230), (.880, 1.372), (.958, 1.525)]),
    ("splenius", 6, .090, [(1.028, 1.925), (.990, 1.785), (.905, 1.665), (.812, 1.560), (.705, 1.545), (.662, 1.640), (.765, 1.755), (.905, 1.865)]),
    ("serratus", 7, .075, [(.700, 1.530), (.800, 1.542), (.850, 1.555), (.798, 1.435), (.746, 1.315), (.690, 1.400), (.640, 1.495)]),
    # Head.
    ("masseter", 11, .060, [H(.065, -.205), H(.095, -.112), H(.165, -.088), H(.255, -.100), H(.300, -.135), H(.255, -.190), H(.175, -.226), H(.110, -.232)]),
    ("nose bone", 3, .020, [H(.200, .020), H(.340, .010), H(.470, .000), H(.480, -.040), H(.335, -.046), H(.225, -.026)]),
    ("cheek", 5, .030, [H(.300, -.096), H(.410, -.082), H(.485, -.098), H(.470, -.130), H(.365, -.160), H(.308, -.150)]),
]

# ---- lines: height in millimetres (below 0 a furrow), half width in metres, fading at the ends, and the way it goes ----------------------

LINES = [
    # Bones close under the skin, and furrows between muscles.
    (3, .050, .5, [(-.505, 1.300), (-.545, 1.230)]),                                      # third trochanter
    (-5, .014, .6, [(-.575, 1.500), (-.560, 1.300), (-.550, 1.120), (-.565, .985)]),      # within the great muscle of the thigh
    (-4, .012, .6, [(-.500, 1.330), (-.482, 1.160), (-.500, 1.010)]),
    (-4, .012, .5, [(.420, 1.360), (.435, 1.200), (.462, 1.080)]),                        # within the triceps
    (-3, .014, .5, [(.700, 1.560), (.790, 1.640), (.900, 1.735)]),
    (5, .018, .5, [(.690, 1.480), (.800, 1.590), (.905, 1.700), (1.000, 1.810)]),         # the neck's bones
    (-6, .012, .4, [(1.032, 1.640), (.950, 1.505), (.878, 1.360), (.822, 1.225)]),        # the vein's furrow
    # Tendons.
    (6, .0085, .3, [(-.708, .800), (-.735, .715), (-.780, .640)]),
    (-5, .010, .4, [(-.690, .770), (-.715, .700), (-.742, .650)]),
    (4, .0060, .2, [(-.764, .520), (-.763, .360), (-.764, .215)]),
    (-4, .0050, .2, [(-.747, .500), (-.746, .350), (-.748, .225)]),
    (3, .0070, .2, [(-.722, .470), (-.724, .330), (-.724, .220)]),
    (4, .0060, .2, [(.500, .400), (.500, .300), (.500, .205)]),
    (-4, .0050, .2, [(.517, .405), (.517, .300), (.515, .215)]),
    (3, .0070, .2, [(.536, .400), (.537, .300), (.538, .215)]),
    (4, .012, .4, [(-.765, .185), (-.740, .165), (-.722, .150)]), (4, .012, .4, [(.500, .180), (.522, .160), (.545, .145)]),      # fetlocks
    # Face.
    (6, .0085, .3, [H(.195, -.088), H(.265, -.080), H(.340, -.074), H(.405, -.070)]),     # cheek ridge
    (5, .0100, .4, [H(.120, -.030), H(.150, -.010), H(.190, -.004), H(.228, -.022)]),     # brow
    (-4, .0220, .5, [H(.070, -.045), H(.115, -.040)]),                                    # hollow above it
    (-4, .0080, .5, [H(.245, -.055), H(.330, -.058), H(.420, -.060)]),
    (4, .0065, .4, [H(.520, -.030), H(.555, -.028), H(.578, -.048), H(.572, -.072)]),     # nostril's rim
    (-3, .0060, .5, [H(.470, -.112), H(.492, -.122), H(.502, -.140)]),                    # corner of the lips
    (-3, .0040, .5, [H(.205, -.075), H(.232, -.070)]), (-3, .0035, .5, [H(.170, -.022), H(.205, -.016)]),                          # folds of the lids
]

VEINS = [
    (3.2, .0042, [(.418, .985), (.350, 1.018), (.265, 1.030), (.180, 1.022), (.090, 1.034), (.000, 1.046), (-.080, 1.078), (-.150, 1.118)]),
    (2.4, .0032, [(.265, 1.030), (.215, 1.066), (.180, 1.110), (.130, 1.140)]), (2.2, .0030, [(.090, 1.034), (.050, 1.082), (-.010, 1.110), (-.040, 1.160)]),
    (2.2, .0030, [(-.080, 1.078), (-.120, 1.070), (-.180, 1.082)]),
    (2.6, .0036, [(-.255, 1.330), (-.232, 1.250), (-.246, 1.180), (-.222, 1.110)]),
    (2.8, .0036, [(-.440, .900), (-.500, .855), (-.548, .790), (-.606, .730), (-.655, .640), (-.690, .560)]),
    (2.4, .0032, [(-.548, .790), (-.560, .860), (-.590, .905)]),
    (2.8, .0036, [(.610, .960), (.596, .880), (.578, .800), (.566, .700), (.556, .610), (.552, .540)]),
    (2.2, .0030, [(.470, 1.000), (.512, .955), (.530, .890)]), (2.2, .0030, [(.560, 1.330), (.600, 1.240), (.590, 1.170), (.622, 1.110)]),
    (2.2, .0030, [(-.480, 1.000), (-.520, 1.060), (-.515, 1.130)]), (2.0, .0028, [(-.700, 1.050), (-.690, .980), (-.700, .920)]),
    (3.0, .0036, [H(.262, -.112), H(.300, -.094), H(.350, -.088), H(.395, -.062), H(.440, -.048), H(.490, -.040)]),
    (2.6, .0032, [H(.395, -.062), H(.425, -.088), H(.470, -.092), H(.515, -.086)]), (2.4, .0032, [H(.350, -.088), H(.385, -.110), H(.440, -.118)]),
    (2.4, .0032, [H(.120, -.105), H(.180, -.112), H(.262, -.112)]), (2.2, .0030, [H(.205, -.030), H(.250, -.036), H(.300, -.030)]),
    (2.4, .0032, [(.905, 1.470), (.880, 1.520), (.890, 1.580)]),
]

RIBS = [((.215 - .062 * i, 1.415 - .008 * i), (.150 - .070 * i, 1.240), (.140 - .074 * i, 1.090 + .006 * i)) for i in range(7)]


def pixel(p):
    return (p[0] - FROM[0]) / CELL, (TO[1] - p[1]) / CELL


def rounded(points, closed, n=160):
    p = np.array(points)
    if closed:
        p = np.concatenate([p, p[:1]])
    k = min(3, len(p) - 1)
    tck, _ = splprep(p.T, s=0, per=closed, k=k)
    return np.stack(splev(np.linspace(0, 1, n), tck), 1)


def inside(points):
    """How far each pixel lies inside an outline, in metres, below 0 outside of it; worked out in the box around it."""
    line = [pixel(p) for p in rounded(points, True)]
    xs, ys = [p[0] for p in line], [p[1] for p in line]
    pad = int(.05 / CELL)
    x0, y0, x1, y1 = max(0, int(min(xs)) - pad), max(0, int(min(ys)) - pad), min(WIDE, int(max(xs)) + pad), min(HIGH, int(max(ys)) + pad)
    im = Image.new("L", (x1 - x0, y1 - y0))
    ImageDraw.Draw(im).polygon([(x - x0, y - y0) for x, y in line], fill=1)
    on = np.array(im) > 0
    return (slice(y0, y1), slice(x0, x1)), (distance_transform_edt(on) - distance_transform_edt(~on)) * CELL


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def stroke(height, mm, half, fade, points):
    """A ridge or a furrow with soft sides, thinning out toward its ends over a share `fade` of its length."""
    line = rounded(points, False, 60)
    pad = half * 2.6
    (x0, y1), (x1, y0) = pixel(line.min(0) - pad), pixel(line.max(0) + pad)
    x0, y0, x1, y1 = max(0, int(x0)), max(0, int(y0)), min(WIDE, int(x1) + 1), min(HIGH, int(y1) + 1)
    X, Y = np.meshgrid(FROM[0] + (np.arange(x0, x1) + .5) * CELL, TO[1] - (np.arange(y0, y1) + .5) * CELL)
    best, at = np.full(X.shape, 9.), np.zeros(X.shape)
    for i, (a, b) in enumerate(zip(line[:-1], line[1:])):
        way = b - a
        t = np.clip(((X - a[0]) * way[0] + (Y - a[1]) * way[1]) / (way @ way), 0, 1)
        d = np.hypot(X - a[0] - way[0] * t, Y - a[1] - way[1] * t)
        near = d < best
        best[near], at[near] = d[near], (i + t[near]) / (len(line) - 1)
    ends = smooth(np.minimum(at, 1 - at) / max(fade, 1e-3)) if fade > 0 else 1
    height[y0:y1, x0:x1] += mm * np.exp(-(best / half) ** 2) * ends


def relief():
    """The height of the skin over the plain model, in millimetres."""
    height = np.zeros((HIGH, WIDE))
    for _, mm, edge, points in MUSCLES:
        box, d = inside(points)
        height[box] = np.maximum(height[box], mm * (1 - (1 - np.clip(d / edge, 0, 1)) ** 2))
    height = .45 * gaussian_filter(height, .0055 / CELL) + .55 * gaussian_filter(height, .014 / CELL)
    for i, points in enumerate(RIBS):
        stroke(height, 2.2 - .12 * i, .013, .5, points)
    for line in LINES:
        stroke(height, *line)
    for mm, half, points in VEINS:
        stroke(height, mm * .50, half * 1.2, .3, points)
    return gaussian_filter(height, .0012 / CELL)


def hair():
    """Strands about 2 mm wide and a few centimetres long: noise drawn out along the way the hair lies."""
    with open(os.path.join(OUT, "..", "models", "horse_hair.json"), encoding="utf-8") as f:
        guides = json.load(f)["coat"]
    n = 8                                           # the direction is worked out on a coarse net
    Y, X = np.meshgrid(np.arange(HIGH // n + 2) * n, np.arange(WIDE // n + 2) * n, indexing="ij")
    f, z = FROM[0] + X * CELL, TO[1] - Y * CELL
    ahead, up = np.zeros(f.shape), np.zeros(f.shape)
    for (pf, pz), (df, dz) in guides:
        w = 1 / ((f - pf) ** 2 + (z - pz) ** 2 + .004) ** 2
        ahead += w * df
        up += w * dz
    long = np.hypot(ahead, up) + 1e-9
    y, x = np.meshgrid(np.arange(HIGH, dtype=float), np.arange(WIDE, dtype=float), indexing="ij")
    grain = gaussian_filter(np.random.default_rng(5).normal(0, 1, (HIGH, WIDE)), .75)
    total, weight = grain.copy(), 1.
    for way in (1, -1):
        py, px = y.copy(), x.copy()
        for k in range(1, 15):
            at = [py / n, px / n]
            px += way * 1.4 * map_coordinates(ahead / long, at, order=1)
            py -= way * 1.4 * map_coordinates(up / long, at, order=1)
            w = 1 - k / 15
            total += w * map_coordinates(grain, [py, px], order=1, mode="nearest")
            weight += w
    total /= total.std()
    return .5 + .17 * total


def main():
    height = relief()
    up, ahead = np.gradient(height / 1000, CELL)
    out = height - gaussian_filter(height, .022 / CELL)
    pixels = np.stack([.5 + .5 * ahead / SLOPE, .5 - .5 * up / SLOPE, .5 + out / 12, hair()], 2)
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(pixels, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, "horse_relief.png"))
    print("horse_relief.png %d x %d, steepest %.2f, highest %.1f mm" % (WIDE, HIGH, np.hypot(up, ahead).max(), height.max()))


if __name__ == "__main__":
    main()
