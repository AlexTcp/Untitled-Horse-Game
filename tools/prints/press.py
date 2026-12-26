"""Prints the pictures on the training cards, letters and barns: hand-coloured engravings on cream paper.

    python tools/prints/press.py PLATES [NAME ...] [--out assets/prints]

PLATES is the folder the print room of the game has filled (`demo=Prints to=PLATES`, see game/Dev/PrintRoom.cs): for each
picture its colours (_c), which way the surfaces face (_n), how far away they are (_d), the same of the figures alone (_m), and
steam and breath on black (_s).
Nothing in here is drawn from another picture. The same plates give the same prints.
"""
import argparse, os, zlib
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
from scipy import ndimage as nd

PAPER = np.array([0xF3, 0xE9, 0xD2]) / 255
INK = np.array([0x2A, 0x22, 0x1E]) / 255
GREY = np.array([.30, .59, .11])
CARD, LETTER, RACE, COURSE, BARN = (172, 112), (620, 232), (812, 232), (440, 232), (220, 138)          # what they fill in the game, in units of the interface

# How the figures sit in a print: air above, beside and below them in parts of their height and width, and the least part of
# the plate's height that is shown. The corners above belong to the tabs of the card.
USUAL, WIDE = (.17, .06, .06, .40), (.06, .04, .05, .50)
NIGHT = {"early_start": .5, "film_study": .4, "letters/bad_night": 1, "letters/no_runners": .8, "races/harvest_moon_stakes": .35, "races/little_dipper_stakes": .35}
# What only a printer can put into a sky: where it stands in the picture, from 0 to 1, and how large it is in units.
MOON = {"races/harvest_moon_stakes": (.42, .25, 46)}
STARS = {"races/little_dipper_stakes": [(.115, .30, 1), (.150, .215, .6), (.187, .165, .6), (.232, .175, .65), (.262, .285, .7), (.312, .245, .95), (.294, .115, .85)]}
# The colours of a late sky, at its top and at its foot.
DUSK = {"races/harvest_moon_stakes": ((.56, .52, .72), (.98, .84, .78)), "races/little_dipper_stakes": ((.23, .29, .52), (.80, .70, .86))}
FRAMES = {"letters/bad_night": (.44, .30, .04, .60), "long_gallop": (.45, .10, .30, .22), "watch_works": (.10, .04, .02, .55), "ask_the_question": (.34, .06, .04, .40)}


def load(folder, name, part):
    return np.asarray(Image.open(f"{folder}/{name}_{part}.png").convert("RGB")).astype(np.float32) / 255


def away(plate):
    """Distance in metres from the two bytes it was written in. Nothing there is 1000 m."""
    far = (np.round(plate[..., 0] * 255) + plate[..., 1]) / 255
    far = np.where(plate[..., 2] < .5, 1, far)
    return 2 ** (far * np.log2(1001.)) - 1


def frame(figures, aspect, above, beside, below, least):
    """The part of the plate that is printed: the figures with some air round them."""
    h, w = figures.shape
    # Clods in the air and a far away rider do not count.
    label, count = nd.label(nd.binary_dilation(figures > .5, iterations=5))
    size = np.bincount(label.ravel())
    size[0] = 0
    figures = (size[label] > .12 * size.max()) & (figures > .5)
    rows, cols = figures.mean(1), figures.mean(0)
    ys, xs = np.nonzero(rows > .004)[0], np.nonzero(cols > .006)[0]
    x0, x1, y0, y1 = xs[0], xs[-1] + 1, ys[0], ys[-1] + 1
    high = max((y1 - y0) * (1 + above + below), (x1 - x0) * (1 + 2 * beside) / aspect, h * least)
    high = min(high, h, w / aspect)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2 - (above - below) / 2 * (y1 - y0)
    left = np.clip(cx - high * aspect / 2, 0, w - high * aspect)
    top = np.clip(cy - high / 2, 0, h - high)
    return left, top, left + high * aspect, top + high


def take(plane, box, size, smooth=True):
    """A part of a plane, brought to size."""
    kind = Image.LANCZOS if smooth else Image.NEAREST
    parts = [np.asarray(Image.fromarray(p.astype(np.float32), "F").resize(size, kind, box=box)) for p in (np.moveaxis(plane, -1, 0) if plane.ndim == 3 else [plane])]
    return np.stack(parts, -1) if plane.ndim == 3 else parts[0]


