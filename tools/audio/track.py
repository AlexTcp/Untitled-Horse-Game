"""The racetrack: the crowd, the bugle, the gate, the camera at the wire, and rain.

The call to the post is "First Call", the old army call that every racetrack plays before a race (traditional, public domain).
"""
import numpy as np

import voices
from instruments import CORNET, Note, midi, wind
from kit import (SR, clock, convolve, crackle, distance, drift, eq, fade, line, match, noise, passband, put, samples, sound, space, strike,
                 swell, unit)

LENGTH = 52.0


# Long-term balance of many people talking (after the international speech spectrum of Byrne and others, 1994), dulled a little
# at the top by the open air between, and of a stand cheering. Third-octave levels in dB.
TALKING = [(80, -24), (125, -8), (200, -2), (400, 0), (500, 0), (800, -5), (1000, -8), (1600, -11), (2500, -16), (4000, -20), (6300, -26),
           (10000, -36), (16000, -52)]
CHEERING = [(80, -34), (160, -22), (250, -13), (400, -5), (630, -1), (1000, 0), (1600, -1), (2500, -4), (4000, -11), (6300, -19), (10000, -30),
            (16000, -46)]


def open_air(r, seconds=1.6, channels=2):
    """The infield: nothing close by, trees and a grandstand far off that give back very little."""
    return space(r, [(200, 0.9), (1000, 1.25), (3000, 0.9), (8000, 0.35)], seconds, 0.050,
                 [(120, -12), (500, 0), (1500, -2), (4000, -10), (9000, -26)], 0.10, channels)


# -------------------------------------------------------------------------------------------------------- race day

def gull(r, calls):
    """A gull far over the infield: one long cry and a string of short ones, each tipping up and falling away."""
    out, at = np.zeros(samples(calls * 0.55 + 1.2)), 0.0
    own = np.exp(r.normal(0, 0.05))
    for i in range(calls):
        long = 0.62 if i == 0 else r.uniform(0.27, 0.36)
        top = (1060 if i == 0 else 1190 - 28 * i) * own
        n = samples(long)
        t = clock(n)
        f = np.interp(t, [0, long * 0.16, long * 0.45, long], [top * 0.66, top, top * 0.94, top * 0.68]) * (1 + 0.006 * drift(n, 50, r))
        turn = 2 * np.pi * np.cumsum(f) / SR
        # A hard, nasal voice: the second and third harmonics are stronger than the pitch itself.
        x = sum(a * np.sin(k * turn + r.uniform(0, 6)) for k, a in ((1, 0.55), (2, 1.0), (3, 0.62), (4, 0.30), (5, 0.16), (6, 0.08)))
        x *= 1 + 0.18 * drift(n, 80, r)
        put(out, fade(x * line([(0, 0), (long * 0.12, 0.8), (long * 0.4, 1), (long * 0.8, 0.5), (long, 0)], n), 0.01, 0.03), at,
            1.0 if i < 4 else 1 - 0.1 * (i - 3))
        at += long + (0.20 if i == 0 else r.uniform(0.07, 0.12))
    return out[:samples(at + 0.1)]


def halyard(r, strength):
    """The rope of the flag knocking on its hollow pole."""
    ring = np.array([0.55, 0.48, 0.42, 0.30, 0.20, 0.12, 0.07])
    return strike(np.array([396, 742, 1185, 1730, 2460, 3390, 4480]) * r.uniform(0.997, 1.003), ring,
                  np.array([0.35, 0.55, 1.0, 0.8, 0.5, 0.26, 0.12]) * np.exp(r.normal(0, 0.25, 7)), 0.8, 0.0009) * strength


