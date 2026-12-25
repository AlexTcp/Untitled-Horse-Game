"""The stable at first light: birds near and far, a little wind, straw, a bucket, and the horses themselves.

Bird songs are written as pitch lines, the way a field guide draws them: each species has its own shapes, its own speed and
its own way of repeating itself, and no bird ever sings a phrase exactly the same way twice.
"""
import numpy as np
from scipy.interpolate import PchipInterpolator

from kit import (SR, bump, clock, convolve, crackle, db, distance, drift, eq, fade, line, moving, noise, passband, put, samples,
                 sound, space, strike, swell, unit)

LENGTH = 54.0


# -------------------------------------------------------------------------------------------------------------- birds

def whistle(r, path, loud, overtones=(1.0, 0.045, 0.012), shake=0.004, buzz=0.0, buzz_rate=110.0):
    """One syllable: a pure tone led along `path` [(seconds, Hz)], as loud as `loud` [(seconds, 0 to 1)] says."""
    when, hz = zip(*path)
    n = samples(when[-1])
    t = clock(n)
    f = np.exp(PchipInterpolator(when, np.log(hz))(t)) * (1 + shake * drift(n, 60, r))
    turn = 2 * np.pi * np.cumsum(f) / SR
    x = sum(a * np.sin((k + 1) * turn) for k, a in enumerate(overtones))
    level = line(loud, n)
    level = np.convolve(level, np.hanning(samples(0.006)) / np.hanning(samples(0.006)).sum(), "same")
    if buzz:
        x = x * (1 - buzz * (0.5 + 0.5 * np.sin(2 * np.pi * buzz_rate * t + r.uniform(0, 6))))
    return fade(x * level * (1 + 0.08 * drift(n, 45, r)), 0.003, 0.006)


def syllables(r, parts, detune=0.0, stretch=1.0):
    """Several whistles after one another. `parts` lists (gap before, path); louder in the middle of each."""
    out, at = np.zeros(samples(sum(g + p[-1][0] for g, p in parts) * stretch + 0.05)), 0.0
    for gap, path in parts:
        at += gap * stretch
        own = np.exp(r.normal(0, 0.012)) * np.exp(detune)
        path = [(t * stretch, f * own * np.exp(r.normal(0, 0.008))) for t, f in path]
        end = path[-1][0]
        peak = r.uniform(0.35, 0.6) * end
        tone = whistle(r, path, [(0, 0.12), (peak * 0.5, 0.75), (peak, 1), (end * 0.85, 0.6), (end, 0)])
        put(out, tone, at, r.uniform(0.75, 1.0))
        at += end
    return out


# "Cheerily, cheer up, cheerily": short liquid phrases, each different from the last.
ROBIN = [
    [(0, [(0, 2080), (0.05, 2720), (0.11, 2260)]), (0.028, [(0, 2480), (0.06, 3020), (0.12, 2210)]), (0.022, [(0, 1960), (0.08, 2440), (0.15, 2060)])],
    [(0, [(0, 2820), (0.07, 2380), (0.15, 2090)]), (0.040, [(0, 1880), (0.10, 2560), (0.17, 2900)])],
    [(0, [(0, 2300), (0.04, 2040), (0.12, 2710)]), (0.030, [(0, 2960), (0.09, 2480), (0.18, 2230)])],
    [(0, [(0, 2560), (0.03, 3040), (0.06, 2570), (0.09, 3060), (0.14, 2390)]), (0.036, [(0, 2150), (0.07, 2010), (0.14, 1890)])],
    [(0, [(0, 1910), (0.06, 2300), (0.13, 2190)]), (0.024, [(0, 2700), (0.05, 2420), (0.10, 2760)]), (0.026, [(0, 2330), (0.07, 2020), (0.13, 1900)])],
    [(0, [(0, 2240), (0.09, 2850), (0.16, 2510)]), (0.045, [(0, 2110), (0.05, 2470), (0.13, 1990)])],
]


def robin(r, phrases, detune=0.0):
    """A bout of song."""
    out, at, last = np.zeros(samples(phrases * 1.05 + 1)), 0.0, -1
    for _ in range(phrases):
        pick = r.choice([i for i in range(len(ROBIN)) if i != last])
        last = pick
        x = syllables(r, ROBIN[pick], detune, r.uniform(0.94, 1.08))
        put(out, x, at, r.uniform(0.7, 1.0))
        at += len(x) / SR + r.uniform(0.28, 0.55)
    return out[:samples(at)]


