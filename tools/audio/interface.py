"""The sounds of the desk and the program: paper, wood, brass, leather and coins. Short, soft, and never a beep.

The three musical ones (`gold`, `good`, `bad`) are played on the same guitar and cornet as the music, in its key, and
quote the rising call that opens the theme.
"""
from dataclasses import replace

import numpy as np

from instruments import CORNET, Note, celesta, guitar, midi, room, wind
from kit import (body, bump, clock, crackle, drift, fade, line, moving, noise, passband, put, samples, sound, strike, swell,
                 unit, wet)


def desk(r, seconds=0.3, contact=0.003, low=95):
    """The oak desk everything lies on, answering a blow."""
    return unit(strike(*body(r, low, 1300, 22, 11, slope=-5.0), seconds, contact))


def burst(r, seconds, points, fall, rise=0.001):
    """A puff of noise: the crushing part of any soft contact."""
    n = samples(seconds)
    return unit(noise(n, r, points) * swell(n, rise, fall))


def coin(r, hz, ring, seconds=0.45):
    """A coin knocked: a small round plate, whose modes come in pairs because no coin is quite round."""
    at, last, level = [], [], []
    for ratio, a in ((1, 1.0), (1.73, 0.45), (2.33, 0.75), (3.91, 0.35), (4.11, 0.3)):
        for side in (1, 1 + r.uniform(0.002, 0.009)):
            at.append(hz * ratio * side)
            last.append(ring / ratio ** 0.9 * r.uniform(0.8, 1.2))
            level.append(a * r.uniform(0.6, 1.0))
    return unit(strike(at, last, level, seconds, 0.00025))


# ----------------------------------------------------------------------------------------------------- paper and wood

@sound("click", trim=-1.5)
def click(r):
    """A knuckle-light tap on a small wooden box."""
    x = np.zeros(samples(0.14))
    put(x, unit(strike([540, 1030, 1660, 2540, 3650], [0.046, 0.032, 0.022, 0.015, 0.010], [1, 0.62, 0.36, 0.17, 0.07],
                       0.12, 0.0010)), 0.001)
    put(x, desk(r, 0.13, 0.0022, 210), 0.001, 0.30)
    put(x, burst(r, 0.02, [(400, -8), (1500, 0), (3500, -8), (9000, -30)], 0.007), 0.0005, 0.16)
    return x


def paper(n, r, bright):
    """Paper rubbing on paper. `bright` is a curve in dB: how much the top opens up as the sheet moves faster."""
    x = noise(n, r, [(150, -34), (500, -15), (1300, -4), (2600, 0), (4500, -4), (7500, -13), (14000, -30)])
    return moving(x, lambda t, hz: np.interp(t, clock(n), bright) * np.log2(hz / 1800) / 1.5, 512)


CRINKLE = [(820, 0.0052, 0.8), (1350, 0.0040, 1.0), (2100, 0.0031, 0.9), (3100, 0.0023, 0.6), (4400, 0.0016, 0.3)]


@sound("page", trim=-1)
def page(r):
    """A page of the program lifted, swung over and laid flat."""
    n = samples(0.66)
    move = line([(0, 0.05), (0.02, 0.34), (0.07, 0.26), (0.13, 0.52), (0.19, 1), (0.25, 0.70), (0.33, 0.14), (0.355, 0.34), (0.42, 0.08),
                 (0.50, 0.02), (0.66, 0)], n)
    flap = 1 + 0.30 * np.sin(2 * np.pi * np.cumsum(line([(0, 26), (0.2, 58), (0.66, 30)], n)) / 44100)
    x = 0.55 * unit(paper(n, r, 7 * move - 5) * move * flap * (1 + 0.22 * drift(n, 240, r)))
    x += 0.95 * unit(crackle(n, 40 + 1300 * move ** 1.4, r, CRINKLE, 1.05) * (0.25 + move))
    put(x, unit(strike([172, 258, 405, 640], [0.050, 0.042, 0.032, 0.022], [1, 0.8, 0.45, 0.2], 0.2, 0.006)), 0.352, 0.40)
    put(x, burst(r, 0.12, [(250, -4), (900, 0), (2400, -4), (7000, -20)], 0.07, 0.004), 0.350, 0.50)
    return x


@sound("draw", trim=-1)
def draw(r):
    """A card pulled off the top of the deck: the slide speeds up, then the card springs free."""
    n = samples(0.27)
    pull = line([(0, 0), (0.012, 0.30), (0.06, 0.45), (0.125, 1), (0.146, 0.85), (0.156, 0.10), (0.20, 0.03), (0.27, 0)], n)
    rough = 1 + 0.45 * passband(r.standard_normal(n), 90, 420) * 3
    x = 0.8 * unit(paper(n, r, 9 * pull - 6) * pull * rough)
    x += 0.40 * unit(crackle(n, 3000 * pull, r, CRINKLE[1:]) * pull)
    put(x, unit(strike([640, 1240, 2050, 3150], [0.026, 0.018, 0.012, 0.008], [1, 0.85, 0.5, 0.22], 0.1, 0.0007)), 0.149, 0.62)
    put(x, burst(r, 0.05, [(150, 0), (400, -3), (1200, -14), (5000, -40)], 0.045, 0.003), 0.150, 0.30)
    return x


