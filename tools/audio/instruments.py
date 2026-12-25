"""The band: guitar, upright bass, upright piano, clarinet, cornet, brushes and small bells.

Strings are modal models: every partial of the string has its own pitch (stiff strings run sharp), its own rate of dying
away (high ones go first, and faster where the body takes their energy) and a strength that follows from where and how it was
plucked. A string moves in two directions that decay at different rates, which gives the slow beating and the long quiet
tail of a real one. What the string does to the bridge is then heard through the resonances of a wooden body.

Winds are additive with a brightness that follows the breath: louder is brighter, and high harmonics speak later.

All players take notes as objects with a start in seconds and return the dry instrument, stereo where it has a body.
"""
from dataclasses import dataclass

import numpy as np
from scipy import signal

from kit import (SR, clock, convolve, curve, db, drift, fade, fir, line, loudest, noise, passband, put, samples, space)

A4 = 440.0
NAMES = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


# Roughly what the ear makes of each frequency at a quiet level, in dB: used to give all notes of an instrument one loudness.
EAR = [(40, -20), (60, -15), (100, -9), (200, -4), (400, -1), (1000, 0), (2000, 1), (3500, 3), (5000, 2), (9000, -5)]


def even_out(at, level):
    """Scales the partials of a note so that every key is about as loud as the others."""
    return level / np.sqrt(np.sum((level * db(curve(EAR, at))) ** 2))


def touch(keys, sing):
    """What a player's hand learns: keys that the instrument gives out too loudly are played softer, the shy ones firmer.

    `sing(key)` is one note of the finished instrument. Gives a gain for each key that takes away most of the unevenness.
    """
    loud = {key: loudest(sing(key), 0.3) for key in sorted(set(keys))}
    middle = np.median(list(loud.values()))
    return {key: float(db(0.85 * (middle - level))) for key, level in loud.items()}


def midi(name):
    """'F#4' to 66."""
    step = NAMES[name[0]] + name.count("#") - name[1:].count("b")
    return 12 * (int(name.lstrip("ABCDEFG#b")) + 1) + step


def pitch(number):
    """The frequency of a midi number, fractions included."""
    return A4 * 2 ** ((number - 69) / 12)


@dataclass
class Note:
    start: float            # seconds
    key: float              # midi number
    seconds: float          # how long it is held; what rings on after that is the instrument's business
    strength: float = 0.6   # 0 to 1
    string: int = -1        # which string of the guitar or bass, 0 is the lowest
    slur: bool = False      # winds: joined to the note before


# --------------------------------------------------------------------------------------------------------- resonances

def resonances(modes, seconds, direct=0.0):
    """The response of a wooden body. `modes` lists (Hz, q, gain at the peak in dB)."""
    n = samples(seconds)
    t = clock(n)
    ir = np.zeros(n)
    for hz, q, level in modes:
        tau = q / (np.pi * hz)
        ir += 2 * db(level) / (tau * SR) * np.exp(-t / tau) * np.sin(2 * np.pi * hz * t)
    ir[0] += direct
    return fade(ir, 0, seconds * 0.15)


def wooden(r, main, low, high, spacing, q, level, slope, seconds, direct, colour=None, spread=2.5):
    """A stereo pair of responses: the strong low modes alike on both sides, the crowd of high ones different."""
    at = [low]
    while at[-1] < high:
        at.append(at[-1] + spacing * r.uniform(0.45, 1.55) * (at[-1] / low) ** 0.35)
    sides = []
    for _ in range(2):
        crowd = [(f * r.uniform(0.997, 1.003), q * np.exp(r.normal(0, 0.25)),
                  level + slope * np.log2(f / low) + r.normal(0, spread)) for f in at]
        ir = resonances(list(main) + crowd, seconds, direct)
        # Neighbouring modes push in turn against and with each other, as in a real plate.
        sides.append(ir)
    pair = np.stack(sides, axis=1)
    if colour:
        pair = convolve(pair, fir(colour))[:len(pair)]
    return pair


# ------------------------------------------------------------------------------------------------------------ strings