def paint(c, r):
    """Smooths a picture into dabs that end at its edges (after Kuwahara, with soft choice)."""
    n, light = 2 * (r // 2) + 1, c.mean(-1)
    mean = np.stack([nd.uniform_filter(c[..., i], n, mode="nearest") for i in range(3)], -1)
    vary = np.sqrt(np.maximum(nd.uniform_filter(light ** 2, n, mode="nearest") - nd.uniform_filter(light, n, mode="nearest") ** 2, 0))
    total, weight = 0, 0
    for dx, dy in ((1, 0), (.7, .7), (0, 1), (-.7, .7), (-1, 0), (-.7, -.7), (0, -1), (.7, -.7)):
        at = (int(round(dy * r / 2)), int(round(dx * r / 2)))
        k = 1 / (1e-3 + np.roll(vary, at, (0, 1))) ** 6
        total, weight = total + np.roll(mean, at, (0, 1)) * k[..., None], weight + k
    return total / weight[..., None]


def noise(rng, shape, scale):
    """Soft noise with a mean of 0, some -1 to 1."""
    small = rng.normal(size=(max(2, int(shape[0] / scale) + 3), max(2, int(shape[1] / scale) + 3)))
    big = nd.zoom(small, (shape[0] / (small.shape[0] - 2), shape[1] / (small.shape[1] - 2)), order=3)
    return big[:shape[0], :shape[1]] * .5


def stroke(edge, width, wobble):
    """A line of ink along the marked points. It swells and thins like one drawn by hand."""
    if not edge.any():
        return np.zeros(edge.shape, np.float32)
    d = nd.distance_transform_edt(~edge)
    half = width / 2 * (1 + .35 * wobble)
    return np.clip(half + .6 - d, 0, 1).astype(np.float32)


def thin(strength, threshold):
    """The ridges of an edge strength as lines one point wide."""
    gy, gx = nd.sobel(strength, 0), nd.sobel(strength, 1)
    size = np.hypot(gx, gy) + 1e-9
    flat = strength >= np.maximum(nd.map_coordinates(strength, np.indices(strength.shape) + np.stack([gy, gx]) / size, order=1), nd.map_coordinates(strength, np.indices(strength.shape) - np.stack([gy, gx]) / size, order=1))
    return flat & (strength > threshold)


def without_crumbs(edge, least, across=0):
    """Leaves out short bits of line, and whatever is no larger than `across` in either direction."""
    label, n = nd.label(edge, np.ones((3, 3)))
    if n == 0:
        return edge
    size = np.bincount(label.ravel())
    size[0] = 0
    if across:
        for i, (rows, cols) in enumerate(nd.find_objects(label)):
            if max(rows.stop - rows.start, cols.stop - cols.start) <= across:
                size[i + 1] = 0
    return size[label] >= least


def press(folder, name, shape, wide):
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    c, n, d, m = load(folder, name, "c"), load(folder, name, "n") * 2 - 1, away(load(folder, name, "d")), away(load(folder, name, "m"))
    # A course from high above is far away and no figure is in it: it is drawn as if it lay on a table.
    course = name.startswith("courses/")
    # A figure is only one where nothing stands before it: a horse in its stall ends at the half-door, also from far away.
    figures = ((m < 900) & (np.abs(m - d) < .004 * d + .03) & (not course)).astype(np.float32)
    if course:
        d = d / 40
    aspect = shape[0] / shape[1]
    # Pictures of races and barns were composed when they were taken.
    whole = course or name.startswith(("races/", "barns/"))
    box, size = (0, 0, figures.shape[1], figures.shape[0]) if whole else frame(figures, aspect, *FRAMES.get(name, WIDE if name.startswith("letters/") else USUAL)), (wide, int(round(wide / aspect)))
    c, n, near = np.clip(take(c, box, size), 0, 1), take(n, box, size), take(1 / d, box, size, False)
    fig = take(figures, box, size, False) > .5
    h, w = fig.shape
    unit = wide / shape[0]                    # points of the print for one unit of the interface
    # Clods in the air are specks of colour, not figures.
    label, count = nd.label(fig)
    sizes = np.bincount(label.ravel())
    clods = fig & (sizes[label] < (3.2 * unit) ** 2)
    fig &= ~clods
    metres = 1 / np.maximum(near, 1e-3)
    sky = nd.gaussian_filter((metres > 700).astype(np.float32), .25 * unit)
    if name in DUSK:
        # The day goes from the top of the sky down.
        down, (top_, foot) = np.linspace(0, 1, h)[:, None, None], np.array(DUSK[name])
        c = c * (1 - sky[..., None] * (1 - (top_ * (1 - down) + foot * down) ** (1.25 - down)))
    far = np.clip(np.log(np.maximum(metres, 1)) / np.log(260), 0, 1)
    away_ = np.clip((metres - 12) / 30, 0, 1)

    # ---- Contrast: mist is lifted, more from the figures than from what is behind them ----
    grey = c @ GREY
    inside = grey[fig] if fig.mean() > .01 else grey
    low, top = np.percentile(inside, 3), max(np.percentile(grey, 97), .50)
    night = NIGHT.get(name, 0)
    lift = nd.gaussian_filter(np.where(fig, .85, .35), .3 * unit) * low * (1 - night)
    c = np.clip((c - lift[..., None]) / (top - lift[..., None]) * .97, 0, 1)
    sharp = c @ GREY
    light = nd.gaussian_filter(sharp, .10 * unit)

    # ---- Where the lines go ----
    lap = np.abs(nd.convolve1d(near, [1, -2, 1], 0)) + np.abs(nd.convolve1d(near, [1, -2, 1], 1))
    step = lap / np.maximum(near, 1e-4)
    turn = sum(np.abs(np.roll(n[..., i], 1, a) - np.roll(n[..., i], -1, a)) for i in range(3) for a in (0, 1))
    tint = nd.gaussian_gradient_magnitude(light, .16 * unit)
    smooth = nd.gaussian_filter(turn, .10 * unit)
    outline = fig ^ nd.binary_erosion(fig, iterations=1)
    wobble = noise(rng, (h, w), 9 * unit)
    inner = without_crumbs(thin(smooth, .50) & fig, 5 * unit) | without_crumbs(thin(tint, .16 / unit) & fig, 6 * unit) | ((step > .05) & fig)
    near_clods = nd.binary_dilation(clods, iterations=3)
    behind = without_crumbs(((step > .10) & (near > 1 / 260)) & ~fig & ~near_clods, (3 if course else 7) * unit, 0 if course else 6 * unit * whole)
    boards = without_crumbs((thin(smooth, .34) | thin(tint, .20 / unit)) & (near > 1 / 24) & ~fig, 9 * unit)
    ink = np.maximum(stroke(outline, 1.0 * unit, wobble), .80 * stroke(inner, .52 * unit, wobble))
    # Eyes, brows, buttons: small and darker than what is round them.
    small = nd.gaussian_filter(sharp, .85 * unit) - nd.gaussian_filter(sharp, .16 * unit)
    ink = np.maximum(ink, .85 * np.clip((small / np.maximum(sharp, .12) - .16) * 6, 0, 1) * nd.binary_erosion(fig, iterations=max(1, int(.8 * unit))))
    ink = np.maximum(ink, (.62 - .42 * far) * stroke(behind, .46 * unit, wobble) * ~fig)
    ink = np.maximum(ink, .46 * (1 - away_) * stroke(boards, .42 * unit, wobble) * ~fig)

    # ---- The washes: small dabs close by, broad ones in the distance ----
    broad = paint(paint(c, int(3.0 * unit)), int(2.0 * unit))
    k = nd.gaussian_filter(away_, .8 * unit)[..., None]
    dabs = np.where(fig[..., None], paint(c, max(3, int((1.5 if wide / unit < 200 else .9) * unit))), broad * k + paint(c, int(1.3 * unit)) * (1 - k))
    dabs = pigment(dabs, fig)
    # A few tones instead of all of them.
    tone = dabs.max(-1)
    steps = 5
    held = (np.floor(tone * steps) + nd.gaussian_filter((tone * steps % 1 > .5).astype(np.float32), .3 * unit)) / steps + .5 / steps
    dabs *= np.clip(1 + .55 * (held / np.maximum(tone, .02) - 1), .7, 1.35)[..., None]
    k = np.where(fig, .92, .46 if course else .64 - .16 * far + .38 * night)
    k = nd.gaussian_filter(k, .12 * unit) * (1 + .10 * noise(rng, (h, w), 16 * unit) + .06 * noise(rng, (h, w), 1.1 * unit))
    wash = np.clip(dabs, .01, 1) ** k[..., None]
    # Colour gathers at the edge of a wash.
    rim = nd.gaussian_filter(fig.astype(np.float32), .9 * unit)
    wash *= (1 - .10 * np.where(fig, np.clip(1 - rim, 0, 1), 0))[..., None]

    # ---- Hatching where it is dark, bent by the form ----
    yy, xx = np.mgrid[0:h, 0:w]
    pitch = 1.55 * unit
    dark = nd.gaussian_filter(1 - light, .35 * unit)
    way = (xx * .64 + yy * .77) / pitch + np.where(fig, 1.7 * n[..., 0] + 1.2 * n[..., 1], 0)
    cross = (xx * .80 - yy * .60) / pitch + np.where(fig, 1.4 * n[..., 0], 0)
    line = lambda phase, t: np.clip((t - np.abs((phase % 1) - .5) * 2) * pitch * .5 + .5, 0, 1)
    hatch = np.maximum(line(way, np.clip((dark - .52) * 1.1, 0, .42)), line(cross, np.clip((dark - .74) * 1.2, 0, .36)))
    hatch *= np.where(fig, .55, .30 * (1 - .7 * far))

    # ---- On paper ----
    grain = 1 + .020 * noise(rng, (h, w), .9 * unit) + .016 * noise(rng, (h, w), 7 * unit)
    out = PAPER * wash * grain[..., None]
    cover = np.clip(np.maximum(ink, hatch) * (.94 + .10 * noise(rng, (h, w), .8 * unit)), 0, 1)[..., None]
    out = out * (1 - cover) + INK * cover
    # Steam is left out of the washes: paper white, darker round it, with a few thin lines for its curls.
    shine = np.clip(take(load(folder, name, "s"), box, size), 0, 1) * (not course)
    steam = shine.max(-1)
    if np.percentile(steam, 99.7) > .05:
        # What shines at night has a colour of its own, and no curls.
        tint = nd.gaussian_filter(shine, (.4 * unit, .4 * unit, 0)) / np.maximum(nd.gaussian_filter(steam, .4 * unit), .02)[..., None]
        tint = 1 - .9 * night * (1 - tint)
        steam = np.clip(steam / np.percentile(steam, 99.7) * 1.15, 0, 1) ** 1.35
        soft = nd.gaussian_filter(steam, (.7 - .45 * night) * unit)
        round_it = np.clip(nd.gaussian_filter(steam, 6 * unit) * 2.2, 0, 1) * (1 - soft) * (1 - night)
        out = out * (1 - .20 * round_it)[..., None]
        out = out * (1 - .88 * soft)[..., None] + PAPER * np.array([1.02, 1.03, 1.05]) * tint * (.88 * soft)[..., None]
        ripple = nd.gaussian_filter(steam, 1.1 * unit) * 3.2 + .35 * noise(rng, (h, w), 5 * unit)
        curls = without_crumbs((np.floor(ripple) != np.floor(np.roll(ripple, 1, 0))) & (soft > .22) & (soft < .92), 8 * unit)
        curl = .34 * (night < .9) * stroke(curls, .42 * unit, wobble)[..., None]
        out = out * (1 - curl) + INK * curl
    if name in MOON or name in STARS:
        out = heaven(out, name, sky, unit, rng)
    # The colour stops a little short of the edge of the plate, never in a straight line.
    edge = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy)).astype(np.float32)
    ragged = edge - unit * (1.5 + 1.1 * noise(rng, (h, w), 11 * unit) + .5 * noise(rng, (h, w), 2.3 * unit))
    alpha = np.clip(ragged / (.55 * unit) + .5, 0, 1)
    if course:
        # A map has no frame: the washes thin out into the page, first the broad ones, then what is drawn.
        reach = (np.abs(xx / w - .5) / .5) ** 3.6 + (np.abs(yy / h - .5) / .5) ** 3 + .10 * noise(rng, (h, w), 13 * unit) + .035 * noise(rng, (h, w), 3 * unit)
        alpha *= np.clip((1.02 - reach) / .20, 0, 1) ** (1 - .55 * cover[..., 0])
    out = out * (1 - .12 * np.clip(1 - np.abs(ragged / unit - .7) / .8, 0, 1) * alpha)[..., None]
    return Image.fromarray((np.dstack([np.clip(out, 0, 1), alpha]) * 255 + .5).astype(np.uint8), "RGBA")