def laugh(r):
    """Somebody heard a good one."""
    man = r.random() < 0.5
    base, size = (r.uniform(150, 200), 1.02) if man else (r.uniform(270, 350), 1.17)
    count, rate = int(r.integers(4, 8)), r.uniform(4.6, 5.6)
    n = int((count / rate + 0.2) * voices.VSR)
    t = np.arange(n) / voices.VSR
    f = base * np.interp(t, [0, 0.12, count / rate], [1.05, 1.25, 0.80]) * (1 + 0.012 * drift(n, 40, r))
    x = voices.throat(np.cumsum(f) / voices.VSR, 0.62)
    x = x / np.sqrt(np.mean(x ** 2))
    beat = (t * rate) % 1
    open_ = np.where(t * rate < count, np.sin(np.pi * np.clip(beat / 0.55, 0, 1)) ** 0.8, 0)
    x = x * open_ + 0.35 * r.standard_normal(n) * np.where(t * rate < count, np.exp(-((beat - 0.92) / 0.10) ** 2), 0)
    path = voices.shape_mouth(["uh", "a", "uh"], [0, count / rate / 2, count / rate], n, size)
    x = voices.mouth(x, path, (110, 130, 190, 280, 350), 0.0)
    return voices.fade_v(x / np.abs(x).max() * np.linspace(1, 0.45, n) * 3.2)


@sound("track", group="ambience", loop=True, quality=6)
def track(r):
    n = samples(LENGTH)
    # The enclosure: some forty people talking at any moment, most of them a good way off.
    clips = [voices.talk(r) for _ in range(170)]
    far = voices.scatter(clips, LENGTH, 1250, r, 0.45)
    some = voices.scatter(clips, LENGTH, 95, r, 0.35, stereo=1.3)
    fun = voices.scatter([laugh(r) for _ in range(6)], LENGTH, 7, r, 0.3)
    people = voices.full_rate(far)
    closer = voices.full_rate(some * 0.9 + fun * 0.5)
    swells = 1 + 0.16 * drift(n, 0.25, r, loop=True)[:, None]
    people = match((people + 0.55 * closer) * swells, TALKING, loop=True)
    people /= np.sqrt(np.mean(people ** 2))
    out = people * 0.10

    air = np.zeros((n, 2))
    for at, calls, pan, metres, level in ((5.2, 6, -0.6, 170, 0.040), (21.8, 5, 0.65, 230, 0.026), (24.4, 4, 0.25, 260, 0.018),
                                          (39.5, 7, 0.4, 190, 0.034)):
        x = distance(unit(gull(r, calls)), metres)
        put(out, x, at, level, pan, loop=True)
        put(air, x, at, level * 1.3, pan * 0.5, loop=True)

    gust = np.exp(0.45 * drift(n, 0.2, r, loop=True) + 0.15 * drift(n, 1.1, r, loop=True))
    wind_ = np.stack([noise(n, r, [(35, -14), (80, 0), (200, -5), (500, -17), (1500, -33), (5000, -52)]) for _ in range(2)], axis=1)
    out += wind_ * 0.016 * gust[:, None] ** 1.2

    # The flag over the winner's circle: cloth when a gust fills it, and the line tapping the pole all the while.
    flutter = np.clip(np.sin(2 * np.pi * np.cumsum(4.6 * gust ** 0.6 * (1 + 0.2 * drift(n, 1.5, r, loop=True))) / SR), 0, 1) ** 2.5
    cloth = noise(n, r, [(60, -12), (180, 0), (520, -3), (1400, -12), (4000, -26), (9000, -44)]) * flutter * np.clip(gust - 0.85, 0, 1.6)
    put(out, cloth, 0, 0.030, 0.45, loop=True)
    at = 0.3
    while at < LENGTH - 0.4:
        blow = np.interp(at, np.arange(0, LENGTH, 0.25), gust[::samples(0.25)][:int(LENGTH * 4)])
        for later, level in ((0, 1.0), (r.uniform(0.11, 0.19), 0.45), (r.uniform(0.27, 0.36), 0.2))[:r.integers(1, 4)]:
            tap = distance(halyard(r, level), 60)
            put(out, tap, at + later, 0.014 * min(1.5, blow), 0.45, loop=True)
            put(air, tap, at + later, 0.006 * min(1.5, blow), 0.3, loop=True)
        at += r.uniform(0.75, 2.6) / np.clip(blow, 0.6, 1.8)
    out += convolve(air, open_air(r), loop=True) + 0.22 * convolve(people * 0.10, open_air(r), loop=True)
    return passband(out, 32, None, 2, loop=True)