@dataclass
class StringKind:
    """What a kind of string is like, whichever note it plays."""
    stiffness: float        # inharmonicity at 110 Hz for an open string
    ring: float             # seconds for the lowest partial of a 110 Hz note to fall 60 dB
    ring_high: float        # the same at 1 kHz
    steep: float            # how fast that shrinks towards the top
    reach: float            # plucking place, metres from the bridge
    length: float           # of the open string, metres
    soft: float             # cut-off of a gentle pluck, Hz
    bright: float           # cut-off of a strong one
    finger: float           # seconds the finger takes to let go
    top: float = 9000.0     # no partials above this


STEEL = StringKind(stiffness=6e-5, ring=5.2, ring_high=1.8, steep=1.2, reach=0.135, length=0.645, soft=2100, bright=5200,
                   finger=0.0018)
GUT = StringKind(stiffness=1.0e-4, ring=2.9, ring_high=0.34, steep=1.1, reach=0.24, length=1.05, soft=480, bright=1000,
                 finger=0.0050, top=4000)

# Where the body takes energy from the string: near these the partials die sooner. (Hz, width in Hz, extra decay per s)
GUITAR_TAKES = [(104, 9, 1.6), (191, 14, 2.6), (232, 16, 1.4), (377, 24, 1.8), (430, 26, 1.2), (560, 40, 1.0)]
BASS_TAKES = [(61, 6, 1.0), (103, 9, 1.8), (168, 14, 1.4), (228, 18, 1.0)]


def pluck(note, open_key, kind, takes, r, vibrato=0.0, cut=None):
    """One plucked note as the force on the bridge. `cut` is when something stops it, in seconds from its start."""
    hz = pitch(note.key + r.normal(0, 0.012))
    long = kind.length * 2 ** (-(note.key - open_key) / 12)
    place = np.clip((kind.reach + r.normal(0, 0.008)) / long, 0.06, 0.48)
    power = np.clip(note.strength, 0.02, 1.0)
    cutoff = kind.soft * (kind.bright / kind.soft) ** power
    stiff = kind.stiffness * (hz / 110) ** 1.1 * (0.645 / kind.length)

    k = np.arange(1, int(min(kind.top, SR * 0.42) / hz) + 1)
    at = k * hz * np.sqrt(1 + stiff * k ** 2) / np.sqrt(1 + stiff)
    first = kind.ring * (110 / hz) ** 0.36
    fall = 1 / first + (at / 1000) ** kind.steep / kind.ring_high
    for centre, width, extra in takes:
        fall = fall + extra / 6.91 / (1 + ((at - centre) / width) ** 2)
    ring = 1 / fall * np.exp(r.normal(0, 0.10, len(k)))
    level = np.sin(np.pi * k * place) / k / (1 + (at / cutoff) ** 2) ** 0.8
    level = even_out(at, level * np.exp(r.normal(0, 0.08, len(k))))

    end = min(ring.max() * 1.1, 9.0)
    if cut is not None:
        end = min(end, cut + 0.25)
    n = samples(end)
    t = clock(n)
    # A hard pluck stretches the string, so it starts a few cents sharp.
    warp = t + 0.0045 * power ** 2 * 0.035 * (1 - np.exp(-t / 0.035))
    if vibrato > 0 and end > 0.45:
        depth = vibrato * np.clip((t - 0.28) / 0.35, 0, 1) * np.log(2) / 1200
        rate = r.uniform(4.6, 5.4)
        warp = warp + np.cumsum(depth * np.sin(2 * np.pi * rate * t + r.uniform(0, 6.28))) / SR
    # The two directions the string swings in: up and down drives the body, side to side hardly does and so lasts.
    apart = 1 + r.uniform(2.5e-4, 7e-4)
    out = np.zeros(n)
    for f, a, long_ring in zip(at, level, ring):
        for turn, share, last in ((1.0, 1.0, 1.0), (apart, 0.30, 1.9)):
            loud = abs(a) * share
            if loud < 2e-5:
                continue
            m = min(n, samples(long_ring * last * min(1.25, np.log10(loud / 2e-6) / 3)))
            if m > 8:
                out[:m] += a * share * np.exp(-6.91 * t[:m] / (long_ring * last)) * np.cos(2 * np.pi * f * turn * warp[:m])
    let_go = samples(kind.finger * (1.6 - power))
    out[:let_go] *= 0.5 - 0.5 * np.cos(np.pi * np.arange(let_go) / let_go)
    out *= power ** 1.35
    if cut is not None and samples(cut) < n:
        at_cut = samples(cut)
        out[at_cut:] *= np.exp(-clock(n - at_cut) / 0.030)
    return out