def heaven(out, name, sky, unit, rng):
    """A moon or stars, behind whatever stands before the sky."""
    h, w = sky.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    if name in MOON:
        x, y, r = MOON[name][0] * w, MOON[name][1] * h, MOON[name][2] * unit
        away = np.hypot(xx - x, yy - y)
        glow = np.exp(-np.maximum(away - r, 0) / (.50 * r))[..., None] * sky[..., None]
        out = out * (1 - .62 * glow) + PAPER * np.array([1.03, .99, .84]) * .62 * glow
        disc = (np.clip(r - away + .5, 0, 1) * sky)[..., None]
        seas = sum(np.exp(-((xx - x - a * r) ** 2 + (yy - y - b * r) ** 2) / (2 * (s * r) ** 2)) for a, b, s in ((-.34, -.42, .15), (-.52, -.12, .10), (.10, -.52, .11), (.36, -.34, .13), (.52, -.02, .10), (-.16, -.08, .09), (.18, .12, .15), (-.38, .30, .12), (.02, .50, .09)))
        seas = np.clip((seas + .16 * noise(rng, (h, w), .16 * r) - .46) * 5, 0, 1)
        lines = np.clip(np.abs(((xx * .8 + yy * .6) / (1.5 * unit)) % 1 - .5) * 4 - 1, 0, 1)
        face = PAPER * np.array([1.05, 1.00, .80]) * (1 - .09 * seas - .17 * seas * lines)[..., None]
        out = out * (1 - disc) + np.clip(face, 0, 1) * disc
        ring = np.clip(1 - np.abs(away - r) / (.30 * unit), 0, 1) * sky * .7
        out = out * (1 - ring[..., None]) + INK * ring[..., None]
    shine = np.zeros((h, w), np.float32)
    def star(x, y, much):
        away = np.hypot(xx - x, yy - y)
        rays = np.exp(-np.abs(xx - x) / (.36 * unit)) * np.exp(-np.abs(yy - y) / (3.6 * unit * much)) + np.exp(-np.abs(yy - y) / (.36 * unit)) * np.exp(-np.abs(xx - x) / (3.6 * unit * much))
        return np.clip(np.clip(1.5 * unit * much - away + .5, 0, 1) + .75 * rays * (much > .5), 0, 1)
    for x, y, much in STARS.get(name, []):
        shine = np.maximum(shine, star(x * w, y * h, much))
    if name in STARS:
        # A thin line from star to star, not quite touching them: the handle first, then round the bowl.
        spots = [np.array([x * w, y * h]) for x, y, _ in STARS[name]]
        for a, b in [*zip(spots, spots[1:]), (spots[-1], spots[3])]:
            along = (b - a) / np.linalg.norm(b - a)
            on = (xx - a[0]) * along[0] + (yy - a[1]) * along[1]
            off = np.abs((xx - a[0]) * along[1] - (yy - a[1]) * along[0])
            shine = np.maximum(shine, .55 * np.clip(.30 * unit - off + .5, 0, 1) * (on > 4 * unit) * (on < np.linalg.norm(b - a) - 4 * unit))
        for _ in range(46):
            x, y = rng.random() * w, rng.random() ** 1.6 * h * .55
            shine = np.maximum(shine, .75 * star(x, y, .16 + .18 * rng.random()))
    shine = (shine * sky)[..., None]
    return out * (1 - shine) + np.array([1, .985, .90]) * shine