@sound("play")
def play(r):
    """A card laid down on the desk with the flat of the hand."""
    x = np.zeros(samples(0.36))
    n = samples(0.07)
    put(x, unit(noise(n, r, [(300, -16), (1500, 0), (3200, -4), (9000, -28)]) * line([(0, 0), (0.035, 0.6), (0.05, 1), (0.07, 0)], n)),
        0.0, 0.16)
    put(x, unit(strike([84, 132, 196, 300], [0.13, 0.11, 0.085, 0.06], [1, 0.95, 0.6, 0.35], 0.3, 0.007)), 0.050, 1.0)
    put(x, desk(r, 0.28, 0.0035), 0.050, 0.40)
    put(x, burst(r, 0.06, [(300, -6), (900, 0), (2600, -4), (7000, -22)], 0.022), 0.0495, 0.40)
    return x


@sound("cant", trim=-1)
def cant(r):
    """A dull knock on a thick stable door, and its small after-knock: no, not that."""
    x = np.zeros(samples(0.36))
    for at, level, bend in ((0.001, 1.0, 1.0), (0.108, 0.62, 0.94)):
        put(x, unit(strike(np.array([112, 171, 243, 356, 498]) * bend, [0.105, 0.085, 0.062, 0.042, 0.028],
                           [1, 0.85, 0.6, 0.3, 0.12], 0.24, 0.0055)), at, level)
        put(x, burst(r, 0.05, [(120, 0), (450, -4), (1100, -18), (4000, -46)], 0.030, 0.002), at, 0.22 * level)
    return passband(x, None, 1100)


@sound("stamp", trim=1.5)
def stamp(r):
    """The entry clerk's stamp: down with a thud on paper and desk, then the inked rubber coming away."""
    x = np.zeros(samples(0.44))
    put(x, unit(strike([78, 121, 182, 262, 405], [0.12, 0.10, 0.075, 0.055, 0.035], [1, 0.9, 0.7, 0.4, 0.2], 0.3, 0.0045)), 0.002)
    put(x, desk(r, 0.3, 0.0025), 0.002, 0.55)
    put(x, unit(strike([690, 1180, 1890, 2650], [0.034, 0.024, 0.016, 0.011], [1, 0.7, 0.4, 0.2], 0.1, 0.0009)), 0.001, 0.26)
    put(x, burst(r, 0.09, [(200, -5), (700, 0), (2200, -5), (6000, -22)], 0.040), 0.001, 0.42)
    n = samples(0.06)
    peel = crackle(n, line([(0, 1200), (0.03, 5200), (0.045, 800), (0.06, 0)], n), r,
                   [(760, 0.005, 1.0), (1350, 0.004, 0.8), (2200, 0.003, 0.45)])
    put(x, unit(peel), 0.172, 0.17)
    put(x, unit(strike([310, 540, 930], [0.03, 0.022, 0.016], [1, 0.6, 0.3], 0.08, 0.002)), 0.222, 0.14)
    return x


# ----------------------------------------------------------------------------------------------------- brass and coins

@sound("coins")
def coins(r):
    """The purse, paid out: a leather bag set down and a handful of heavy old coins poured into a wooden till."""
    x = np.zeros(samples(1.25))
    put(x, unit(strike([96, 150, 233, 340], [0.10, 0.09, 0.06, 0.04], [1, 0.8, 0.5, 0.25], 0.25, 0.008)), 0.002, 0.42)
    put(x, burst(r, 0.12, [(150, -3), (500, 0), (1800, -9), (6000, -30)], 0.075, 0.004), 0.0, 0.16)
    at, sizes = 0.045, r.uniform(2350, 3300, 6)     # six coins that keep meeting each other
    for i in range(30):
        late = i / 30
        hit = coin(r, sizes[r.integers(6)], r.uniform(0.07, 0.24) * (1 - 0.4 * late))
        put(x, hit, at, (0.46 - 0.22 * late) * min(1.3, np.exp(r.normal(-0.55, 0.5))))
        if r.random() < 0.5:
            put(x, desk(r, 0.2, 0.0012), at, 0.16 * r.uniform(0.4, 1))
        at += r.exponential(0.011) + 0.005 + 0.022 * late ** 1.5
    spin, gap = at + 0.02, 0.052                     # the last one wobbles down on its rim
    while gap > 0.012 and spin < 1.05:
        put(x, coin(r, 2720, 0.055), spin, 0.15 * (gap / 0.052) ** 0.8)
        spin, gap = spin + gap, gap * 0.86
    return x + 0.0


