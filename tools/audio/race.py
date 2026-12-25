"""The gallop.

One stride of a galloping horse is four separate footfalls and then a moment in the air: hind, hind, fore, fore, nothing. At
racing pace that comes round about 2.3 times a second. The times here are the ones the animation uses (docs/ART.md).

A field is ten such horses, each with its own stride, its own weight and its own place in the bunch, and none in step with
another. Every horse makes a whole number of strides in the loop, so the join falls in the middle of the thunder like any other
moment.
"""
import numpy as np

from kit import (SR, clock, convolve, crackle, distance, drift, line, match, noise, passband, put, samples, sound, strike, swell,
                 unit)

LANDS = (0.00, 0.11, 0.31, 0.45)        # as parts of a stride: trailing hind, leading hind, trailing fore, leading fore
WEIGHS = (0.74, 0.80, 1.00, 0.92)       # the front feet carry more than half of the horse


def thump(r, high, low, fall, seconds, attack=0.004):
    """The ground giving way under half a ton: a low note that sinks as the soil packs."""
    n = samples(seconds)
    t = clock(n)
    f = low + (high - low) * np.exp(-t / 0.022)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR + r.uniform(-0.2, 0.2)) * np.exp(-6.91 * t / fall)
    return x * np.clip(t / attack, 0, 1) ** 0.7


def footfall(r, ground, front=True):
    """One hoof coming down at racing speed, heard from the rail."""
    size = r.uniform(0.92, 1.09)
    x = np.zeros(samples(0.62))
    if ground == "dirt":
        put(x, thump(r, 142 * size, 54 * size, 0.17, 0.3), 0.002, 1.0)
        put(x, unit(strike(np.array([118, 187, 274, 402]) * size, [0.075, 0.060, 0.045, 0.034], [1, 0.8, 0.6, 0.35], 0.2, 0.0045)), 0.002, 0.52)
        put(x, unit(strike(np.array([610, 905, 1420]) * size, [0.026, 0.020, 0.013], [1, 0.7, 0.3], 0.08, 0.0016)), 0.003, 0.17)
        n = samples(0.13)
        put(x, unit(noise(n, r, [(90, -6), (260, 0), (800, -5), (2000, -14), (6000, -34)]) * swell(n, 0.003, 0.085)), 0.001, 0.48)
        # The toe digs in and throws the cushion up behind: a rush of dirt, then clods coming down.
        n = samples(0.52)
        spray = line([(0, 0), (0.012, 0.35), (0.040, 1.0), (0.085, 0.42), (0.15, 0.10), (0.28, 0.045), (0.52, 0)], n) * r.uniform(0.8, 1.2)
        rush = noise(n, r, [(300, -14), (900, -2), (1900, 0), (3600, -6), (7500, -20), (14000, -40)]) * spray ** 1.25
        put(x, unit(rush), 0.004, 0.17)
        put(x, unit(crackle(n, 4200 * spray, r, [(640, 0.0066, 1.0), (1150, 0.0046, 0.9), (2000, 0.0031, 0.6), (3300, 0.0020, 0.3)], 0.8)), 0.004, 0.19)
    elif ground == "turf":
        put(x, thump(r, 112 * size, 46 * size, 0.21, 0.36, 0.006), 0.002, 1.0)
        put(x, unit(strike(np.array([92, 141, 212, 305]) * size, [0.095, 0.075, 0.052, 0.036], [1, 0.8, 0.5, 0.25], 0.22, 0.0075)), 0.002, 0.60)
        n = samples(0.15)
        put(x, unit(noise(n, r, [(80, -5), (200, 0), (520, -6), (1400, -19), (4000, -40)]) * swell(n, 0.006, 0.10)), 0.001, 0.44)
        # Roots tearing, and a divot landing a moment later.
        n = samples(0.40)
        tear = line([(0, 0), (0.020, 0.5), (0.055, 1.0), (0.10, 0.30), (0.20, 0.05), (0.40, 0)], n)
        put(x, unit(noise(n, r, [(350, -8), (900, 0), (1900, -5), (4000, -17), (9000, -38)]) * tear ** 1.3), 0.004, 0.105)
        put(x, unit(crackle(n, 1500 * tear, r, [(520, 0.0080, 1.0), (930, 0.0055, 0.8), (1700, 0.0036, 0.35)], 0.7)), 0.004, 0.085)
        if r.random() < 0.6:
            put(x, unit(strike(np.array([128, 205, 330]) * size, [0.05, 0.04, 0.03], [1, 0.7, 0.4], 0.12, 0.007)), r.uniform(0.17, 0.30), 0.045)
    else:
        put(x, thump(r, 128 * size, 56 * size, 0.13, 0.25, 0.005), 0.002, 0.72)
        put(x, unit(strike(np.array([126, 204, 312, 465]) * size, [0.060, 0.050, 0.038, 0.028], [1, 0.8, 0.6, 0.4], 0.18, 0.0035)), 0.002, 0.42)
        # Flat on water: a slap, a sheet of spray, the drops falling back, and the foot sucking free.
        n = samples(0.10)
        put(x, unit(noise(n, r, [(250, -8), (800, 0), (2200, -3), (5000, -10), (11000, -28)]) * swell(n, 0.0012, 0.055)), 0.001, 0.46)
        n = samples(0.56)
        sheet = line([(0, 0), (0.010, 0.5), (0.045, 1.0), (0.11, 0.55), (0.20, 0.22), (0.36, 0.06), (0.56, 0)], n) * r.uniform(0.8, 1.2)
        put(x, unit(noise(n, r, [(500, -16), (1500, -3), (3200, 0), (6000, -6), (12000, -26)]) * sheet ** 1.2), 0.004, 0.20)
        put(x, unit(crackle(n, 5200 * sheet, r, [(980, 0.0060, 0.9), (1750, 0.0042, 1.0), (2900, 0.0030, 0.8), (4700, 0.0019, 0.35)], 0.8)), 0.004, 0.22)
        n = samples(0.075)
        t = clock(n)
        suck = np.sin(2 * np.pi * np.cumsum(260 + 520 * (t / 0.075) ** 1.6) / SR) * np.sin(np.pi * t / 0.075) ** 2
        if r.random() < 0.45:
            put(x, suck * (1 + 0.5 * drift(n, 130, r)), 0.100 + r.uniform(0, 0.03), 0.05)
    if not front:
        x = passband(x, None, 5200, 1)
    return x