# ----------------------------------------------------------------------------------------------------------- the call

# "First Call" as written for bugle: (pitch, length in eighth notes, tongued fast). Three to an eighth where it is 1/3.
FIRST_CALL = [
    ("G4", 1 / 3), ("C5", 1 / 3), ("E5", 1 / 3),
    ("G5", 1), ("G5", 1 / 3), ("G5", 1 / 3), ("G5", 1 / 3), ("G5", 1),
    ("E5", 1), ("E5", 1 / 3), ("E5", 1 / 3), ("E5", 1 / 3), ("E5", 1),
    ("C5", 1), ("E5", 1), ("C5", 1),
    ("G4", 1), (None, 1), ("G4", 1 / 3), ("C5", 1 / 3), ("E5", 1 / 3),
    ("G5", 1), ("G5", 1 / 3), ("G5", 1 / 3), ("G5", 1 / 3), ("G5", 1),
    ("G5", 1), ("E5", 1), ("C5", 1),
    ("G4", 1), ("G4", 1 / 3), ("G4", 1 / 3), ("G4", 1 / 3), ("G4", 1),
    ("C5", 5.6),
]
# A bugle has no valves: it plays the natural harmonics of its tube, so its third is a little low and its fifth a hair high.
NATURAL = {"G4": 0.02, "C5": 0.0, "E5": -0.12, "G5": 0.03}


def first_call(r, eighth, start=0.014):
    """The call as notes for a field trumpet in G, with the small unevenness of a man who has played it ten thousand times.

    In that key, the old one for such horns, it opens on the very notes of the game's own tune (tune.py) and never jars with it.
    """
    notes, at, bar_beat = [], start, 2.0
    for i, (name, long) in enumerate(FIRST_CALL):
        if name is None:
            at, bar_beat = at + eighth, bar_beat + 1
            continue
        fast = long < 0.5
        on_beat = abs(bar_beat % 3) < 0.01
        strength = 0.70 + (0.12 if on_beat else 0) - (0.06 if fast else 0) + (0.05 if name == "G5" else 0) + r.normal(0, 0.015)
        held = eighth * long * (0.80 if fast else 0.78 if long == 1 else 1)
        notes.append(Note(at + r.normal(0, 0.005), midi(name) - 5 + NATURAL[name] + r.normal(0, 0.02), held, strength))
        at, bar_beat = at + eighth * long, bar_beat + long
    return notes


@sound("call_to_post", trim=0, quality=6)
def call_to_post(r):
    """Over the empty track, from in front of the stand, with the stand giving a little of it back."""
    notes = first_call(r, 60 / 74 / 3)
    total = notes[-1].start + notes[-1].seconds + 0.5
    dry = wind(notes, CORNET, total, r, loop=False, tail=0.4)
    dry = eq(dry, [(100, -8), (400, 0), (1200, 1), (2500, 0), (6000, -4), (12000, -12)])
    out = np.zeros(samples(total + 1.9))
    put(out, dry, 0, 1.0)
    for late, level, top in ((0.168, 0.13, 2600), (0.241, 0.075, 2100), (0.377, 0.055, 1700)):
        put(out, passband(dry, 250, top, 1), late, level)
    tail = convolve(dry, open_air(r, 1.7, 1))
    put(out, tail, 0, 0.085)
    air = noise(len(out), r, [(100, -6), (300, 0), (900, -9), (3000, -22), (9000, -44)])
    return fade(out + air * 0.0016, 0.004, 0.6)


