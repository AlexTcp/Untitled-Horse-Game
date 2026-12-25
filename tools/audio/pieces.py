"""The three pieces of music: the score from tune.py played by the band of instruments.py.

Every part is rendered by itself, brought to a loudness that suits its place in the band, given a seat between left and right,
and then all of them sound in the same small wooden room. The parts, the bodies of the instruments and the room all run on a
circle of exactly the length of the piece, so the last bar rings into the first one and the loop has no seam.
"""
import numpy as np

import tune
from instruments import CLARINET, CORNET, brush_sweep, brush_tap, guitar, piano, room, upright_bass, wind
from kit import SR, convolve, db, eq, loudness, put, samples, sound

# Part: loudness against the tune in LU, seat from left (-1) to right (1), and how much of it goes to the room.
MORNING = {"lead": (0.0, 0.18, 0.32), "guitar": (-4.0, -0.30, 0.28), "bass": (-4.5, 0.0, 0.14), "brushes": (-18.0, 0.0, 0.25)}
EVENING = {"piano": (0.0, -0.10, 0.36), "lead": (1.5, 0.25, 0.36), "guitar": (-7.0, 0.32, 0.34)}
TITLE = {"clarinet": (0.0, -0.15, 0.38), "cornet": (-0.5, 0.20, 0.46), "guitar": (-6.0, -0.35, 0.28), "piano": (-8.5, 0.35, 0.32),
         "bass": (-4.0, 0.0, 0.14), "brushes": (-18.0, 0.0, 0.25)}
# Lines that are played by the same person on the same instrument.
TOGETHER = {"under": "lead", "clarinet low": "clarinet", "cornet low": "cornet", "piano under": "piano", "piano left": "piano",
            "piano fill": "piano"}


def seat(x, pan):
    """A stereo instrument moved towards one side: louder there, and there a moment earlier. For loops."""
    if x.ndim == 1:
        x = np.stack([x, x], axis=1) * np.sqrt(0.5)
    angle = (pan + 1) * np.pi / 4
    x = x * np.array([np.cos(angle), np.sin(angle)]) * np.sqrt(2)
    late = int(round(abs(pan) * 0.00030 * SR))
    x[:, 1 if pan < 0 else 0] = np.roll(x[:, 1 if pan < 0 else 0], late)
    return x


def drum(hits, total, r):
    track = np.zeros((samples(total), 2))
    for at, kind, strength, beat in hits:
        if kind == "tap":
            put(track, brush_tap(r, strength), at, pan=float(r.uniform(-0.15, 0.25)), loop=True)
        else:
            put(track, brush_sweep(r, beat * 1.25, strength * 0.5), at - 0.05, pan=-0.2, loop=True)
    return track


def band(piece, balance, r):
    """Every part of a piece as a stereo track at its own level, before the room."""
    played = {}
    for part, notes in tune.perform(piece, r).items():
        played.setdefault(TOGETHER.get(part, part), []).extend(notes)
    total = piece.seconds
    out = {}
    for part, notes in played.items():
        if part in ("guitar", "lead"):
            x = guitar(notes, total, r, vibrato=6.0 if part == "lead" else 0.0)
        elif part == "bass":
            x = upright_bass(notes, total, r)
        elif part == "piano":
            x = piano(notes, total, r, felt=1.1)
        elif part == "clarinet":
            x = wind(notes, CLARINET, total, r)
        elif part == "cornet":
            x = wind(notes, CORNET, total, r)
        else:
            x = drum(notes, total, r)
        level, pan, send = balance[part]
        x = seat(x, pan) if part != "brushes" else x
        out[part] = (x * db(-26 + level - loudness(x)), send)
    return out


def mix(piece, balance, r):
    parts = band(piece, balance, r)
    dry = sum(x for x, _ in parts.values())
    sent = sum(x * send for x, send in parts.values())
    ring = convolve(sent, room(r), loop=True)
    # A little less of the thick octave where every instrument here is strong, and a soft top like an old record.
    return eq(dry + ring, [(30, -9), (45, 0), (170, 0), (300, -1.5), (520, 0), (4000, 0), (9000, -2), (15000, -9)], loop=True)


@sound("morning", "music", loop=True)
def morning(r):
    return mix(tune.morning(), MORNING, r)


@sound("evening", "music", loop=True)
def evening(r):
    return mix(tune.evening(), EVENING, r)


@sound("title", "music", loop=True)
def title(r):
    return mix(tune.title(), TITLE, r)