@sound("spend", trim=-1.5)
def spend(r):
    """One coin pushed across the desk and the pen that writes it down."""
    x = np.zeros(samples(0.98))
    for at, level, ring in ((0.002, 0.62, 0.20), (0.071, 0.30, 0.13), (0.118, 0.17, 0.10), (0.150, 0.10, 0.08), (0.173, 0.06, 0.06)):
        put(x, coin(r, 2950, ring), at, level)
        put(x, desk(r, 0.2, 0.0014), at, level * 0.55)
    for start, length, level, low, high in ((0.36, 0.135, 0.8, 1700, 2900), (0.535, 0.10, 0.65, 2700, 1800), (0.665, 0.245, 1.0, 1600, 3100)):
        n = samples(length)
        u = np.linspace(0, 1, n)
        speed = np.sin(np.pi * u ** 0.8) ** 0.7
        nib = noise(n, r, [(300, -22), (900, -12), (2000, -5), (4500, -7), (8000, -16), (14000, -34)])
        nib += 1.1 * unit(moving(noise(n, r), lambda t, hz: bump(hz, low + (high - low) * t / length, 0.55, 40) - 40, 256)) * 2.2
        # The nib catches on the fibres of the paper hundreds of times a second.
        catch = np.clip(0.55 + 0.6 * passband(r.standard_normal(n), 110, 520) * 3.2, 0, None)
        put(x, unit(nib * speed * catch), start, 0.30 * level)
        put(x, unit(strike([240, 390, 620], [0.03, 0.024, 0.015], [1, 0.7, 0.4], 0.08, 0.0018)), start - 0.003, 0.10 * level)
    return x


@sound("nail", trim=1)
def nail(r):
    """A brass nameplate going up on a stall door: three taps of a small hammer, the last one home."""
    x = np.zeros(samples(1.0))
    door = body(r, 105, 1100, 24, 12, slope=-5.0)
    for i, (at, level) in enumerate(((0.002, 0.72), (0.232, 0.84), (0.470, 1.0))):
        home = i == 2
        # The nail sounds higher as less of it stands out, and the plate rings less once it is held.
        plate = np.array([1190, 1745, 2490, 3310, 4420]) * (1 + 0.012 * i)
        put(x, unit(strike(plate, np.array([0.17, 0.14, 0.10, 0.07, 0.045]) * (0.62 if home else 1.0), [1, 0.8, 0.65, 0.4, 0.22],
                           0.4, 0.0004)), at, level * (0.30 if home else 0.38))
        put(x, unit(strike([2050 * (1 + 0.09 * i), 3600 * (1 + 0.09 * i)], [0.030, 0.018], [1, 0.5], 0.1, 0.0004)), at, 0.20 * level)
        put(x, unit(strike(*door, 0.35, 0.0022)), at, level * (0.85 if home else 0.52))
        put(x, burst(r, 0.03, [(500, -4), (1600, 0), (4200, -6), (9000, -26)], 0.010), at, 0.22 * level)
    return wet(x, yard(r), 0.10)


@sound("hook", trim=0, variants=3)
def hook(r, i):
    """A painted name let go on its hook: the ring chinks, the lower edge knocks on the wall, and knocks again until it hangs."""
    x = np.zeros(samples(0.55))
    wood = body(r, 190, 2300, 20, 15, slope=-4.5)
    ring = np.array([2380, 3720, 5650]) * (1 + 0.03 * i)
    put(x, unit(strike(ring, [0.12, 0.08, 0.05], [1, 0.6, 0.35], 0.25, 0.0004)), 0.002, 0.15)
    for at, level, soft in ((0.012, 0.85, 0.0014), (0.150 + 0.010 * i, 0.42, 0.0020), (0.252 + 0.014 * i, 0.19, 0.0028)):
        put(x, unit(strike(*wood, 0.28, soft)), at, level)
        put(x, burst(r, 0.02, [(700, -2), (2000, 0), (5000, -9), (9000, -26)], 0.007), at, 0.14 * level)
    return wet(x, yard(r), 0.08)


def yard(r):
    """The boards of the barn close by: only a hint of a place."""
    from kit import space
    return space(r, [(200, 0.30), (1500, 0.26), (5000, 0.15)], 0.4, 0.009, [(120, -10), (500, 0), (2500, -4), (8000, -20)], 0.008, 1)