# ----------------------------------------------------------------------------------------------------------- the gate

def door(r, weight=1.0):
    """Half a gate door hitting its stop: hollow steel tube, padding, hinges."""
    tube = np.array([148, 236, 372, 545, 810, 1180, 1690, 2420, 3300]) * np.exp(r.normal(0, 0.05, 9))
    ring = np.array([0.16, 0.22, 0.26, 0.30, 0.26, 0.21, 0.15, 0.10, 0.06]) * r.uniform(0.7, 1.2)
    x = unit(strike(tube, ring, np.array([0.9, 1.0, 0.95, 0.8, 0.7, 0.5, 0.36, 0.22, 0.12]) * np.exp(r.normal(0, 0.3, 9)), 0.5, 0.0009))
    put(x, unit(strike([66, 101, 157], [0.12, 0.10, 0.07], [1, 0.9, 0.5], 0.3, 0.006)), 0.0, 0.8)
    n = samples(0.05)
    put(x, unit(noise(n, r, [(300, -8), (1200, 0), (3500, -5), (8000, -20)]) * swell(n, 0.0008, 0.03)), 0.0, 0.35)
    return x * weight


@sound("gate_bell", trim=2.5)
def gate_bell(r):
    """And they're off: the electric bell, and all twelve doors at once."""
    x = np.zeros(samples(1.72))
    gong = np.array([742, 747, 1118, 1986, 1993, 2690, 3530, 3541, 4270, 4810, 5560])
    ring = np.array([1.10, 1.10, 0.80, 0.62, 0.62, 0.40, 0.30, 0.30, 0.20, 0.17, 0.12])
    level = np.array([0.45, 0.35, 0.45, 0.70, 0.50, 0.60, 0.60, 0.45, 0.38, 0.42, 0.25])
    at, bell = 0.004, np.zeros(len(x))
    while at < 1.10:                                    # the little hammer, some twenty times a second
        put(bell, strike(gong, ring, level * np.exp(r.normal(0, 0.16, len(gong))), 1.4, 0.00022), at, r.uniform(0.85, 1.1))
        put(bell, unit(strike([1500, 2900], [0.012, 0.008], [1, 0.6], 0.03, 0.0005)), at, 0.5)
        at += 0.0505 * np.exp(r.normal(0, 0.035))
    x += 0.46 * unit(bell)
    doors = np.zeros(len(x))
    for i in range(24):
        near = np.exp(-abs(r.normal(0, 0.5)))
        put(doors, unit(strike([940, 1850, 3100], [0.02, 0.014, 0.008], [1, 0.7, 0.4], 0.05, 0.0005)), 0.002 + r.uniform(0, 0.012), 0.10 * near)
        hit = 0.062 + abs(r.normal(0, 0.022)) + 0.004 * r.random()
        put(doors, door(r), hit, 0.42 * near)
        put(doors, door(r), hit + r.uniform(0.07, 0.15), 0.13 * near)          # and the bounce
        put(doors, door(r), hit + r.uniform(0.19, 0.32), 0.05 * near)
    x += 0.95 * unit(doors)
    n = samples(0.6)
    put(x, unit(crackle(n, line([(0, 0), (0.08, 260), (0.3, 120), (0.6, 0)], n), r, [(1300, 0.03, 1.0), (2150, 0.022, 0.8), (3300, 0.014, 0.4)])),
        0.06, 0.09)                                     # chains and latches still shaking
    tail = convolve(x, open_air(r, 0.9, 1))[:len(x)]
    return fade(x + 0.10 * tail, 0.0005, 0.35)


# ---------------------------------------------------------------------------------------------------------- the crowd