def snorting(r):
    """A horse at full stretch breathes once a stride, out as the front feet land: a short hard huff."""
    n = samples(0.17)
    x = noise(n, r, [(150, -16), (420, -3), (900, 0), (1700, -4), (3200, -13), (7000, -32)])
    return unit(x * line([(0, 0), (0.018, 0.8), (0.055, 1), (0.11, 0.5), (0.17, 0)], n))


def apart(r, counts, gains, seconds):
    """Where in its stride each horse starts, so that the field never falls into step and pumps like one big horse."""
    best, calm = None, 9.0
    window = np.hanning(15)
    for _ in range(60):
        shifts = r.random(len(counts))
        beats = np.zeros(int(seconds * 100))
        for shift, strides, gain in zip(shifts, counts, gains):
            for land, weight in zip(LANDS, WEIGHS):
                at = ((np.arange(strides) + land + shift) / strides * len(beats)).astype(int) % len(beats)
                np.add.at(beats, at, (gain * weight) ** 2)
        level = np.convolve(np.concatenate([beats, beats[:14]]), window, "valid")
        depth = level.std() / level.mean()
        if depth < calm:
            best, calm = shifts, depth
    return best


def field(r, ground, balance, seconds=10.4, horses=10):
    """The whole field going by for as long as one likes."""
    x = np.zeros(samples(seconds))
    feet = [[footfall(r, ground, leg >= 2) for _ in range(9)] for leg in range(4)]
    blows = np.zeros(len(x))
    # From the one on the rail in front of us to those on the far side of the bunch.
    metres = np.array([5, 7, 9, 12, 14, 17, 20, 24, 28, 33])[:horses]
    counts = np.array([24, 23, 25, 24, 22, 23, 24, 25, 23, 24])[:horses]
    gains = (6.0 / metres) ** 0.72
    shifts = apart(r, counts, gains, seconds)
    for h in range(horses):
        gain, strides, shift = gains[h], counts[h], shifts[h]
        sway, turn = r.uniform(0.02, 0.06), r.uniform(0, 6.28)
        lands = np.array(LANDS) + np.array([0, *r.normal(0, 0.012, 3)])
        weigh = np.array(WEIGHS) * np.exp(r.normal(0, 0.10, 4))
        speed = np.exp(r.normal(0, 0.07))                  # this horse's feet, heavier or lighter than the next one's
        own = [[distance(np.interp(np.arange(0, len(f) - 1, speed), np.arange(len(f)), f), metres[h] * 2.2) for f in leg] for leg in feet]
        come = 1 + 0.22 * np.sin(2 * np.pi * r.integers(1, 3) * np.arange(strides) / strides + r.uniform(0, 6.28))   # drawing near, dropping back
        for s in range(strides):
            for leg in range(4):
                u = (s + lands[leg] + shift) / strides
                at = seconds * (u + sway / strides * np.sin(2 * np.pi * u + turn)) + r.normal(0, 0.0042)
                level = gain * weigh[leg] * come[s] * np.exp(r.normal(0, 0.13))
                foot = own[leg][r.integers(9)]
                put(x, foot, at, level, loop=True)
                put(blows, np.ones(1), at, level, loop=True)
            if h < 4:
                at = seconds * (s + 0.36 + shift) / strides
                put(x, snorting(r), at, 0.070 * gain * np.exp(r.normal(0, 0.25)), loop=True)
    # The ground itself carries the blows from one end of the field to the other and runs them together.
    n = samples(0.42)
    soil = noise(n, r, [(24, -14), (42, 0), (78, -2), (130, -14), (300, -36)]) * swell(n, 0.018, 0.34)
    x += convolve(blows, soil / np.sqrt(np.sum(soil ** 2)), loop=True) * 0.30
    x = match(x, balance, loop=True)
    return x