def cardinal(r, cheers, birdies):
    """Three or four long falling whistles, then a run of quick double ones."""
    out, at = np.zeros(samples(cheers * 0.6 + birdies * 0.25 + 1)), 0.0
    for _ in range(cheers):
        x = whistle(r, [(0, 4250 * np.exp(r.normal(0, 0.01))), (0.05, 3820), (0.17, 2660), (0.30, 2080), (0.37, 1930)],
                    [(0, 0.1), (0.05, 0.5), (0.18, 1), (0.31, 0.8), (0.37, 0)], (1, 0.07, 0.015))
        put(out, x, at, 0.9)
        at += 0.53 * np.exp(r.normal(0, 0.03))
    for i in range(birdies):
        x = whistle(r, [(0, 2150), (0.045, 3250), (0.085, 2720), (0.13, 1990)], [(0, 0.1), (0.04, 1), (0.09, 0.8), (0.13, 0)], (1, 0.06, 0.01))
        put(out, x, at, 0.85 - 0.03 * i)
        at += 0.196 * np.exp(r.normal(0, 0.02))
    return out[:samples(at + 0.1)]


def dove(r):
    """The mourning dove, half asleep: a rising sob and three level coos, on the B and D of the music."""
    shapes = [(0.0, [(0, 466), (0.14, 480), (0.30, 548), (0.46, 590), (0.62, 512), (0.80, 482)],
               [(0, 0), (0.09, 0.45), (0.22, 0.34), (0.42, 1), (0.60, 0.7), (0.80, 0)])]
    at = 1.08
    for i in range(3):
        shapes.append((at, [(0, 474), (0.12, 496), (0.42, 492), (0.60, 468)], [(0, 0), (0.12, 0.85), (0.34, 0.9), (0.52, 0.45), (0.60, 0)]))
        at += 0.87 + 0.05 * i
    own = np.exp(r.normal(0, 0.006))
    out = np.zeros(samples(at + 0.4))
    for start, path, loud in shapes:
        x = whistle(r, [(t, f * own) for t, f in path], loud, (1, 0.035, 0.01, 0.004), 0.0022)
        hush = passband(r.standard_normal(len(x)), 380, 1100) * line(loud, len(x)) * 0.03       # a little breath in it
        put(out, x + hush, start + r.normal(0, 0.015))
    return out


def chickadee(r, detune=0.0):
    """'Fee-bee': two plain whistles a whole tone apart, B and A."""
    own = np.exp(detune + r.normal(0, 0.003))
    fee = whistle(r, [(0, 4040 * own), (0.05, 3985 * own), (0.36, 3935 * own)], [(0, 0), (0.05, 0.9), (0.28, 1), (0.36, 0)], (1, 0.012), 0.0012)
    bee = whistle(r, [(0, 3500 * own), (0.20, 3525 * own), (0.42, 3490 * own)],
                  [(0, 0), (0.05, 0.95), (0.185, 0.9), (0.215, 0.30), (0.25, 0.9), (0.36, 0.8), (0.42, 0)], (1, 0.012), 0.0012)
    out = np.zeros(samples(1.0))
    put(out, fee, 0.0, 0.9)
    put(out, bee, 0.45)
    return out


def sparrow(r):
    """A single chirp of a house sparrow under the eaves."""
    top, own = r.uniform(4300, 5300), r.uniform(0.9, 1.15)
    path = [(0, top * 0.62), (0.018 * own, top), (0.052 * own, top * 0.86), (0.105 * own, top * 0.60)]
    return whistle(r, path, [(0, 0.2), (0.02 * own, 1), (0.06 * own, 0.7), (0.105 * own, 0)], (1, 0.30, 0.11, 0.04), 0.012,
                   r.uniform(0.15, 0.5), r.uniform(90, 150))