def fingertip(r, strength, wound):
    """The skin on the string just before it is let go."""
    n = samples(0.03)
    band = [(200, -30), (900, -8), (2200, 0), (4200, -6), (8000, -24)] if wound else [(200, -34), (1500, -8), (3200, 0),
                                                                                     (6000, -12), (10000, -30)]
    return noise(n, r, band) * line([(0, 0), (0.012, 0.6), (0.022, 1), (0.027, 0.2), (0.03, 0)], n) * strength


GUITAR = [midi(k) for k in ("E2", "A2", "D3", "G3", "B3", "E4")]
BASS = [midi(k) for k in ("E1", "A1", "D2", "G2")]


def guitar_body(r):
    main = [(103.8, 13, -3.0), (191, 18, 2.0), (232, 22, -3.5), (301, 24, -9), (377, 26, -2.0), (430, 28, -5.0), (512, 28, -6),
            (560, 30, -4.5), (655, 32, -6.0), (742, 34, -7.5)]
    return wooden(r, main, 800, 7000, 62, 38, -9.0, -1.2, 0.35, 0.18,
                  [(40, -26), (75, -9), (110, -1), (250, 0), (1500, 0), (3000, -2), (5000, -7), (9000, -18), (16000, -34)])


def bass_body(r):
    main = [(61, 9, -1.0), (103, 14, 1.0), (168, 16, -2.0), (228, 18, -3.5), (310, 20, -6), (395, 22, -7), (520, 24, -9)]
    return wooden(r, main, 600, 3200, 70, 26, -13.0, -4.0, 0.4, 0.10,
                  [(28, -20), (41, -5), (60, 0), (300, 0), (900, -3), (2500, -14), (6000, -34)])


def play_strings(notes, tuning, kind, takes, body, total, r, loop=True, vibrato=0.0, noise_level=0.010, name=""):
    """Plays notes on a set of strings. A new note on a string always ends the one before it, as on the instrument."""
    track = np.zeros(samples(total))
    by_string = {}
    for note in sorted(notes, key=lambda x: x.start):
        if note.string < 0:
            raise ValueError(f"{name}: no string given for key {note.key}")
        if not -0.5 <= note.key - tuning[note.string] <= 19.5:
            raise ValueError(f"{name}: key {note.key} is not on string {note.string}")
        by_string.setdefault(note.string, []).append(note)

    def sing(place):
        key, string = place
        return convolve(pluck(Note(0, key, 0.8, 0.6), tuning[string], kind, takes, np.random.default_rng(7), cut=0.8), body)

    even = touch([(note.key, note.string) for note in notes], sing)
    for string, line_ in by_string.items():
        cents = r.normal(0, 0.012)   # nobody tunes perfectly, but the string stays where it is
        for i, note in enumerate(line_):
            following = line_[(i + 1) % len(line_)].start + (total if i + 1 == len(line_) else 0)
            stop = min(note.seconds, following - note.start - 0.006)
            if not loop and i + 1 == len(line_):
                stop = note.seconds
            tone = pluck(Note(note.start, note.key + cents, note.seconds, note.strength, string), tuning[string], kind, takes,
                         r, vibrato, max(0.03, stop))
            put(track, tone, note.start, even[note.key, string], loop=loop)
            tip = fingertip(r, noise_level * note.strength ** 0.8, string < 3)
            put(track, tip, note.start - 0.027, loop=loop)
    return convolve(track, body, loop)


def guitar(notes, total, r, loop=True, vibrato=5.0):
    return play_strings(notes, GUITAR, STEEL, GUITAR_TAKES, guitar_body(r), total, r, loop, vibrato, 0.010, "guitar")