# Third-octave balance from the rail: most of it is ground, and what tells the surfaces apart lies between 500 Hz and 5 kHz.
DIRT = [(40, -13), (63, -4), (100, 0), (160, -1), (250, -3), (400, -6), (630, -9), (1000, -12), (1600, -15), (2500, -19), (4000, -26), (6300, -34),
        (10000, -46)]
TURF = [(40, -10), (63, -2), (100, 0), (160, -2), (250, -5), (400, -9), (630, -13), (1000, -17), (1600, -22), (2500, -28), (4000, -36), (6300, -45),
        (10000, -56)]
WET = [(40, -15), (63, -6), (100, -1), (160, 0), (250, -2), (400, -4), (630, -6), (1000, -7), (1600, -8), (2500, -10), (4000, -15), (6300, -22),
       (10000, -34)]


@sound("hooves_dirt", loop=True)
def hooves_dirt(r):
    return field(r, "dirt", DIRT)


@sound("hooves_turf", loop=True)
def hooves_turf(r):
    return field(r, "turf", TURF)


@sound("hooves_wet", loop=True)
def hooves_wet(r):
    return field(r, "wet", WET)


@sound("canter", trim=-1, variants=3)
def canter(r, i):
    """One horse sent off to the training track. A canter has three beats: a hind foot, two feet almost together, a front foot."""
    x = np.zeros(samples(1.98))
    stride = (0.470, 0.488, 0.455)[i]
    for s in range(4):
        metres = 7 + 6.5 * s                            # it goes away from us
        gain = (7 / metres) ** 0.85
        for beat, weight, front in ((0.0, 0.80, False), (0.300, 0.62, False), (0.335, 0.76, True), (0.590, 1.0, True)):
            if s == 3 and beat > 0.5:
                continue
            foot = distance(footfall(r, "dirt", front), metres * 2)
            put(x, foot, 0.002 + (s + beat) * stride + (s + beat > 0) * r.normal(0, 0.006), gain * weight * np.exp(r.normal(0, 0.08)))
        put(x, snorting(r), (s + 0.62) * stride, 0.075 * gain)
    return x


@sound("hoof_dirt", variants=4)
def hoof_dirt(r, i):
    return footfall(r, "dirt")


@sound("hoof_turf", variants=4)
def hoof_turf(r, i):
    return footfall(r, "turf")