def pigment(c, fig):
    """What the colours of the screen are in the paint box: nothing glows, browns stay brown, greens lean to olive."""
    grey = (c @ GREY)[..., None]
    apart = c - grey
    strong = np.sqrt((apart ** 2).sum(-1, keepdims=True)) / np.maximum(grey, .05)
    c = grey + apart * np.where(fig[..., None], 1.22, 1.04) / (1 + .62 * strong)
    return np.clip(c * np.array([.985, 1, 1.02]), 0, 1)


def make(folder, name, out):
    kind = os.path.dirname(name)
    shape, wide, size = {"letters": (LETTER, 1860, (1240, 464)), "races": (RACE, 2436, (1624, 464)), "courses": (COURSE, 2200, (880, 464)), "barns": (BARN, 1540, (704, 440))}.get(kind, (CARD, 1100, (512, 332)))
    print_ = press(folder, name, shape, wide).resize(size, Image.LANCZOS)
    print_.save(f"{out}/{name}.webp", quality=88, method=6)
    return name


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("plates"); a.add_argument("names", nargs="*"); a.add_argument("--out", default="assets/prints")
    o = a.parse_args()
    folders = [""] + [d + "/" for d in ("letters", "races", "courses", "barns") if os.path.isdir(f"{o.plates}/{d}")]
    names = o.names or sorted(d + f[:-6] for d in folders for f in os.listdir(f"{o.plates}/{d}") if f.endswith("_c.png"))
    for name in names:
        os.makedirs(os.path.dirname(f"{o.out}/{name}"), exist_ok=True)
    with ProcessPoolExecutor(5) as presses:
        for done in presses.map(make, [o.plates] * len(names), names, [o.out] * len(names)):
            print(done, end=" ", flush=True)
    print()


if __name__ == "__main__":
    main()