def upright_bass(notes, total, r, loop=True):
    return play_strings(notes, BASS, GUT, BASS_TAKES, bass_body(r), total, r, loop, 4.0, 0.012, "bass")


def on_guitar(key, highest=False, lowest_string=0):
    """A comfortable string for a key: the thinnest that has it (melody) or the thickest within five frets."""
    strings = range(5, lowest_string - 1, -1) if highest else range(lowest_string, 6)
    for s in strings:
        fret = key - GUITAR[s]
        if 0 <= fret <= (14 if highest else 5):
            return s
    raise ValueError(f"no string for {key}")


def on_bass(key):
    for s in range(3, -1, -1):
        if 0 <= key - BASS[s] <= (12 if s == 3 else 7):
            return s
    raise ValueError(f"no bass string for {key}")


# -------------------------------------------------------------------------------------------------------------- piano

def piano_body(r):
    main = [(62, 10, -6), (88, 12, -3), (118, 14, -1), (157, 15, 0), (199, 16, -1), (244, 18, -2), (296, 18, -1), (352, 20, -3)]
    return wooden(r, main, 420, 6500, 48, 34, -6.0, -1.0, 0.45, 0.22,
                  [(30, -24), (60, -8), (100, -2), (200, 0), (1200, 0), (2500, -3), (5000, -9), (10000, -24)], 2.0)


def hammer(note, r, felt=1.0):
    """One piano note before the soundboard: two or three strings a little apart, struck by an old soft hammer."""
    hz = pitch(note.key + r.normal(0, 0.006))
    power = np.clip(note.strength, 0.02, 1)
    stiff = 2.2e-4 * 2 ** (max(0, note.key - 48) / 11.0) + 6e-5 * 2 ** (max(0, 48 - note.key) / 14)
    k = np.arange(1, min(60, int(9000 / hz)) + 1)
    at = k * hz * np.sqrt(1 + stiff * k ** 2) / np.sqrt(1 + stiff)
    at, k = at[at < 9000], k[at < 9000]
    # How long the felt stays on the string sets how dull it is. High hammers are lighter and harder.
    cutoff = (330 + 1.05 * hz) * (0.75 + 1.5 * power) / felt
    level = np.abs(np.sin(np.pi * k * 0.118)) + 0.02
    level = even_out(at, level / k ** 0.35 / (1 + (at / cutoff) ** 2) ** 1.25)
    first = 9.0 * 2 ** (-(note.key - 48) / 15)
    ring = 1 / (1 / first + (at / 1000) ** 1.15 / 5.0)
    held = note.seconds
    end = min(ring.max() * 1.3, held + 0.7, 8.0)
    n = samples(end)
    t = clock(n)
    out = np.zeros(n)
    strings = 1 if note.key < 41 else (2 if note.key < 53 else 3)
    spread = r.normal(0, 0.35, strings) * 0.8     # cents
    spread -= spread.mean()
    for f, a, long in zip(at, level, ring):
        bend = r.normal(0, 0.15)
        for s in range(strings):
            hz_s = f * 2 ** ((spread[s] + bend) / 1200)
            # Prompt sound, then the quieter after-sound that stays when the strings have fallen out of step.
            for share, last in ((0.86, 0.55), (0.14, 1.9)):
                loud = a * share / strings
                if loud < 3e-5:
                    continue
                m = min(n, samples(long * last * 1.2))
                out[:m] += loud * np.exp(-6.91 * t[:m] / (long * last)) * np.sin(2 * np.pi * hz_s * t[:m] + 0.4 * s)
    rise = samples(0.0016 + 0.0022 * (1 - power))
    out[:rise] *= 0.5 - 0.5 * np.cos(np.pi * np.arange(rise) / rise)
    if held < end:
        at_off = samples(held)
        out[at_off:] *= np.exp(-clock(n - at_off) / (0.055 if note.key > 52 else 0.085))
    # The wooden thump of key and hammer, felt more than heard.
    thump = noise(samples(0.07), r, [(60, -6), (140, 0), (420, -4), (1200, -20), (4000, -46)])
    thump *= np.exp(-clock(len(thump)) / 0.013)
    out[:len(thump)] += fade(thump, 0.002, 0.02) * 0.035 * power ** 0.6
    return out * power ** 1.5