def cheering(r, seconds, voices_a_second, clips, loop=True, when=None, claps=0, clap_when=None):
    """A stand full of people on their feet. Gives stereo at full rate."""
    n = samples(seconds)
    x = voices.full_rate(voices.scatter(clips, seconds, int(voices_a_second * seconds), r, 0.5, loop, when), loop)
    x = x[:n] if len(x) >= n else np.pad(x, ((0, n - len(x)), (0, 0)))
    x = match(x, CHEERING, loop)
    x /= np.sqrt(np.mean(x ** 2))
    for _ in range(claps):
        at = r.uniform(0, seconds) if clap_when is None else clap_when(r)
        put(x, voices.clap(r), at, 0.55 * np.exp(r.normal(-0.4, 0.6)), np.clip(r.normal(0, 0.6), -1, 1), loop)
    return x


@sound("crowd_roar", loop=True, quality=5, trim=-1)
def crowd_roar(r):
    """The stretch: everybody shouting for somebody. Steady, so that the race can turn it up and down."""
    seconds = 16.0
    n = samples(seconds)
    clips = [voices.shout(r, 0.65) for _ in range(190)]
    x = cheering(r, seconds, 105, clips, claps=int(seconds * 26))
    for _ in range(7):                                      # a few voices close enough to be somebody
        clip = voices.full_rate(np.stack([clips[r.integers(190)]] * 2, axis=1), False)[:, 0]
        put(x, clip, r.uniform(0, seconds), 0.65, r.uniform(-0.8, 0.8), True)
    for at, pan in ((3.1, -0.5), (9.7, 0.6)):
        put(x, distance(voices.finger_whistle(r), 40), at, 0.40, pan, True)
    # Breath and shuffle and everything too far off to be a voice.
    roar = np.stack([noise(n, r, [(150, -14), (450, -2), (900, 0), (1800, -3), (3500, -10), (7000, -21), (13000, -40)]) for _ in range(2)], axis=1)
    x += 0.34 * roar * (1 + 0.10 * drift(n, 1.2, r, loop=True))[:, None]
    x *= (1 + 0.05 * drift(n, 0.5, r, loop=True))[:, None]
    return x + 0.25 * convolve(x, open_air(r), loop=True)


@sound("crowd_cheer", quality=5, trim=-1)
def crowd_cheer(r):
    """The finish: it goes up all at once, hangs there, and breaks into applause."""
    seconds = 6.6
    n = samples(seconds)
    clips = [voices.shout(r, 0.95) for _ in range(170)]
    shouts = cheering(r, seconds, 95, clips, False, when=lambda r: 0.02 + 5.2 * r.beta(1.15, 2.0), claps=0)
    # Louder than any one voice: the height of the wave is drawn by hand, and the pitch goes with it.
    wave = line([(0, 0.10), (0.25, 0.34), (0.75, 0.85), (1.15, 1.0), (1.9, 0.92), (3.0, 0.55), (4.2, 0.26), (5.4, 0.10), (6.6, 0.0)], n)
    out = shouts / np.sqrt(np.mean(shouts[samples(0.8):samples(2)] ** 2)) * np.clip(wave, 0, 1)[:, None] ** 0.55
    hands = np.zeros((n, 2))
    for _ in range(520):
        put(hands, voices.clap(r), 1.0 + 5.2 * r.beta(1.6, 2.2), np.exp(r.normal(-0.9, 0.6)), np.clip(r.normal(0, 0.6), -1, 1))
    out += 0.42 * hands * line([(0, 0), (1.0, 0.3), (2.4, 1), (4.2, 0.75), (6.0, 0.2), (6.6, 0)], n)[:, None]
    for at, pan, level in ((1.05, 0.6, 0.55), (1.9, -0.7, 0.40), (3.0, 0.1, 0.22)):
        put(out, distance(voices.finger_whistle(r), 40), at, level, pan)
    roar = np.stack([noise(n, r, [(150, -14), (450, -2), (1000, 0), (2000, -3), (3800, -10), (7000, -20), (13000, -38)]) for _ in range(2)], axis=1)
    out += 0.36 * roar * wave[:, None] ** 1.1
    out = out + 0.25 * convolve(out, open_air(r))[:n]
    return fade(out, 0.02, 0.9)


