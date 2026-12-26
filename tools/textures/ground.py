"""The ground close by, as pictures the shaders read: harrowed dirt, mown turf, the marks hooves leave, and dust.

    python tools/textures/ground.py [dirt|turf|prints|puffs|splash ...]

Every picture is worked out from a seed (numpy and Pillow), nothing is photographed. Each writes assets/textures/NAME.png.
In all but the splash red and green hold the slope of the surface (0.5 is level), so the sun of the scene does the shading.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, map_coordinates

TAU = 2 * np.pi
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "assets", "textures")


def waves(rng, n, size, octaves=1, fall=0.5):
    """Smooth noise from -1 to 1 that meets itself at the edges, with hills about `size` pixels apart."""
    total, weight = np.zeros((n, n)), 0
    for k in range(octaves):
        cells = max(1, int(round(n / size * 2 ** k)))
        grid = rng.uniform(-1, 1, (cells, cells))
        at = np.arange(n) * cells / n
        total += fall ** k * map_coordinates(grid, np.meshgrid(at, at, indexing="ij"), order=3, mode="grid-wrap")
        weight += fall ** k
    return total / weight


def lumps(rng, height, tone, count, small, large, power, flat=0.75, rise=1.0, where=None):
    """Drops crumbs of earth on a surface, the big ones first. Each has an outline of its own and a tone of its own."""
    n = height.shape[0]
    sizes = np.sort((small ** (1 - power) + rng.uniform(0, 1, count) * (large ** (1 - power) - small ** (1 - power))) ** (1 / (1 - power)))[::-1]
    for r in sizes:
        cy, cx = rng.uniform(0, n, 2) if where is None else where(rng)
        reach = int(np.ceil(r * 1.5)) + 1
        ys, xs = np.arange(int(cy) - reach, int(cy) + reach + 1), np.arange(int(cx) - reach, int(cx) + reach + 1)
        dy, dx = np.meshgrid(ys - cy, xs - cx, indexing="ij")
        turn, squeeze = rng.uniform(0, np.pi), rng.uniform(0.62, 1.0)
        u, v = (dx * np.cos(turn) + dy * np.sin(turn)) / r, (dy * np.cos(turn) - dx * np.sin(turn)) / (r * squeeze)
        a = np.arctan2(v, u)
        k = rng.uniform(0, TAU, 3)
        edge = 1 + 0.13 * np.sin(2 * a + k[0]) + 0.10 * np.sin(3 * a + k[1]) + 0.07 * np.sin(5 * a + k[2])
        d = np.sqrt(u * u + v * v) / edge
        inside = d < 1
        if where is not None:
            inside &= (ys[:, None] >= 0) & (ys[:, None] < n) & (xs[None, :] >= 0) & (xs[None, :] < n)
        if not inside.any():
            continue
        iy, ix = np.meshgrid(ys % n, xs % n, indexing="ij")
        top = height[int(cy) % n, int(cx) % n] + r * rise * flat * np.sqrt(np.clip(1 - d ** 2.4, 0, 1)) - 0.25 * r * flat
        take = inside & (top > height[iy, ix])
        height[iy[take], ix[take]] = top[take]
        own = rng.normal(0, 0.16)
        tone[iy[take], ix[take]] = 0.55 + own + 0.10 * (1 - d[take])


def slopes(height, wrap=True):
    mode = "wrap" if wrap else "edge"
    h = np.pad(height, 1, mode=mode)
    return (h[1:-1, 2:] - h[1:-1, :-2]) / 2, (h[2:, 1:-1] - h[:-2, 1:-1]) / 2


def write(name, r, g, b, a):
    os.makedirs(OUT, exist_ok=True)
    picture = np.stack([r, g, b, a], -1)
    Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + ".png"), optimize=True)
    print(name, picture.shape[1], "x", picture.shape[0], "mean", [round(float(c.mean()), 3) for c in (r, g, b, a)])


def dirt():
    """2.4 m of a dirt course. The harrow has gone from left to right. Blue is how high, alpha how light."""
    rng, n = np.random.default_rng(11), 1024
    across = np.arange(n)[:, None] * 15 / n + 0.16 * waves(rng, n, 180, 2) + 0.05 * waves(rng, n, 40)
    ridge = 0.5 + 0.5 * np.cos(across * TAU)
    worn = np.clip(0.62 + 0.5 * waves(rng, n, 200, 2), 0.12, 1)
    height = 5.6 * worn * ridge ** 1.3 + 1.5 * waves(rng, n, 60, 3)
    tone = 0.46 + 0.10 * waves(rng, n, 90, 3) + 0.10 * (ridge - 0.5) * worn
    lumps(rng, height, tone, 15000, 1.5, 15, 2.5)
    height += 0.35 * waves(rng, n, 5, 2)
    height = gaussian_filter(height, 0.7, mode="wrap")
    dx, dy = slopes(height)
    deep = height - gaussian_filter(height, 13, mode="wrap")
    write("dirt", 0.5 + 0.40 * dx, 0.5 + 0.40 * dy, 0.5 + deep / 26, gaussian_filter(tone, 0.6, mode="wrap") + 0.018 * deep)


def turf():
    """1.6 m of mown turf from above. The mower went from left to right and laid the blades that way."""
    rng, n, fine = np.random.default_rng(12), 1024, 2
    high, light = Image.new("L", (n * fine, n * fine), 40), Image.new("L", (n * fine, n * fine), 70)
    on_high, on_light = ImageDraw.Draw(high), ImageDraw.Draw(light)
    count = 34000
    for i in range(count):
        x, y = rng.uniform(0, n * fine, 2)
        turn, length, wide = rng.normal(0, 0.55), rng.uniform(24, 62) * fine / 2, rng.uniform(1.8, 3.4) * fine / 2
        dx, dy = np.cos(turn) * length, np.sin(turn) * length
        nx, ny = -np.sin(turn) * wide, np.cos(turn) * wide
        up = int(60 + 190 * i / count)
        shade = int(np.clip(70 + 105 * i / count + rng.normal(0, 26), 0, 255))
        for ox in (0, -n * fine, n * fine):
            for oy in (0, -n * fine, n * fine):
                if -70 < x + ox < n * fine + 70 and -70 < y + oy < n * fine + 70:
                    blade = [(x + ox - nx, y + oy - ny), (x + ox + dx, y + oy + dy), (x + ox + nx, y + oy + ny)]
                    on_high.polygon(blade, fill=up)
                    on_light.polygon(blade, fill=shade)
    shrink = lambda p: np.asarray(p.resize((n, n), Image.BOX), float) / 255
    height, tone = shrink(high), shrink(light)
    dx, dy = slopes(gaussian_filter(height, 0.8, mode="wrap") * 9)
    deep = height - gaussian_filter(height, 9, mode="wrap")
    write("turf", 0.5 + 0.42 * dx, 0.5 + 0.42 * dy, 0.5 + deep * 0.9, tone)


def print_in_dirt(rng, n):
    """Half a metre with one step in it. The horse went up the picture. A hoof digs in with its toe and throws the earth back."""
    y, x = np.mgrid[0:n, 0:n] / n * 0.5 - 0.25                       # metres, y down
    y = -y - 0.02
    wobble = 0.012 * waves(rng, n, n / 5, 2)
    u, v = x / 0.066 + wobble * 9, (y - 0.03) / 0.078 + wobble * 9
    d = np.sqrt(u * u + np.where(v > 0, v * v, (v * 0.62) ** 2))
    bowl = -0.040 * np.clip(1 - d ** 2.2, 0, 1) * (0.55 + 0.45 * np.clip(v + 0.6, 0, 1))
    rim = 0.016 * np.exp(-((d - 1.18) / 0.20) ** 2) * (1 + 0.5 * waves(rng, n, n / 9))
    heap = 0.020 * np.exp(-(x / 0.085) ** 2 - ((y + 0.115) / 0.060) ** 2) * (1 + 0.6 * waves(rng, n, n / 10, 2))
    height = (bowl + rim + np.clip(heap, 0, 1)) * n / 0.5
    tone = 0.52 - 0.34 * np.clip(1.15 - d, 0, 1) + 0.20 * np.exp(-((d - 1.2) / 0.25) ** 2)
    scale = n / 256

    def behind(rng):
        far = abs(rng.normal(0, 0.10)) + 0.03
        return (0.5 + (far + 0.02) / 0.5) * n, (0.5 + rng.normal(0, 0.035 + 0.35 * far) / 0.5) * n

    lumps(rng, height, tone, 90, 2.2 * scale, 9 * scale, 1.7, where=behind)
    height = gaussian_filter(height, 0.8)
    dx, dy = slopes(height, False)
    cover = np.maximum(np.clip(1.75 - d, 0, 1), np.clip((height - 1.2 * scale) / (2.5 * scale), 0, 1))
    fade = np.clip((0.245 - np.maximum(abs(x), abs(y + 0.02))) / 0.03, 0, 1)
    return dx, dy, tone, np.clip(cover * 1.3, 0, 1) * fade


def print_in_turf(rng, n):
    """A divot: the sod is cut through and thrown back. Blue is 0 for bare earth and 1 for grass."""
    y, x = np.mgrid[0:n, 0:n] / n * 0.5 - 0.25
    y = -y - 0.02
    wobble = 0.030 * waves(rng, n, n / 7, 3)
    d = np.maximum(np.sqrt((x / 0.060) ** 2 + ((y - 0.02) / np.where(y > 0.02, 0.058, 0.090)) ** 2) + wobble * 9, 0)
    bowl = -0.030 * np.clip(1 - d ** 1.8, 0, 1)
    rim = 0.012 * np.exp(-((d - 1.1) / 0.14) ** 2)
    sod_y, sod_x = -rng.uniform(0.13, 0.17), rng.normal(0, 0.025)
    s = np.maximum(np.sqrt(((x - sod_x) / 0.050) ** 2 + ((y - sod_y) / 0.040) ** 2) + wobble * 11, 0)
    sod = 0.026 * np.clip(1 - s ** 2.4, 0, 1)
    height = (bowl + rim + sod) * n / 0.5
    grass = np.where(s < 1, 0.35 + 0.55 * np.clip(waves(rng, n, n / 12, 2) + 0.4, 0, 1), np.clip((d - 0.92) * 5, 0, 1))
    lumps(rng, height, grass, 34, 2 * n / 256, 6 * n / 256, 1.8, where=lambda r: ((0.5 + (abs(r.normal(0, 0.09)) + 0.05) / 0.5) * n, (0.5 + r.normal(0, 0.05) / 0.5) * n))
    height = gaussian_filter(height, 0.8)
    dx, dy = slopes(height, False)
    cover = np.maximum(np.clip((1.10 - d) * 6, 0, 1), np.clip((1.02 - s) * 6, 0, 1))
    cover = np.maximum(cover, np.clip((height - 1.0 * n / 256) / (1.5 * n / 256), 0, 1))
    fade = np.clip((0.245 - np.maximum(abs(x), abs(y + 0.02))) / 0.03, 0, 1)
    return dx, dy, grass, cover * fade


def prints():
    """Two rows of four: steps in dirt above, divots in turf below. Alpha is what covers the ground."""
    n, rows = 256, []
    for kind, make in enumerate((print_in_dirt, print_in_turf)):
        row = [make(np.random.default_rng(100 + 10 * kind + i), n) for i in range(4)]
        rows.append([np.concatenate([p[c] for p in row], 1) for c in range(4)])
    dx, dy, blue, alpha = (np.concatenate([row[c] for row in rows], 0) for c in range(4))
    write("prints", 0.5 + 0.40 * dx, 0.5 + 0.40 * dy, blue, alpha)


def puffs():
    """Two by two clouds of dust. Alpha is how thick it is, red and green which way its surface faces, blue some detail."""
    n, all_ = 256, []
    for i in range(4):
        rng = np.random.default_rng(300 + i)
        y, x = np.mgrid[0:n, 0:n] / n * 2 - 1
        body = np.zeros((n, n))
        for k in range(26):
            # Balls of dust, crowded in the middle and small at the rim.
            a, far = rng.uniform(0, TAU), abs(rng.normal(0, 0.30))
            r = np.clip(0.42 - 0.40 * far + rng.normal(0, 0.04), 0.10, 0.5)
            q = 1 - ((x - np.cos(a) * far) ** 2 + (y - np.sin(a) * far * 0.8) ** 2) / r ** 2
            body = np.maximum(body, np.sqrt(np.clip(q, 0, 1)) * r) + 0.10 * r * np.clip(q, 0, 1)
        body = gaussian_filter(body, 3.0) + 0.05 * waves(rng, n, n / 6, 4) * np.clip(body * 4, 0, 1)
        rim = np.clip((0.97 - np.hypot(x, y)) / 0.30, 0, 1)
        thick = np.clip(body * 1.9 - 0.10, 0, 1) * rim * rim * (3 - 2 * rim)
        dx, dy = slopes(gaussian_filter(body, 2) * n / 2, False)
        long = np.sqrt(dx * dx + dy * dy + 1)
        detail = 0.5 + 0.5 * waves(rng, n, n / 10, 4)
        all_.append([0.5 - 0.5 * dx / long, 0.5 + 0.5 * dy / long, detail, gaussian_filter(thick, 1.5)])
    joined = [np.concatenate([np.concatenate([all_[0][c], all_[1][c]], 1), np.concatenate([all_[2][c], all_[3][c]], 1)], 0) for c in range(4)]
    write("puffs", *joined)


def splash():
    """Two crowns of water, as a hoof beats them out of a puddle: jets that lean outward and break up into drops. Red to blue
    is how bright the water is, alpha how much of it there is. The foot of the crown is in the middle of the lower edge."""
    n, fine, both = 256, 4, []
    for i in range(2):
        rng = np.random.default_rng(700 + i)
        cover, light = Image.new("L", (n * fine, n * fine), 0), Image.new("L", (n * fine, n * fine), 90)
        on_cover, on_light = ImageDraw.Draw(cover), ImageDraw.Draw(light)

        def drop(x, y, r, bright):
            for draw, fill in ((on_cover, 255), (on_light, bright)):
                draw.ellipse([(x - r) * fine, (y - r * 1.15) * fine, (x + r) * fine, (y + r * 1.15) * fine], fill=fill)

        for k in range(120):
            lean = np.sign(rng.uniform(-1, 1)) * rng.uniform(0, 1) ** 0.6
            up = rng.uniform(0.12, 0.80) * (1 - 0.35 * abs(lean)) * n
            out = lean * rng.uniform(0.22, 0.48) * n
            foot = n * 0.5 + lean * rng.uniform(0.04, 0.20) * n
            wide, bright = rng.uniform(0.7, 2.6), int(rng.uniform(100, 250))
            until = rng.uniform(0.7, 1.0)
            for s in np.linspace(0, until, 70):
                # A jet slows as it rises and bends outward.
                x, y = foot + out * s, n * 0.985 - up * (1.9 * s - 0.9 * s * s)
                if np.sin(s * 47 + k * 1.7) + np.sin(s * 23 + k) < 1.3 - 1.7 * s:
                    drop(x, y, wide * (1 - 0.6 * s) + 0.3, bright)
            drop(foot + out * until, n * 0.985 - up * (1.9 * until - 0.9 * until ** 2), wide * rng.uniform(0.4, 0.75), 255)
        for k in range(260):
            a, far = rng.uniform(-1.35, 1.35), rng.uniform(0.12, 0.95) * n * 0.80
            x, y = n * 0.5 + np.sin(a) * far * 0.62, n * 0.97 - np.cos(a) * far
            if 4 < x < n - 4 and 4 < y:
                drop(x, y, rng.uniform(0.4, 1.9), int(rng.uniform(140, 255)))
        shrink = lambda picture: np.asarray(picture.resize((n, n), Image.BOX), float) / 255
        y, x = np.mgrid[0:n, 0:n] / n
        torn = np.clip(0.62 + 0.9 * waves(rng, n, n / 14, 3), 0.15, 1)
        spray = 0.62 * np.exp(-((x - 0.5) / 0.27) ** 2 - ((y - 1.0) / 0.26) ** 2) * torn
        edge = np.clip((0.5 - np.abs(x - 0.5)) / 0.05, 0, 1) * np.clip(y / 0.05, 0, 1)
        both.append((gaussian_filter(shrink(light), 0.6), np.clip(np.maximum(shrink(cover) * (0.35 + 0.65 * torn), spray), 0, 1) * edge))
    light, cover = (np.concatenate([both[0][c], both[1][c]], 1) for c in (0, 1))
    write("splash", light, light, light, cover)


JOBS = {"dirt": dirt, "turf": turf, "prints": prints, "puffs": puffs, "splash": splash}

if __name__ == "__main__":
    for job in sys.argv[1:] or JOBS:
        JOBS[job]()