def piano(notes, total, r, loop=True, felt=1.0):
    track, wood = np.zeros(samples(total)), piano_body(r)
    even = touch([note.key for note in notes], lambda key: convolve(hammer(Note(0, key, 0.8, 0.6), np.random.default_rng(7), felt), wood))
    for note in notes:
        put(track, hammer(note, r, felt), note.start, even[note.key], loop=loop)
    return convolve(track, wood, loop)


# -------------------------------------------------------------------------------------------------------------- winds

@dataclass
class WindKind:
    """How a blown instrument answers. Levels in dB; `dark` is what it loses per octave and per dB of softness."""
    colour: list            # level of the harmonics by frequency at a full, easy tone
    even: list              # what the even harmonics lack, by frequency
    dark: float             # extra loss above 1 kHz: dB per octave for each dB under full tone
    speak: float            # seconds a tongued note takes to come up
    late: float             # extra seconds for each kHz above the fundamental: high harmonics speak later
    join: float             # seconds from pitch to pitch when slurred
    let_go: float           # seconds to die away at the end
    scoop: float            # cents the note starts below its pitch
    breath: float           # level of the breath noise, dB
    air: list               # its colour
    vibrato: float          # cents
    pulse: float            # how much the vibrato moves the loudness, dB
    rate: float


CLARINET = WindKind(
    colour=[(130, 0), (500, 0), (900, -3), (1500, -10), (2300, -20), (3400, -32), (5000, -46), (7000, -62), (10000, -85)],
    even=[(300, -33), (700, -24), (1200, -14), (1900, -7), (3000, -3), (5000, -1)],
    dark=0.10, speak=0.060, late=0.012, join=0.018, let_go=0.085, scoop=9, breath=-50,
    air=[(150, -26), (500, -10), (1200, -2), (2600, 0), (5000, -8), (9000, -24)], vibrato=7, pulse=0.9, rate=4.9)

CORNET = WindKind(
    colour=[(150, -4), (350, 0), (900, 1), (1400, -2), (2100, -10), (3200, -22), (4600, -35), (6500, -50), (10000, -78)],
    even=[(100, 0)],
    dark=0.17, speak=0.030, late=0.010, join=0.022, let_go=0.075, scoop=28, breath=-50,
    air=[(200, -20), (700, -6), (1800, 0), (4000, -4), (8000, -18)], vibrato=13, pulse=1.4, rate=5.3)