def swallow(r):
    """Barn swallows talking on the wing: a quick run of squeaks that ends in a small dry rattle."""
    out, at = np.zeros(samples(3.0)), 0.0
    for _ in range(r.integers(9, 15)):
        a, b, long = r.uniform(3200, 5200), r.uniform(2700, 5900), r.uniform(0.035, 0.075)
        x = whistle(r, [(0, a), (long * 0.5, (a + b) / 2 * r.uniform(0.9, 1.2)), (long, b)], [(0, 0.3), (long * 0.4, 1), (long, 0)],
                    (1, 0.18, 0.05), 0.010)
        put(out, x, at, r.uniform(0.35, 1.0))
        at += long + r.uniform(0.02, 0.07)
    at += 0.05
    for i in range(13):
        x = whistle(r, [(0, 4300 - 70 * i), (0.012, 3300 - 60 * i)], [(0, 1), (0.012, 0.3)], (1, 0.4, 0.2), 0.02)
        put(out, x, at, 0.55 * np.sin(np.pi * (i + 1) / 14))
        at += 0.030 + 0.0008 * i
    return out[:samples(at + 0.05)]


# ------------------------------------------------------------------------------------------------------------- horses

def ground_step(r, weight=1.0, dull=0.0, grit=1.0):
    """A shod hoof put down at a walk on packed dirt: heel, then toe, then the grit under it.

    `dull` from 0 to 1 is how much straw lies in between.
    """
    x = np.zeros(samples(0.42))
    low = r.uniform(0.92, 1.08)
    knock = db(-14 * dull)
    for at, level in ((0.002, 0.72), (0.002 + r.uniform(0.016, 0.026), 1.0)):
        put(x, unit(strike(np.array([74, 109, 158, 236]) * low, [0.11, 0.095, 0.07, 0.05], [0.8, 1, 0.7, 0.4], 0.25, 0.0060 + 0.006 * dull)),
            at, level)
        # The hollow of the hoof itself: the "clop", mostly swallowed by the ground.
        put(x, unit(strike(np.array([415, 690, 1080, 1620]) * low * r.uniform(0.97, 1.03), [0.034, 0.026, 0.018, 0.012],
                           [1, 0.75, 0.4, 0.2], 0.1, 0.0014)), at, 0.55 * level * knock)
        n = samples(0.12)
        put(x, unit(noise(n, r, [(150, -4), (500, 0), (1500, -7), (4000, -20), (9000, -38)]) * swell(n, 0.002, 0.075)), at,
            0.30 * level * (1 - 0.5 * dull))
    n = samples(0.28)
    dust = crackle(n, line([(0, 5200), (0.03, 3000), (0.09, 700), (0.17, 260), (0.28, 0)], n), r,
                   [(980, 0.0040, 1.0), (1700, 0.0030, 0.8), (2900, 0.0021, 0.5), (4300, 0.0015, 0.22)], 0.6)
    put(x, unit(dust), 0.010, 0.15 * grit * (1 - dull))
    return x * weight


def rustle(r, seconds, strength=1.0):
    """Straw pushed aside: hundreds of stalks bending and a few that break."""
    n = samples(seconds)
    u = np.linspace(0, 1, n)
    push = np.sin(np.pi * u ** r.uniform(0.6, 1.1)) ** 1.5 * np.clip(0.65 + 0.35 * drift(n, 9, r), 0.05, None)
    x = unit(crackle(n, 2600 * push, r, [(1250, 0.0034, 0.7), (2100, 0.0028, 1.0), (3300, 0.0020, 0.8), (4900, 0.0014, 0.35)], 0.75) * push)
    x += 0.30 * unit(noise(n, r, [(300, -20), (1500, -3), (3000, 0), (6000, -10), (11000, -28)]) * push)
    return x * strength