def bell(hz, seconds, strength=1.0, clapper=0.0004):
    """A small cast bell. `hz` is the note one hears, its hum an octave below, its bright partials above."""
    parts = ((0.501, 1.00, 0.28), (1.0, 0.80, 0.75), (1.193, 0.62, 0.55), (1.506, 0.45, 0.28), (2.0, 0.50, 1.00), (2.51, 0.30, 0.32),
             (2.67, 0.27, 0.28), (3.01, 0.25, 0.52), (4.17, 0.17, 0.42), (5.44, 0.11, 0.28), (6.80, 0.07, 0.18), (8.21, 0.05, 0.10))
    at, ring, level = [], [], []
    for i, (ratio, long, a) in enumerate(parts):
        bright = strength ** (0.5 * np.log2(max(1, ratio)))
        for turn, share in ((1.0, 1.0), (1 + 0.0009 + 0.0004 * (i % 3), 0.55)):     # the slow beating of a bell cast by hand
            at.append(hz * ratio * turn)
            ring.append(seconds * long)
            level.append(a * share * bright * (-1) ** i)
    return strike(at, ring, level, seconds * 0.95, clapper) * strength


@sound("bell_small", trim=0, quality=6)
def bell_small(r):
    """The bell by the barn door: a new week. Two easy pulls on the rope, on the fifth of the music's key."""
    x = np.zeros(samples(3.1))
    note = 2 ** ((midi("D5") - 69) / 12) * 440
    for at, level in ((0.012, 1.0), (0.640, 0.62)):
        put(x, unit(bell(note, 2.9, 0.8 + 0.2 * level)), at, level)
        put(x, unit(strike([410, 890, 1520], [0.05, 0.03, 0.02], [1, 0.6, 0.35], 0.1, 0.001)), at - 0.001, 0.10 * level)
    put(x, unit(strike([230, 370, 640], [0.06, 0.05, 0.03], [1, 0.7, 0.3], 0.15, 0.003)), 0.001, 0.05)     # the bracket
    return fade(wet(x, yard(r), 0.16), 0.0005, 0.5)


# -------------------------------------------------------------------------------------------------------- the musical ones

@sound("gold", trim=1, quality=6)
def gold(r):
    """Something rare: three soft horns open a chord and small bells run up through it."""
    total = 3.2
    x = np.zeros((samples(total), 2))
    warm = replace(CORNET, speak=0.20, scoop=10, let_go=0.30, dark=0.30, vibrato=7, breath=-54)
    # The third is tuned pure, a seventh of a semitone low, as horn players do: then the chord stands still.
    for key, side, level in ((midi("G3"), -0.35, 0.50), (midi("D4") + 0.02, 0.30, 0.46), (midi("B4") - 0.137, 0.0, 0.42)):
        horn = wind([Note(0.02, key, 1.55, level)], warm, total, r, loop=False, depth=0.7)
        put(x, horn, 0.0, 0.50, side)
    for i, key in enumerate(("D5", "G5", "B5", "D6", "G6")):
        put(x, celesta(midi(key), r, 0.75 - 0.05 * i, 1.7), 0.10 + 0.088 * i + r.normal(0, 0.004), 0.15, -0.5 + 0.25 * i)
    put(x, celesta(midi("B5"), r, 0.5, 1.6), 0.74, 0.09, 0.4)
    put(x, celesta(midi("D6"), r, 0.4, 1.6), 1.02, 0.07, -0.3)
    return fade(wet(x, room(r), 0.30)[:samples(total)].mean(axis=1), 0.001, 0.8)


@sound("good", trim=0)
def good(r):
    """The call of the theme, quick and light on the guitar, with the open strings under its last note."""
    notes = [Note(0.012, midi("D4"), 0.6, 0.50, 4), Note(0.112, midi("G4"), 1.2, 0.56, 5), Note(0.012, midi("G3"), 1.5, 0.40, 3),
             Note(0.215, midi("B4"), 1.5, 0.66, 5), Note(0.222, midi("D4"), 1.4, 0.36, 4), Note(0.212, midi("G2"), 1.4, 0.34, 0)]
    x = guitar(notes, 1.75, r, loop=False, vibrato=4)[:samples(1.75)]
    return fade(wet(x, room(r), 0.13)[:samples(1.75)].mean(axis=1), 0.001, 0.45)


@sound("bad", trim=-1)
def bad(r):
    """The same call turned over: down instead of up, in the minor, and stopped by the hand."""
    notes = [Note(0.012, midi("Bb3"), 0.17, 0.46, 3), Note(0.200, midi("G3"), 0.17, 0.44, 3), Note(0.402, midi("Eb3"), 0.55, 0.48, 2),
             Note(0.410, midi("G2"), 0.50, 0.36, 0)]
    x = guitar(notes, 1.3, r, loop=False, vibrato=0)[:samples(1.3)]
    x = passband(x, None, 2200, 1)
    return fade(wet(x, room(r), 0.11)[:samples(1.3)].mean(axis=1), 0.001, 0.25)