def wind(notes, kind, total, r, loop=True, tail=0.6, depth=1.0):
    """Plays a single line on a blown instrument. Slurred notes share one breath: the tone never stops between them."""
    lead = 0.25                                     # room for a note that starts at 0 to be tongued a moment early
    n = samples(total + lead + tail)
    t = clock(n)
    control = 32                                    # the envelopes are worked out on every 32nd sample
    c = np.arange(0, n + control, control)
    ct = c / SR
    keys = np.full(len(c), float(notes[0].key))
    level = np.full(len(c), -90.0)
    puff = np.zeros(len(c))
    age = np.full(len(c), 9.0)                      # seconds since the last tongued start: high harmonics lag behind it
    wobble = np.zeros(len(c))
    notes = sorted(notes, key=lambda x: x.start)
    for i, note in enumerate(notes):
        start = note.start + lead
        joined_on = i + 1 < len(notes) and notes[i + 1].slur
        end = notes[i + 1].start + lead if joined_on else start + note.seconds
        full = 20 * np.log10(np.clip(note.strength, 0.05, 1))
        own = ct - start
        here = (ct >= start - 0.02) & (ct < end + (0 if joined_on else kind.let_go * 4))
        span = max(0.05, end - start)
        # A held note grows a little and then eases off.
        shape = full + 1.6 * np.sin(np.pi * np.clip(own / span, 0, 1) ** 0.8) - 1.2 * np.clip(own / span - 0.7, 0, 1)
        if note.slur and i > 0:
            before = np.clip(own / 0.05, 0, 1)
            shape = shape - 2.2 * np.exp(-((own - 0.004) / 0.018) ** 2)
            shape = level[max(0, np.searchsorted(ct, start) - 1)] * (1 - before) + shape * before
            bend = 0.5 - 0.5 * np.cos(np.pi * np.clip((own + kind.join / 2) / kind.join, 0, 1))
            new = notes[i - 1].key * (1 - bend) + note.key * bend
        else:
            speak = kind.speak * r.uniform(0.85, 1.2) * (1.35 - 0.5 * note.strength)
            up = np.clip((own + 0.35 * speak) / speak, 0, 1)
            # In quick tonguing the air goes on behind the tongue, so the tone only dips between two notes.
            close = i > 0 and note.start - notes[i - 1].start - notes[i - 1].seconds < 0.07
            shape = shape - (24 if close else 60) * (1 - up) ** 1.7
            new = note.key - kind.scoop / 100 * np.exp(-np.maximum(own + 0.01, 0) / 0.022) * r.uniform(0.4, 1.2)
            age[here] = np.maximum(own[here] + 0.35 * speak, 0)
            puff[here] += 1.6 * np.exp(-np.maximum(own[here] + 0.02, 0) / 0.030)
        if not joined_on:
            gone = np.clip((own - span) / kind.let_go, 0, 4)
            shape = shape - 14 * gone - 9 * gone ** 2
            new = new - 0.10 * np.clip((own - span) / 0.08, 0, 1)
        keys[here] = np.broadcast_to(new, len(c))[here]
        level[here] = shape[here]
        if span > 0.55:
            wobble[here] = np.clip((own[here] - 0.32) / 0.5, 0, 1) * np.clip((span - own[here]) / 0.15, 0, 1)
    # Where nothing is written the pitch stays where it was, silent.
    cents = 2.2 * np.interp(ct, t, drift(n, 1.1, r)) + 1.2 * np.interp(ct, t, drift(n, 9, r))
    phase = 2 * np.pi * np.cumsum(kind.rate * (1 + 0.05 * np.interp(ct, t, drift(n, 1.5, r)))) * control / SR
    sway = np.sin(phase) * wobble * depth
    keys = keys + (cents + kind.vibrato * sway) / 100
    level = level + kind.pulse * sway + 0.35 * np.interp(ct, t, drift(n, 4, r))
    hz_c = pitch(keys)
    hz = np.interp(np.arange(n), c, hz_c)
    turn = 2 * np.pi * np.cumsum(hz) / SR
    out = np.zeros(n)
    soft = np.maximum(0, -level)                    # dB under a full tone
    power = 0
    for k in range(1, 41):
        power = power + db(curve(kind.colour, k * hz_c) + (curve(kind.even, k * hz_c) if k % 2 == 0 else 0)
                           + curve(EAR, k * hz_c)) ** 2
    level = level - 10 * np.log10(power)
    for k in range(1, 41):
        at = k * hz_c
        if at.min() > 11000:
            break
        gain = curve(kind.colour, at) + (curve(kind.even, at) if k % 2 == 0 else 0)
        gain = gain - kind.dark * np.minimum(soft, 30) * np.maximum(0, np.log2(np.maximum(at, 1) / 1000))
        slow = kind.late * np.maximum(at - 600, 0) / 1000 + 0.004
        speaking = 1 - np.exp(-(age / slow) ** 1.5)
        a = db(np.where(level < -85, -140, gain + level)) * speaking
        if a.max() < 3e-6:
            continue
        out += np.interp(np.arange(n), c, a) * np.sin(k * turn + r.uniform(0, 0.6))
    air = noise(n, r, kind.air) * db(kind.breath)
    loud = np.interp(np.arange(n), c, db(np.maximum(level, -90)) ** 0.7 * (level > -85) * (1 + puff))
    out += air * loud
    track = np.zeros(samples(total)) if loop else np.zeros(n)
    if loop:
        put(track, out, -lead, loop=True)
        return track
    return out[samples(lead):]


# ------------------------------------------------------------------------------------------------- brushes and bells