@sound("snort", trim=-1, variants=3)
def snort(r, i):
    """A horse blowing softly through its nose. The breath is steady; the nostrils flutter in it, fast and then slower."""
    length, fast, slow, soft = ((0.92, 29, 15, 0.9), (0.68, 25, 17, 0.75), (1.18, 32, 12, 1.0))[i]
    n = samples(length + 0.12)
    t = clock(n)
    push = line([(0, 0), (0.030, 0.85), (0.10, 1.0), (length * 0.45, 0.72), (length * 0.8, 0.34), (length, 0.10), (length + 0.12, 0)], n)
    rate = fast * (slow / fast) ** np.clip(t / length, 0, 1) * np.clip(1 + 0.13 * drift(n, 16, r), 0.6, 1.5)
    phase = np.cumsum(rate) / SR
    own = phase % 1.0
    # A nostril is pushed open quickly and falls shut again: more so as the breath gets weaker.
    flap = 0.16 + 0.84 * np.minimum(own / 0.22, 1) * np.exp(-np.maximum(own - 0.22, 0) * 3.0)
    flap = np.convolve(flap, np.hanning(samples(0.011)) / np.hanning(samples(0.011)).sum(), "same")
    strong = line([(0, 0.05), (0.08, 0.20), (0.24, 0.72), (length, 0.88)], n)
    size = np.interp(phase, np.arange(200), np.exp(r.normal(0, 0.30, 200)))
    gate = (1 - strong) + strong * flap * size
    air = noise(n, r, [(70, -30), (200, -9), (420, 0), (900, -2), (1700, -6), (3200, -15), (6000, -29), (11000, -48)])
    # A horse's nose is a tube of about half a metre: its resonances lie some 330 Hz apart and move as it opens.
    tube = lambda t, hz: sum(bump(hz, f, 0.16, 8 / (1 + 0.35 * j)) for j, f in enumerate((345, 690, 1040, 1390, 1750, 2120, 2500)))
    air = moving(air, lambda t, hz: tube(t, hz) + 7 * (np.interp(t, clock(n), flap * strong) - 0.5) * np.clip(np.log2(hz / 600), 0, 2.5), 512)
    x = air * push * gate
    beats = np.zeros(n)
    starts = np.flatnonzero(np.diff(np.floor(phase)) > 0)
    for s in starts:
        puff = strike([88 * r.uniform(0.9, 1.1), 146, 231], [0.045, 0.035, 0.024], [1, 0.8, 0.4], 0.06, 0.006)
        put(beats, puff, s / SR, push[s] * strong[s] * np.exp(r.normal(0, 0.25)))
    x = unit(x) * 0.95 + unit(beats) * 0.42 * soft
    return x


@sound("munch", loop=True, trim=-2)
def munch(r):
    """Hay, eaten slowly: a mouthful that starts crisp and turns to pulp, twice round."""
    chews, seconds = 10, 9.2
    x = np.zeros(samples(seconds))
    beat = seconds / chews
    for i in range(chews):
        fresh = 1 - (i % 5) / 5                                 # every fifth chew takes a new wisp
        at = i * beat + r.normal(0, 0.022) + 0.05
        long = r.uniform(0.36, 0.44)
        n = samples(long)
        u = np.linspace(0, 1, n)
        grind = np.sin(np.pi * u ** 0.62) ** 1.3 * np.clip(0.75 + 0.3 * drift(n, 14, r), 0.1, None)
        crisp = crackle(n, (900 + 2600 * fresh) * grind, r, [(620, 0.0060, 0.9), (1050, 0.0046, 1.0), (1750, 0.0032, 0.8 * fresh + 0.15),
                                                            (2700, 0.0022, 0.5 * fresh + 0.05)], 0.95)
        mash = noise(n, r, [(150, -12), (420, 0), (900, -3), (1800, -13), (4000, -32)])
        put(x, unit(crisp * (0.3 + grind)), at, (0.26 + 0.52 * fresh) * r.uniform(0.75, 1.15), loop=True)
        put(x, unit(mash * grind), at, 0.32 * r.uniform(0.8, 1.2), loop=True)
        m = samples(0.34)                                       # the jaw swinging back, softly
        back = np.sin(np.pi * np.linspace(0, 1, m)) ** 1.5
        put(x, unit(crackle(m, 500 * back, r, [(700, 0.005, 1.0), (1300, 0.004, 0.6)]) * back), at + long * 0.92, 0.09, loop=True)
        put(x, unit(noise(m, r, [(250, -14), (700, 0), (1600, -8), (4000, -26)]) * back), at + long * 0.88, 0.045, loop=True)
        put(x, unit(strike([118, 176, 262], [0.08, 0.06, 0.045], [1, 0.7, 0.4], 0.16, 0.012)), at + long * 0.30, 0.30, loop=True)
        if r.random() < 0.6:                                    # the tongue, between two chews
            put(x, unit(strike([720 * r.uniform(0.9, 1.1), 1230, 1900], [0.018, 0.013, 0.009], [1, 0.6, 0.3], 0.05, 0.0018)),
                at + long + r.uniform(0.06, 0.14), 0.10, loop=True)
    breath = noise(len(x), r, [(200, -16), (500, 0), (1100, -4), (2600, -16), (6000, -36)])
    x += 0.010 * breath * (1 + 0.6 * np.sin(2 * np.pi * 3 * np.arange(len(x)) / len(x)))
    # Heard through the cheek.
    return eq(x, [(60, -8), (150, 0), (900, 1), (1800, -2), (3500, -11), (8000, -30)], loop=True)