# ------------------------------------------------------------------------------------------------- the camera, the rain

@sound("shutter", trim=-0.5)
def shutter(r):
    """The camera on the finish line, older than most of the jockeys: catch, curtain, stop, and the spring settling."""
    x = np.zeros(samples(0.36))
    put(x, unit(strike([1680, 2740, 4120, 5600], [0.020, 0.016, 0.011, 0.007], [0.8, 1, 0.6, 0.3], 0.06, 0.0004)), 0.001, 0.34)
    put(x, unit(strike([212, 348, 566, 880, 1390], [0.055, 0.048, 0.036, 0.026, 0.018], [0.8, 1, 0.8, 0.5, 0.3], 0.14, 0.0015)), 0.021, 0.85)
    n = samples(0.042)
    put(x, unit(noise(n, r, [(400, -12), (1500, 0), (3600, -3), (8000, -16)]) * line([(0, 0.1), (0.012, 1), (0.036, 0.6), (0.042, 0)], n)), 0.022, 0.30)
    put(x, unit(strike([284, 640, 1210, 2050, 3240, 4700], [0.050, 0.045, 0.036, 0.026, 0.016, 0.010], [0.7, 0.9, 1, 0.7, 0.4, 0.2], 0.14, 0.0006)),
        0.066, 0.95)
    put(x, unit(strike([1040, 1622, 2380], [0.13, 0.10, 0.07], [1, 0.6, 0.35], 0.25, 0.001)), 0.067, 0.10)
    for at, level in ((0.093, 0.20), (0.112, 0.10), (0.127, 0.05)):
        put(x, unit(strike([720, 1450, 2600], [0.016, 0.012, 0.008], [1, 0.8, 0.4], 0.05, 0.0006)), at, level)
    put(x, unit(strike([118, 190, 290], [0.06, 0.05, 0.035], [1, 0.7, 0.4], 0.16, 0.004)), 0.022, 0.40)
    return x


@sound("rain", group="ambience", loop=True, quality=5)
def rain(r):
    """Steady rain on the grass and on the barn roof, with the gutter dripping."""
    seconds = 30.0
    n = samples(seconds)
    colour = [(90, -26), (260, -14), (800, -6), (2200, -1), (4500, -2), (8000, -9), (14000, -24)]
    shared, out = noise(n, r, colour), np.zeros((n, 2))
    heavy = 1 + 0.13 * drift(n, 0.22, r, loop=True)
    for side in (0, 1):
        wash = 0.8 * noise(n, r, colour) + 0.35 * shared
        ticks = crackle(n, 900 * heavy, r, [(1500, 0.0040, 0.9), (2500, 0.0030, 1.0), (3900, 0.0022, 0.8), (5600, 0.0015, 0.4)], 0.8, loop=True)
        roof = crackle(n, 210 * heavy, r, [(310, 0.020, 1.0), (520, 0.015, 0.9), (870, 0.010, 0.7), (1350, 0.007, 0.5)], 0.7, loop=True)
        out[:, side] = 0.36 * wash * heavy + 0.52 * ticks / np.std(ticks) + 0.40 * roof / np.std(roof)
    at = 0.0
    while at < seconds:                                     # the drips: a drop shuts a bubble under it, and the bubble sings
        f = r.uniform(620, 1250)
        m = samples(0.07)
        t = clock(m)
        drop = np.sin(2 * np.pi * np.cumsum(f * (1 + 5.0 * t)) / SR) * np.exp(-t / 0.013) * np.minimum(t / 0.0015, 1)
        put(out, drop, at, 1.5 * np.exp(r.normal(-0.3, 0.45)), -0.55 + 0.25 * (r.random() < 0.3), loop=True)
        at += r.exponential(0.42) + 0.10
    return out