def brush_tap(r, strength):
    """Wires laid on a snare drum: a soft burst with the wires scattering, over a breath of drum."""
    n = samples(0.22)
    x = noise(n, r, [(150, -22), (400, -10), (1500, -3), (3500, 0), (6500, -5), (11000, -16)])
    scatter = 0.55 + 0.45 * np.abs(drift(n, 260, r))
    x *= scatter * line([(0, 0), (0.004, 1), (0.02, 0.55), (0.06, 0.18), (0.13, 0.05), (0.22, 0)], n)
    t = clock(n)
    drum = np.sin(2 * np.pi * 182 * t) * np.exp(-t / 0.028) + 0.5 * np.sin(2 * np.pi * 297 * t) * np.exp(-t / 0.018)
    return fade(x + 0.16 * drum, 0.001, 0.03) * strength


def brush_sweep(r, seconds, strength):
    """One circle of the brush on the skin."""
    n = samples(seconds)
    x = noise(n, r, [(200, -30), (700, -12), (2200, -2), (4500, 0), (7500, -7), (12000, -20)])
    u = np.linspace(0, 1, n)
    round_ = np.sin(np.pi * u) ** 1.3 * (0.75 + 0.25 * np.sin(2 * np.pi * (u - 0.1)))
    grain = 0.8 + 0.2 * drift(n, 90, r)
    return x * round_ * grain * strength


def celesta(key, r, strength=0.6, ring=1.6):
    """A small steel bar over a wooden box."""
    hz = pitch(key)
    n = samples(ring * 1.3)
    t = clock(n)
    x = np.zeros(n)
    for ratio, level, last in ((1, 1, 1), (1.0013, 0.35, 1.2), (2.76, 0.22 * strength, 0.35), (5.40, 0.10 * strength, 0.12),
                               (8.93, 0.03 * strength, 0.06)):
        f = hz * ratio
        if f < 14000:
            x += level * np.exp(-6.91 * t / (ring * last)) * np.sin(2 * np.pi * f * t + r.uniform(0, 1))
    x[:64] *= np.linspace(0, 1, 64)
    knock = passband(r.standard_normal(samples(0.02)), 300, 1500) * np.exp(-clock(samples(0.02)) / 0.004)
    x[:len(knock)] += 0.05 * knock
    return x * strength


def room(r):
    """The small wooden room the band plays in: a few early reflections, then a soft tail of about a second.

    At a send of 1 it is as loud as the band itself, judged between 200 Hz and 2 kHz where music has its weight.
    """
    tail = space(r, [(100, 0.95), (500, 1.05), (2000, 0.85), (5000, 0.5), (10000, 0.3)], 1.5, 0.014,
                 [(80, -14), (200, -3), (500, 0), (2000, -2), (5000, -9), (10000, -20)], 0.018)
    early = np.zeros((samples(0.06), 2))
    for ms, level, side in ((7.1, 0.50, -0.6), (11.3, 0.42, 0.7), (16.9, 0.34, 0.2), (23.2, 0.28, -0.8), (31.0, 0.22, 0.5),
                            (41.7, 0.16, -0.2)):
        dot = np.zeros(samples(0.004))
        dot[8] = 1
        put(early, passband(dot, None, 4200, 1), ms / 1000, level, side)
    out = np.zeros_like(tail)
    out[:len(early)] += early * 0.55
    out += tail * 0.8
    hz = np.fft.rfftfreq(len(out), 1 / SR)
    answer = np.abs(np.fft.rfft(out, axis=0))[(hz > 200) & (hz < 2000)]
    return out / np.sqrt(np.mean(answer ** 2))


def cents_off(measured, wanted):
    return 1200 * np.log2(measured / wanted)


def spectrum_peaks(x, count=20, low=40, high=9000):
    """The strongest partials of a tone as (Hz, dB): used by the checks, not by the instruments."""
    size = min(len(x), 1 << 16)
    y = 20 * np.log10(np.abs(np.fft.rfft(x[:size] * np.hanning(size), size * 4)) + 1e-9)
    f = np.fft.rfftfreq(size * 4, 1 / SR)
    at, _ = signal.find_peaks(y, distance=int(25 / (f[1])), prominence=12)
    at = at[(f[at] > low) & (f[at] < high)]
    best = sorted(at, key=lambda i: -y[i])[:count]
    return sorted((float(f[i]), float(y[i] - y.max())) for i in best)