@sound("hoof_step", trim=0, variants=3)
def hoof_step(r, i):
    return ground_step(r, grit=(1.0, 1.4, 0.7)[i])


# --------------------------------------------------------------------------------------------------- the barn at dawn

def bucket(r, strength=1.0):
    """A zinc pail set down: the rim, the side walls, then the handle falling against it."""
    x = np.zeros(samples(1.5))
    walls = np.array([265, 418, 655, 910, 1290, 1720, 2380, 3150])
    ring = np.array([0.34, 0.40, 0.34, 0.27, 0.20, 0.15, 0.10, 0.07])
    level = [0.8, 1.0, 0.9, 0.6, 0.5, 0.35, 0.2, 0.12]
    for at, hit, damp in ((0.0, 1.0, 0.55), (0.085, 0.42, 0.7), (0.140, 0.18, 0.8)):
        put(x, unit(strike(walls * r.uniform(0.995, 1.005), ring * damp, level, 0.7, 0.0011)), at, hit * 0.8)
        put(x, unit(strike([92, 143, 221], [0.08, 0.07, 0.05], [1, 0.8, 0.5], 0.2, 0.006)), at, hit * 0.7)
    for at, hit in ((0.330, 0.50), (0.418, 0.26), (0.472, 0.13), (0.505, 0.07)):      # the wire handle
        put(x, unit(strike([1140, 1890, 2750, 3900], [0.16, 0.11, 0.07, 0.04], [0.8, 1, 0.6, 0.25], 0.3, 0.0005)), at, hit * 0.45)
        put(x, unit(strike(walls, ring, level, 0.7, 0.0008)), at, hit * 0.35)
    return x * strength


def around(track, x, at, gain, pan, metres, air, wetness):
    """Puts a sound out in the yard: the air dulls it and the trees and the barn answer."""
    x = distance(x, metres)
    put(track, x, at, gain, pan, loop=True)
    put(air, x, at, gain * wetness, pan * 0.6, loop=True)


@sound("barn", group="ambience", loop=True, quality=6)
def barn(r):
    n = samples(LENGTH)
    near, air, chorus = np.zeros((n, 2)), np.zeros((n, 2)), np.zeros((n, 2))

    # The dawn chorus beyond the paddocks: too many and too far to tell apart.
    for _ in range(84):
        kind = r.random()
        x = (robin(r, 2, r.normal(0, 0.10)) if kind < 0.5 else chickadee(r, r.normal(0, 0.05)) if kind < 0.58 else
             np.concatenate([np.pad(sparrow(r), (0, samples(r.uniform(0.1, 0.3)))) for _ in range(3)]) if kind < 0.85 else cardinal(r, 2, 3))
        put(chorus, distance(x, r.uniform(120, 260)), r.uniform(0, LENGTH), 0.055 * np.exp(r.normal(0, 0.6)), r.uniform(-0.9, 0.9), loop=True)

    # The singers one can point at.
    for at, phrases in ((0.9, 7), (12.6, 6), (26.2, 8), (41.8, 6)):
        around(near, robin(r, phrases), at + r.normal(0, 0.2), 0.42, 0.48, 28, air, 0.20)
    for at, phrases in ((7.4, 5), (19.8, 6), (35.0, 6), (48.6, 4)):
        around(near, robin(r, phrases, -0.045), at + r.normal(0, 0.2), 0.15, -0.42, 70, air, 0.22)
    for at, cheers, birdies in ((10.2, 3, 6), (24.6, 4, 0), (38.3, 3, 7)):
        around(near, cardinal(r, cheers, birdies), at, 0.15, -0.12, 85, air, 0.24)
    for at in (3.6, 20.9, 37.0):
        around(near, dove(r), at + r.normal(0, 0.3), 0.30, -0.62, 40, air, 0.40)
    for at, own in ((9.3, 0), (17.5, 0), (18.9, -0.055), (32.4, 0), (47.6, 0), (49.1, -0.055)):
        around(near, chickadee(r, own), at, 0.16, 0.72 if own == 0 else 0.2, 45, air, 0.24)
    for start, end in ((4.6, 11.0), (22.4, 28.0), (39.6, 45.5)):         # a sparrow or two on the gutter
        at = start
        while at < end:
            around(near, sparrow(r), at, 0.13 * r.uniform(0.5, 1.0), -0.80 + 0.12 * (r.random() < 0.4), 9, air, 0.12)
            at += r.uniform(0.28, 1.05)
    for at, way in ((15.3, 1), (30.8, -1), (46.0, 1)):                   # swallows come in under the roof and go out again
        x = swallow(r)
        t = np.linspace(-1, 1, len(x))
        close = np.exp(-(t * 1.3) ** 2)
        angle = (np.clip(way * t * 0.8, -1, 1) + 1) * np.pi / 4
        both = np.stack([x * close * np.cos(angle), x * close * np.sin(angle)], axis=1)
        put(near, both, at, 0.14, loop=True)
        put(air, both, at, 0.04, loop=True)

    # Wind in the trees across the yard, and a little of it round the corner of the barn.
    gust = np.exp(0.42 * drift(n, 0.16, r, loop=True) + 0.12 * drift(n, 0.8, r, loop=True))
    leaves, eaves = np.zeros((n, 2)), np.zeros((n, 2))
    shared = noise(n, r, [(300, -26), (900, -9), (2200, 0), (4200, -3), (8000, -15), (14000, -32)])
    for side in (0, 1):
        own = noise(n, r, [(300, -26), (900, -9), (2200, 0), (4200, -3), (8000, -15), (14000, -32)])
        leaves[:, side] = (0.6 * own + 0.4 * shared) * gust ** 1.9 * (1 + 0.16 * drift(n, 5, r, loop=True))
        eaves[:, side] = noise(n, r, [(35, -16), (85, 0), (210, -4), (480, -15), (1200, -32), (4000, -58)]) * gust ** 1.3

    # The stalls: weight shifted from foot to foot in straw, and now and then a pail.
    inside = np.zeros((n, 2))
    for at, pan, feet in ((6.7, -0.35, 3), (14.4, 0.42, 2), (23.6, -0.10, 4), (33.9, 0.55, 2), (44.0, -0.45, 3)):
        when = at
        for _ in range(feet):
            put(inside, ground_step(r, 1, 0.85, 0), when, 0.30 * r.uniform(0.6, 1.0), pan, loop=True)
            put(inside, rustle(r, r.uniform(0.35, 0.75)), when - 0.10, 0.085 * r.uniform(0.6, 1.1), pan + r.uniform(-0.1, 0.1), loop=True)
            when += r.uniform(0.42, 0.95)
    for at, pan, long in ((2.2, 0.35, 0.9), (29.6, -0.40, 1.2), (51.0, 0.15, 0.8)):
        put(inside, rustle(r, long), at, 0.055, pan, loop=True)
    put(inside, bucket(r), 16.6, 0.16, 0.30, loop=True)
    put(inside, bucket(r)[samples(0.32):], 40.9, 0.11, -0.52, loop=True)

    trees = space(r, [(200, 0.6), (1500, 0.85), (4000, 0.7), (9000, 0.35)], 1.1, 0.030, [(200, -10), (900, 0), (4000, -1), (9000, -12)], 0.06)
    stalls = space(r, [(150, 0.40), (1000, 0.34), (5000, 0.18)], 0.5, 0.006, [(100, -8), (400, 0), (2500, -4), (8000, -20)], 0.006)
    out = near + convolve(air, trees, loop=True) + convolve(chorus, trees, loop=True) * 0.50 + chorus * 0.45
    out += 0.0065 * leaves + 0.017 * eaves + inside + convolve(inside, stalls, loop=True) * 0.45
    return passband(out, 32, None, 2, loop=True)
