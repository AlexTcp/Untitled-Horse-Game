"""The tune of the game, written down.

A waltz in G. Everything grows from three small shapes: the CALL, three rising notes taken from the bugle call that opens every
race; the CANTER, long-short-long; and the SIGH, a long note leaning down a step. The call rises while the bass walks down a whole
octave under it. The second half answers by reaching a step higher, to E, which then sinks to E flat over a minor chord: the
wistful moment of the piece. The middle part falls by thirds in three waves until the call lifts it back.

    A1  D  G  B | D . c A | B - G | F# -  | E  G  C | D . c B | C - B | A - F#
    A2  D  G  B | D . c A | G B E | D . c B | E - - | Eb - C | B - A | G - -
    B   E . d E | D - B | C . b C | B - G | A . g A | G - - | A C# E | D - C

This file holds only notes: the melody, its second voice and tenor line, the harmony, and three arrangements. pieces.py plays
them. `review` prints the score and checks it by the rules of the trade (python tools/audio/check.py --score).
"""
from dataclasses import dataclass, field

import numpy as np

from instruments import BASS, GUITAR, Note, midi, on_bass, on_guitar, pitch

BEATS = 3
PHRASE = 4 * BEATS


# ------------------------------------------------------------------------------------------------------------ the theme

# "pitch:beats", one beat when nothing is said, r is a rest. An apostrophe marks a note begun afresh (tongued); winds join the rest.
A1 = "'D4 G4 B4 | D5:1.5 C5:.5 A4 | 'B4:2 G4 | F#4:3 | 'E4 G4 C5 | D5:1.5 C5:.5 B4 | 'C5:2 B4 | A4:2 F#4"
A2 = "'D4 G4 B4 | D5:1.5 C5:.5 A4 | 'G4 B4 E5 | D5:1.5 C5:.5 B4 | 'E5:3 | Eb5:2 C5 | 'B4:2 A4 | G4:3"
B = "'E5:1.5 D5:.5 E5 | D5:2 B4 | 'C5:1.5 B4:.5 C5 | B4:2 G4 | 'A4:1.5 G4:.5 A4 | G4:3 | 'A4 C#5 E5 | D5:2 C5"

# Under A2: the old way for two horns, thirds and sixths with an open fourth in between.
A2_SECOND = "'B3 D4 G4 | A4:2 D4 | 'E4 G4 B4 | B4:1.5 A4:.5 G4 | 'G4:3 | G4:2 Eb4 | 'D4:2 C4 | B3:3"
# Under A1: a tenor line that walks down with the bass, then leans on the last chord and resolves.
A1_TENOR = "'B3:3 | A3:3 | 'G3:3 | A3:3 | 'C4:3 | G3:3 | 'E3:2 G3 | G3:2 F#3"
B_SECOND = "r:3 | r:3 | r:3 | r:3 | 'F4:1.5 E4:.5 F4 | C4:3 | r:3 | r:3"

# One chord to the bar, or "chord:beats" for more. The letter after the slash is the note in the bass.
A1_CHORDS = "G | D7/F# | Em7 | D | C | G/B | Am7 | D7sus:2 D7"
A2_CHORDS = "G | D7/F# | Em7 | G7/B | C | Cm | G/D:2 D7 | G"
B_CHORDS = "C | G/B | Am7 | Em/G | F | C/E | A7 | D7sus:2 D7"

# What each chord holds; its bass on the guitar and on the upright; three notes for the fingers of the guitar; three for the left
# hand of the piano, low to high.
CHORDS = {
    "G": ("G B D", "G2", "G2", "D3 G3 B3", "G2 D3 B3"),
    "D7/F#": ("D F# A C", "F#2", "F#2", "D3 A3 D4", "F#2 D3 A3"),
    "Em7": ("E G B D", "E2", "E2", "E3 G3 D4", "E2 B2 G3"),
    "Em/G": ("E G B", "G2", "G2", "E3 G3 B3", "G2 E3 B3"),
    "D": ("D F# A", "D3", "D2", "D3 A3 D4", "D3 F#3 A3"),
    "C": ("C E G", "C3", "C2", "E3 G3 C4", "C3 G3 C4"),
    "Cadd9": ("C D E G", "C3", "C2", "E3 G3 D4", "C3 G3 D4"),
    "G/B": ("G B D", "B2", "B1", "D3 G3 D4", "B2 D3 G3"),
    "Am7": ("A C E G", "A2", "A1", "E3 G3 C4", "A2 E3 C4"),
    "D7sus": ("D G A C", "D3", "D2", "A3 C4 G4", "D3 A3 C4"),
    "D7": ("D F# A C", "D3", "D2", "A3 C4 F#4", "D3 A3 C4"),
    "G7/B": ("G B D F", "B2", "B1", "D3 G3 F4", "B2 F3 G3"),
    "Cm": ("C Eb G", "C3", "C2", "Eb3 G3 C4", "C3 Eb3 G3"),
    "G/D": ("G B D", "D3", "D2", "G3 B3 G4", "D3 G3 B3"),
    "F": ("F A C E", "F2", "F2", "F3 A3 C4", "F2 C3 A3"),
    "C/E": ("C E G", "E2", "E2", "E3 G3 C4", "E2 C3 G3"),
    "A7": ("A C# E G", "A2", "A1", "E3 G3 C#4", "A2 E3 C#4"),
}


def tones(chord):
    return {midi(n + "4") % 12 for n in CHORDS[chord][0].split()}


@dataclass
class Event:
    at: float               # beats from the start of the piece
    beats: float
    key: int
    fresh: bool = True      # tongued or struck anew, not joined to the note before
    strength: float = 0.6
    ring: float = 0.0       # beats it may ring on beyond its written length


def read(text, start=0.0):
    """Notes from the shorthand above. Every bar has to add up."""
    notes, at = [], start
    for i, bar in enumerate(text.split("|")):
        filled = 0.0
        for word in bar.split():
            name, _, long = word.partition(":")
            beats = float(long) if long else 1.0
            fresh = name.startswith("'")
            name = name.lstrip("'")
            if name != "r":
                notes.append(Event(at + filled, beats, midi(name), fresh))
            filled += beats
        if abs(filled - BEATS) > 1e-9:
            raise ValueError(f"bar {i + 1} of '{text[:30]}...' holds {filled} beats")
        at += BEATS
    return notes


def read_chords(text, start=0.0):
    out, at = [], start
    for i, bar in enumerate(text.split("|")):
        filled = 0.0
        words = bar.split()
        for word in words:
            name, _, long = word.partition(":")
            beats = float(long) if long else (BEATS - filled if word is words[-1] else 1.0)
            if name not in CHORDS:
                raise ValueError(f"unknown chord {name}")
            out.append((at + filled, beats, name))
            filled += beats
        if abs(filled - BEATS) > 1e-9:
            raise ValueError(f"chord bar {i + 1} holds {filled} beats")
        at += BEATS
    return out


# -------------------------------------------------------------------------------------------------------- arrangements

@dataclass
class Piece:
    name: str
    bpm: float
    sections: list                                   # (name, bars, chords)
    parts: dict = field(default_factory=dict)        # part name to list of events
    melody: list = field(default_factory=list)       # the parts that carry the tune, for the checks
    ends: list = field(default_factory=list)         # beats at which a phrase ends, for the checks and for the breathing

    @property
    def bars(self):
        return sum(bars for _, bars, _ in self.sections)

    @property
    def seconds(self):
        return self.bars * BEATS * 60 / self.bpm

    @property
    def chords(self):
        out, at = [], 0
        for _, bars, text in self.sections:
            out += read_chords(text, at)
            at += bars * BEATS
        return out

    def start(self, name, turn=0):
        """The beat on which a section starts."""
        at = 0
        for own, bars, _ in self.sections:
            if own == name:
                if turn == 0:
                    return at
                turn -= 1
            at += bars * BEATS
        raise KeyError(name)

    def chord_span(self, beat):
        """The chord at this beat and the beat on which it gives way to another."""
        for at, beats, name in self.chords:
            if at - 1e-6 <= beat < at + beats - 1e-6:
                return name, at + beats
        raise ValueError(f"no chord at beat {beat}")

    def chord_at(self, beat):
        return self.chord_span(beat)[0]

    def add(self, part, events):
        self.parts.setdefault(part, []).extend(events)


def arch(beat):
    """How far a four-bar phrase has opened up at this beat: 0 at its ends, 1 a little past its middle."""
    return max(0.0, 1 - ((beat % PHRASE / PHRASE - 0.55) / 0.55) ** 2)


def shaped(events, low, high):
    """Gives a line its breath: it leans on high, long and first notes, and every phrase opens and closes again."""
    keys = [e.key for e in events]
    span = max(1, max(keys) - min(keys))
    for e in events:
        weight = 0.45 * (e.key - min(keys)) / span + 0.18 * min(1, e.beats / 2) + 0.12 * (e.at % BEATS < 0.01) + 0.25 * arch(e.at)
        e.strength = low + (high - low) * weight
    return events


# How the fingers of the guitar go through a bar, in eighths: b is the thumb, 1 2 3 the fingers, a dot lets it ring, + is two at once.
# The hand moves while the tune holds a long note and leaves room while the tune moves.
ROLL = "b 1 2 3 2 1"
FALL = "b 3 2 1 2 3"
OPEN = "b . 2 3 2 ."
STEP = "b . 1 . 2 3"
TURN = "b 1 2 3 3 2"        # for a bar that hangs on D7sus: the third finger falls from G to F sharp on the last beat
LEAN = "b . 2 3 2+3 ."      # for G over D and its D7
A1_HAND = [ROLL, OPEN, ROLL, FALL, STEP, OPEN, ROLL, TURN]
A2_HAND = [ROLL, OPEN, STEP, FALL, ROLL, ROLL, LEAN, ROLL]
B_HAND = [OPEN, ROLL, OPEN, FALL, OPEN, ROLL, STEP, TURN]


def picking(piece, start, patterns, thumb=True, strength=0.42):
    """The accompanying guitar over the given bars. Without the thumb (when the bass plays) its first finger starts the bar.

    Every note rings until its string is needed again or the hand moves on to the next chord.
    """
    out = []
    for bar, pattern in enumerate(patterns):
        for i, step in enumerate(pattern.split()):
            beat = start + bar * BEATS + i / 2
            chord = CHORDS[piece.chord_at(beat)]
            fingers = [midi(n) for n in chord[3].split()]
            bass = midi(chord[1])
            for sign in step.split("+"):
                if sign == ".":
                    continue
                if sign == "b":
                    key = bass if thumb else fingers[0]
                    if not thumb and key < 48:
                        key += 12
                else:
                    key = fingers[int(sign) - 1]
                level = strength * (0.92 + 0.16 * arch(beat)) + (0.12 if sign == "b" else 0) - (0.05 if i in (1, 3, 5) else 0)
                out.append(Event(beat, 0.5, key, True, level, ring=lifted(piece, beat, key) - beat - 0.5))
    return out


def lifted(piece, beat, key):
    """The beat on which the hand has to let go of a note: at the next chord that does not hold the same one."""
    until = piece.chord_span(beat)[1]
    while until < piece.bars * BEATS:
        name, then = piece.chord_span(until)
        if key not in [midi(CHORDS[name][1])] + [midi(n) for n in CHORDS[name][3].split()]:
            break
        until = then
    return until


def bass_line(piece, start, bars, style):
    """The upright bass. `style` has a letter for each bar: h holds, w steps to the next root on the third beat, f plays the fifth there."""
    out = []
    for bar in range(bars):
        at = start + bar * BEATS
        root = midi(CHORDS[piece.chord_at(at)][2])
        kind = style[bar]
        if kind == "h":
            out.append(Event(at, 3, root, True, 0.62))
            continue
        out.append(Event(at, 2, root, True, 0.66))
        if kind == "f":
            fifth = root + 7 if root + 7 <= midi("D3") and root < midi("G2") else root - 5
            out.append(Event(at + 2, 1, fifth, True, 0.48))
        else:
            goal = midi(CHORDS[piece.chord_at((at + BEATS) % (piece.bars * BEATS))][2])
            out.append(Event(at + 2, 1, approach(root, goal, piece.chord_at(at + 2)), True, 0.50))
    return out


def approach(root, goal, chord):
    """The note on the third beat that leads into the next root: a step away when the way is long, a chord note when it is short."""
    chord_tones = tones(chord)
    scale = {midi(n + "4") % 12 for n in ("G", "A", "B", "C", "D", "E", "F#")} | chord_tones
    if {"F", "Eb"} & set(CHORDS[chord][0].split()):
        scale -= {midi("F#4") % 12}
    side = 1 if root > goal else -1
    if abs(root - goal) > 2:
        for gap in (1, 2):
            if (goal + side * gap) % 12 in scale:
                return goal + side * gap
    near = [k for k in range(BASS[0], midi("D3") + 1) if k % 12 in chord_tones and k % 12 not in (root % 12, goal % 12) and abs(k - root) <= 7]
    return min(near, key=lambda k: (abs(k - goal) + 0.5 * abs(k - root), k)) if near else root


def left_hand(piece, start, bars, rolls=()):
    """Piano: root, then the open notes above it, one to a beat. In the bars named in `rolls` all three are spread at once."""
    out = []
    for bar in range(bars):
        at = start + bar * BEATS
        for beat in range(BEATS):
            keys = [midi(n) for n in CHORDS[piece.chord_at(at + beat)][4].split()]
            if bar in rolls:
                if beat == 0:
                    out += [Event(at + 0.09 * i, 3 - 0.09 * i, k, True, 0.40 - 0.03 * i) for i, k in enumerate(keys)]
                elif piece.chord_at(at + beat) != piece.chord_at(at + beat - 1):
                    out += [Event(at + beat, BEATS - beat, k, True, 0.30) for k in keys[1:]]
                continue
            out.append(Event(at + beat, BEATS - beat, keys[beat], True, (0.42, 0.31, 0.29)[beat]))
    return out


def comping(piece, start, bars, skip=()):
    """Piano behind the band: two quiet notes together on the second beat, one on the third."""
    out = []
    for bar in range(bars):
        if bar in skip:
            continue
        at = start + bar * BEATS
        two = [midi(n) for n in CHORDS[piece.chord_at(at + 1)][3].split()][-2:]
        three = [midi(n) for n in CHORDS[piece.chord_at(at + 2)][3].split()][-2:]
        out += [Event(at + 1, 0.9, k, True, 0.30) for k in sorted(set(two))]
        out += [Event(at + 2, 0.9, k, True, 0.24) for k in sorted(set(three))]
    return out


def brushes(start, bars, level=1.0):
    """(beat, kind, strength): a circle on the first beat, light taps on the second and third."""
    out = []
    for bar in range(bars):
        at = start + bar * BEATS
        out += [(at, "sweep", 0.55 * level), (at + 1, "tap", 0.62 * level), (at + 2, "tap", (0.45 if bar % 2 else 0.52) * level)]
        if bar % 4 == 3:
            out.append((at + 2.5, "tap", 0.24 * level))
    return out


def second(piece, name):
    return piece.start(name, 1)


def morning():
    """Planning in the barn: two guitars, then a bass and the ghost of a drum. Hopeful, in no hurry."""
    p = Piece("morning", 84, [("intro", 4, "G | Cadd9 | G | D7sus:2 D7"), ("A1", 8, A1_CHORDS), ("A2", 8, A2_CHORDS),
                              ("walk", 4, "G | Em7 | Am7 | G7/B"), ("B", 8, B_CHORDS), ("A2", 8, A2_CHORDS),
                              ("coda", 4, "Cadd9 | Cm | G | D7sus:2 D7")])
    p.add("guitar", picking(p, 0, [ROLL, FALL, ROLL, TURN], strength=0.50))
    p.add("guitar", picking(p, p.start("A1"), A1_HAND))
    p.add("guitar", picking(p, p.start("A2"), A2_HAND, thumb=False))
    p.add("guitar", picking(p, p.start("walk"), [ROLL, OPEN, STEP, ROLL], thumb=False))
    p.add("guitar", picking(p, p.start("B"), B_HAND, thumb=False))
    p.add("guitar", picking(p, second(p, "A2"), A2_HAND, thumb=False))
    p.add("guitar", picking(p, p.start("coda"), [STEP, ROLL, ROLL, TURN]))
    lead = shaped(read("r:3 | r:3 | r 'D4 G4 | A4:2 F#4"), 0.42, 0.52)
    lead += shaped(read(A1, p.start("A1")), 0.50, 0.74)
    lead += shaped(read(A2, p.start("A2")), 0.52, 0.80)
    lead += shaped(read("r:3 | r 'G4:.5 A4:.5 B4 | 'C5:2 E5 | D5:3", p.start("walk")), 0.44, 0.62)
    lead += shaped(read(B, p.start("B")), 0.50, 0.76)
    lead += shaped(read(A2, second(p, "A2")), 0.54, 0.84)
    lead += shaped(read("r 'G4 C5 | 'Eb5:2 C5 | 'B4:2 G4 | A4:3", p.start("coda")), 0.40, 0.58)
    p.add("lead", lead)
    # The last time the second voice joins in on the same guitar, where the hand can reach both.
    under = [e for e in read(A2_SECOND, second(p, "A2")) if e.at % BEATS < 0.01 and e.beats >= 1.5]
    p.add("under", shaped(under, 0.34, 0.46))
    p.add("bass", bass_line(p, p.start("A2"), 8, "hwhwhhwh"))
    p.add("bass", bass_line(p, p.start("walk"), 4, "wwhh"))
    p.add("bass", bass_line(p, p.start("B"), 8, "hwhwhwhw"))
    p.add("bass", bass_line(p, second(p, "A2"), 8, "hwhwhhwh"))
    p.parts["brushes"] = brushes(p.start("walk"), 4, 0.6) + brushes(p.start("B"), 8, 0.8) + brushes(second(p, "A2"), 8, 0.9)
    p.melody = ["lead"]
    p.ends = phrase_ends(p)
    return p


def evening():
    """After the races, by one lamp: the same tune at a walk, on the old piano, with the guitar answering."""
    p = Piece("evening", 66, [("A1", 8, A1_CHORDS), ("A2", 8, A2_CHORDS), ("B", 8, B_CHORDS), ("A2", 8, A2_CHORDS),
                              ("coda", 4, "Cadd9 | Cm | G | D7sus:2 D7")])
    tune = shaped(read(A1, 0), 0.42, 0.62) + shaped(read(A2, p.start("A2")), 0.44, 0.68)
    tune += shaped(read(A2, second(p, "A2")), 0.40, 0.62)
    tune += shaped(read("r 'G4 C5 | 'Eb5:2 C5 | 'B4:2 G4 | A4:2 F#4", p.start("coda")), 0.32, 0.46)
    p.add("piano", tune)
    last = [e for e in read(A2_SECOND, second(p, "A2")) if e.beats >= 1.5]
    p.add("piano under", shaped(last, 0.28, 0.40))
    p.add("piano left", left_hand(p, 0, 8, (3, 7)) + left_hand(p, p.start("A2"), 8, (4, 7)) + left_hand(p, p.start("B"), 8, (1, 3, 5, 7))
          + left_hand(p, second(p, "A2"), 8, (3, 4, 7)) + left_hand(p, p.start("coda"), 4, (1, 3)))
    # The guitar keeps quiet under the tune, takes the middle part, and leaves room again.
    first = ["b . . 3 2 .", "b . . 3 . .", "b . 2 3 2 .", "b . 1 2 3 2", "b . . 3 2 .", "b . . 3 . .", "b . 2 3 2 .", "b . 2 3 3 2"]
    after = ["b . . 3 2 .", "b . . 3 . .", "b . . 3 2 .", "b . 1 2 3 2", "b . 1 2 3 2", "b . 2 3 2 .", "b . . 3 2+3 .", "b . 1 2 3 2"]
    p.add("guitar", picking(p, 0, first, thumb=False, strength=0.30))
    p.add("guitar", picking(p, p.start("A2"), after, thumb=False, strength=0.32))
    p.add("guitar", picking(p, second(p, "A2"), after, thumb=False, strength=0.28))
    p.add("guitar", picking(p, p.start("coda"), ["b . . 3 2 .", "b . 1 2 3 2", "b . 2 3 2 .", "b 1 2 3 3 2"], thumb=False, strength=0.28))
    p.add("lead", shaped(read(B, p.start("B")), 0.48, 0.72))
    p.add("under", shaped([e for e in read(B_SECOND, p.start("B")) if e.beats >= 1.5], 0.32, 0.42))
    p.melody = ["piano", "lead"]
    p.ends = phrase_ends(p)
    return p


def title():
    """The whole band: guitar, bass, brushes and piano, and the tune passed between a clarinet and a soft cornet."""
    p = Piece("title", 80, [("intro", 4, "G | D7/F# | Em7 | D7sus:2 D7"), ("A1", 8, A1_CHORDS), ("A2", 8, A2_CHORDS), ("B", 8, B_CHORDS),
                            ("A1", 8, A1_CHORDS), ("A2", 8, A2_CHORDS), ("coda", 4, "Cadd9 | Cm | G | D7sus:2 D7")])
    p.add("guitar", picking(p, 0, [ROLL, ROLL, OPEN, TURN], strength=0.62))
    p.add("guitar", picking(p, p.start("A1"), A1_HAND))
    for at, hand in ((p.start("A2"), A2_HAND), (p.start("B"), B_HAND), (second(p, "A1"), A1_HAND), (second(p, "A2"), A2_HAND)):
        p.add("guitar", picking(p, at, hand, thumb=False))
    p.add("guitar", picking(p, p.start("coda"), [STEP, ROLL, ROLL, TURN], thumb=False))
    p.add("bass", bass_line(p, p.start("A2"), 8, "hwhwhhwh") + bass_line(p, p.start("B"), 8, "fwfwfwhw")
          + bass_line(p, second(p, "A1"), 8, "fhfhfwhw") + bass_line(p, second(p, "A2"), 8, "fhfwhhwf")
          + bass_line(p, p.start("coda"), 4, "hhhw"))
    p.parts["brushes"] = brushes(p.start("A2"), 8, 0.75) + brushes(p.start("B"), 8) + brushes(second(p, "A1"), 8) + brushes(second(p, "A2"), 8) \
        + brushes(p.start("coda"), 3, 0.7)
    # The tune: clarinet, then the cornet for the middle, then the cornet over the clarinet's low register, then both.
    p.add("clarinet", shaped(read(A1, p.start("A1")), 0.52, 0.80) + shaped(read(A2, p.start("A2")), 0.55, 0.88))
    p.add("cornet", shaped(read(B, p.start("B")), 0.48, 0.72) + shaped(read(A1, second(p, "A1")), 0.50, 0.76))
    p.add("clarinet low", shaped(read(B_SECOND, p.start("B")), 0.40, 0.52) + shaped(read(A1_TENOR, second(p, "A1")), 0.46, 0.60))
    p.add("clarinet", shaped(read(A2, second(p, "A2")), 0.60, 0.92))
    p.add("cornet low", shaped(read(A2_SECOND, second(p, "A2")), 0.32, 0.46))
    p.add("clarinet", shaped(read("r 'G4 C5 | 'Eb5:2 C5 | 'B4:2 G4 | A4:3", p.start("coda")), 0.42, 0.58))
    # The piano sets the scene with the call an octave up, answers at the ends of phrases, and keeps time softly in between.
    p.add("piano", shaped(read("r:3 | r:3 | 'D5 G5 B5 | A5:3"), 0.44, 0.56))
    p.add("piano", comping(p, p.start("A2"), 8, (7,)) + comping(p, p.start("B"), 8, (5,)) + comping(p, second(p, "A1"), 8, (3, 7))
          + comping(p, second(p, "A2"), 8, (4, 7)))
    p.add("piano fill", shaped(read("r D5:.5 G5:.5 B5", p.start("A2") + 21), 0.34, 0.42) + shaped(read("r C5:.5 E5:.5 G5", p.start("B") + 15), 0.32, 0.40)
          + shaped(read("r F#5:.5 A5:.5 D6", second(p, "A1") + 9), 0.30, 0.38) + shaped(read("r D5:.5 G5:.5 B5", second(p, "A2") + 21), 0.32, 0.40))
    p.melody = ["clarinet", "cornet"]
    p.ends = phrase_ends(p)
    return p


def phrase_ends(p):
    """Four-bar phrases everywhere: the beat of the last bar of each."""
    out, at = [], 0
    for _, bars, _ in p.sections:
        out += [at + b * BEATS + PHRASE - BEATS for b in range(0, bars, 4)]
        at += bars * BEATS
    return out


PIECES = {"morning": morning, "evening": evening, "title": title}


# ----------------------------------------------------------------------------------------------------------- playing it

def timing(piece, give=0.045):
    """When each beat falls, in seconds. The end of every phrase takes a little longer, the bars inside it make it up."""
    beats = piece.bars * BEATS
    long = np.ones(beats)
    for end in piece.ends:
        last_of_section = any(abs(end + BEATS - s) < 0.1 for s in np.cumsum([b * BEATS for _, b, _ in piece.sections]))
        weight = 1.0 if last_of_section else 0.45
        for i, share in enumerate((0.2, 0.5, 1.0)):
            long[int(end) + i] += give * weight * share
        for i in range(3, 7):
            if end - i >= 0:
                long[int(end) - i] -= give * weight * 0.16
    long *= piece.seconds / long.sum()
    return np.concatenate([[0], np.cumsum(long)])


def seconds_at(grid, beat):
    return float(np.interp(beat, np.arange(len(grid)), grid))


def perform(piece, r):
    """Turns the score into notes in seconds, with the small unevenness of people playing together."""
    grid = timing(piece)
    late = {"guitar": 0.0, "bass": 0.003, "piano left": 0.004, "piano": 0.008, "lead": 0.010, "clarinet": 0.012, "cornet": 0.012}
    played = {}
    for part, events in piece.parts.items():
        if part == "brushes":
            played[part] = [(seconds_at(grid, at) + r.normal(0.004, 0.006), kind, s * np.exp(r.normal(0, 0.10)),
                             60 / piece.bpm) for at, kind, s in events]
            continue
        notes = []
        family = part.split()[0]
        wind = family in ("clarinet", "cornet")
        ordered = sorted(events, key=lambda e: (e.at, e.key))
        for i, e in enumerate(ordered):
            start = seconds_at(grid, e.at) + late.get(part, late.get(family, 0.0)) + float(np.clip(r.normal(0, 0.007 if not wind else 0.009), -0.02, 0.02))
            end = seconds_at(grid, e.at + e.beats + e.ring)
            strength = float(np.clip(e.strength * np.exp(r.normal(0, 0.055)), 0.05, 1))
            string = -1
            if part == "guitar":
                string = finger(piece, e)
            elif part in ("lead", "under"):
                string = lead_string(e, ordered if part == "under" else None, piece)
            elif part == "bass":
                string = on_bass(e.key)
            follows = i + 1 < len(ordered) and abs(ordered[i + 1].at - e.at - e.beats) < 0.01
            slur = wind and not e.fresh and i > 0
            if wind and (not follows or ordered[i + 1].fresh):
                breath = any(abs(e.at + e.beats - last - BEATS) < 0.01 for last in piece.ends)
                end -= 0.20 if breath and follows else 0.035     # air at the end of a phrase, elsewhere only the tongue
            if family == "piano":
                end = pedal(piece, grid, ordered, i)
            notes.append(Note(max(0.0, start), e.key, max(0.08, end - start), strength, string, slur))
        played[part] = notes
    return played


def pedal(piece, grid, line, i):
    """When a piano note ends, in seconds. The pedal is changed just after each new bar or chord, so that nothing falls silent
    in between; a tune note is let go sooner when the next one is its neighbour and the two would blur."""
    e = line[i]
    until = min((e.at // BEATS + 1) * BEATS, piece.chord_span(e.at)[1])
    if e.at + e.beats > until:                      # held by the finger through the change
        until = e.at + e.beats
    near = [o.at for o in line[i + 1:] if e.at < o.at < until - 0.01 and abs(o.key - e.key) <= 2]
    if near or e.beats < 1:
        return seconds_at(grid, max(e.at + e.beats, near[0]) if near else e.at + e.beats) + 0.04
    return seconds_at(grid, until) + 0.09


def finger(piece, e):
    """The string of an accompanying note: thumb and fingers keep to the strings of the chord they hold."""
    chord = CHORDS[piece.chord_at(e.at)]
    shape = hold(chord)
    if e.key in shape:
        return shape[e.key]
    return on_guitar(int(e.key))


def hold(chord):
    """Which string each note of a chord is on. Strings go up with the notes, and no string has two."""
    keys = sorted({midi(chord[1])} | {midi(n) for n in chord[3].split()})
    best = None

    def place(i, string, used):
        nonlocal best
        if i == len(keys):
            frets = [k - GUITAR[s] for k, s in zip(keys, used) if k > GUITAR[s]]
            reach = max(frets) - min(frets) if frets else 0
            cost = reach * 3 + (max(frets) if frets else 0)
            if reach <= 3 and (best is None or cost < best[0]):
                best = (cost, dict(zip(keys, used)))
            return
        for s in range(string, 6):
            if 0 <= keys[i] - GUITAR[s] <= 5:
                place(i + 1, s + 1, used + [s])

    place(0, 0, [])
    if best is None:
        raise ValueError(f"nobody can hold {chord}")
    return best[1]


def lead_string(e, under, piece):
    """The tune lies on the two thin strings; a second voice takes the string below."""
    key = int(e.key)
    if under is not None:
        return on_guitar(key, highest=True) if key < GUITAR[4] else (4 if key - GUITAR[4] <= 14 and key < 72 else 3)
    if key < GUITAR[5]:
        return on_guitar(key, highest=True)
    return 5


# ------------------------------------------------------------------------------------------------------------ reviewing

LETTERS = ["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"]


def name_of(key):
    return f"{LETTERS[int(key) % 12]}{int(key) // 12 - 1}"


def sounding(events, beat):
    for e in events:
        if e.at - 1e-6 <= beat < e.at + e.beats - 1e-6:
            return e
    return None


def tune_of(p):
    """The melody of a piece, whoever carries it."""
    return sorted((e for part in p.melody for e in p.parts[part]), key=lambda e: e.at)


def faults(p):
    return check_melody(p, tune_of(p)) + check_outer(p, tune_of(p)) + check_crossing(p, tune_of(p)) + check_bottom(p) + check_hands(p)


def review():
    """Prints the three scores bar by bar and lists every broken rule. Gives the number of faults."""
    count = 0
    for make in PIECES.values():
        p = make()
        print(f"\n{p.name}: {p.bars} bars, {p.bpm} to the minute, {p.seconds:.1f} s")
        print_score(p, tune_of(p))
        grid, at = timing(p), np.cumsum([0] + [bars * BEATS for _, bars, _ in p.sections[:-1]])
        print("  sections at", ", ".join(f"{grid[beat]:.2f}" for beat in at), "s (Sound.cs starts a piece at one of these)")
        wrong = faults(p)
        print(f"{p.name}: " + ("every rule kept" if not wrong else f"{len(wrong)} broken"))
        for w in wrong:
            print("   <<<", w)
        count += len(wrong)
    return count


def self_test():
    """Writes one mistake at a time into a good score; the rules have to find each of them."""
    def at(line, beat):
        return next(e for e in line if abs(e.at - beat) < 0.01)

    def spoil(kind):
        p = title()
        horn, low, bass = p.parts["clarinet"], p.parts["cornet low"], p.parts["bass"]
        if kind == "a wrong note on a strong beat":
            at(horn, p.start("A1") + 6).key += 1
        if kind == "a phrase that ends outside its chord":
            at(horn, p.start("A2") + 21).key = midi("A4")
        if kind == "parallel octaves with the bass":          # the bass goes G, F sharp, E under this
            start = p.start("A2")
            at(horn, start + 2).key, at(horn, start + 3).key = midi("G4"), midi("F#4")
            at(bass, start).beats = 3
        if kind == "a second voice above the tune":
            at(low, second(p, "A2")).key = midi("E5")
        if kind == "two low notes at once":
            p.add("piano left", [Event(p.start("A2"), 3, midi("A2"))])
        if kind == "a note the horn does not have":
            at(low, second(p, "A2")).key = midi("D3")
        return p

    failed = 0
    for kind, word in (("a wrong note on a strong beat", "not belong"), ("a phrase that ends outside its chord", "phrase ends"),
                       ("parallel octaves with the bass", "octaves"), ("a second voice above the tune", "above the tune"),
                       ("two low notes at once", "below 120"), ("a note the horn does not have", "cannot play")):
        found = [w for w in faults(spoil(kind)) if word in w]
        print(f"{'noticed' if found else 'MISSED '} {kind}: {'; '.join(found[:1])}")
        failed += not found
    return failed


def print_score(p, tune):
    at, names = 0, []
    for name, bars, _ in p.sections:
        names += [(name, b) for b in range(bars)]
    low = p.parts.get("bass", []) + [e for e in p.parts.get("piano left", []) if e.at % BEATS < 0.01]
    for bar, (name, inside) in enumerate(names):
        at = bar * BEATS
        chords = " ".join(c for a, _, c in p.chords if at <= a < at + BEATS)
        line = " ".join(f"{name_of(e.key)}:{e.beats:g}" for e in tune if at <= e.at < at + BEATS)
        others = {part: " ".join(f"{name_of(e.key)}:{e.beats:g}" for e in p.parts[part] if at <= e.at < at + BEATS)
                  for part in ("under", "piano under", "clarinet low", "cornet low") if part in p.parts}
        extra = "  ".join(f"[{part}] {text}" for part, text in others.items() if text)
        deep = " ".join(f"{name_of(e.key)}:{e.beats:g}" for e in sorted(low, key=lambda e: e.at) if at <= e.at < at + BEATS)
        thumb = "" if deep else " ".join(name_of(e.key) for e in p.parts.get("guitar", []) if abs(e.at - at) < 0.01 and e.key < 55)
        print(f"  {bar + 1:3} {name if inside == 0 else '':6} {chords:12} {line:30} bass {deep or '(' + thumb + ')':18} {extra}")


def check_melody(p, tune):
    """Strong beats and phrase ends sit in the harmony; anything else is passed through or leaned on by step."""
    wrong = []
    for i, e in enumerate(tune):
        chord = p.chord_at(e.at)
        inside = int(e.key) % 12 in tones(chord)
        bar = int(e.at // BEATS) + 1
        if not inside:
            before = tune[i - 1].key if i else e.key
            after = tune[i + 1].key if i + 1 < len(tune) else e.key
            stepped = abs(after - e.key) <= 2 and (abs(e.key - before) <= 2 or e.at % BEATS < 0.01)
            if not stepped or e.beats > 1:
                wrong.append(f"bar {bar}: {name_of(e.key)} does not belong to {chord} and is not led by step")
        if i and abs(e.key - tune[i - 1].key) > 12:
            wrong.append(f"bar {bar}: a leap of {abs(e.key - tune[i - 1].key)} semitones")
    for end in p.ends:
        last = [e for e in tune if end <= e.at < end + BEATS]
        if not last:
            continue
        final = last[-1]
        if int(final.key) % 12 not in tones(p.chord_at(final.at + final.beats - 0.01)):
            wrong.append(f"bar {int(end // BEATS) + 1}: the phrase ends on {name_of(final.key)}, outside {p.chord_at(final.at)}")
    return wrong


def lowest(p, beat):
    """The real bass at a beat: the lowest thing sounding."""
    keys = []
    for part in ("bass", "piano left", "guitar"):
        for e in p.parts.get(part, []):
            if e.at - 1e-6 <= beat < e.at + e.beats + e.ring - 1e-6:
                keys.append(e.key)
    return min(keys) if keys else None


def check_outer(p, tune):
    """Melody and bass, and the added voices against both: no two fifths or octaves in a row in the same direction."""
    wrong = []
    lines = [("tune", tune)] + [(part, sorted(p.parts[part], key=lambda e: e.at)) for part in ("clarinet low", "cornet low") if part in p.parts]
    beats = np.arange(0, p.bars * BEATS)
    pairs = [("tune", tune, "bass", None)] + [(n, l, "bass", None) for n, l in lines[1:]] + [(n, l, "tune", tune) for n, l in lines[1:]]
    for name, line, other, against in pairs:
        old = None
        for beat in beats:
            high = sounding(line, beat)
            low = (sounding(against, beat).key if sounding(against, beat) else None) if against is not None else lowest(p, beat)
            if high is None or low is None:
                old = None
                continue
            now = (int(high.key), int(low))
            if old and now[0] != old[0] and now[1] != old[1]:
                same_way = (now[0] - old[0]) * (now[1] - old[1]) > 0
                gap, last = abs(now[0] - now[1]) % 12, abs(old[0] - old[1]) % 12
                if same_way and gap == last and gap in (0, 7):
                    wrong.append(f"bar {beat // BEATS + 1} beat {beat % BEATS + 1}: {name} and {other} move in parallel "
                                 f"{'octaves' if gap == 0 else 'fifths'} ({name_of(old[1])}/{name_of(old[0])} to {name_of(now[1])}/{name_of(now[0])})")
            old = now
    return wrong


def check_crossing(p, tune):
    """Nothing in the accompaniment sounds above the tune, and nothing at all below the bass."""
    wrong = []
    for part, events in p.parts.items():
        if part in p.melody or part in ("brushes", "bass", "piano fill"):
            continue
        for e in events:
            above = sounding(tune, e.at)
            if above is not None and e.key > above.key:
                wrong.append(f"bar {int(e.at // BEATS) + 1}: {part} plays {name_of(e.key)} above the tune's {name_of(above.key)}")
            under = sounding(p.parts.get("bass", []), e.at)
            if under is not None and e.key < under.key:
                wrong.append(f"bar {int(e.at // BEATS) + 1}: {part} plays {name_of(e.key)} below the bass")
    for e in p.parts.get("bass", []):
        if abs(e.at % BEATS) < 0.01 and int(e.key) % 12 != midi(CHORDS[p.chord_at(e.at)][2]) % 12:
            wrong.append(f"bar {int(e.at // BEATS) + 1}: the bass misses the root it should give")
        if int(e.key) % 12 not in tones(p.chord_at(e.at)) and e.at % BEATS < 1.99:
            wrong.append(f"bar {int(e.at // BEATS) + 1}: the bass plays {name_of(e.key)} outside {p.chord_at(e.at)}")
    return wrong


def check_bottom(p):
    """Below 120 Hz there is only ever one note: two would beat and turn to mud."""
    wrong = []
    low = [(e.at, e.at + e.beats, e.key, part) for part, events in p.parts.items() if part != "brushes" for e in events if pitch(e.key) < 120]
    low.sort()
    for i, (a, b, key, part) in enumerate(low):
        for a2, b2, key2, part2 in low[i + 1:]:
            if a2 >= b - 0.05:
                break
            if key2 != key:
                wrong.append(f"bar {int(a2 // BEATS) + 1}: {part} {name_of(key)} and {part2} {name_of(key2)} together below 120 Hz")
    return wrong


def check_hands(p):
    """Every guitar chord can be held by a hand, and every instrument stays in its range."""
    wrong = []
    for _, _, chord in p.chords:
        try:
            hold(CHORDS[chord])
        except ValueError as error:
            wrong.append(str(error))
    ranges = {"bass": ("E1", "D3"), "clarinet": ("E3", "C6"), "cornet": ("F#3", "A5"), "lead": ("E3", "G5"), "piano": ("A0", "C7")}
    for part, events in p.parts.items():
        limits = ranges.get(part.split()[0])
        if limits:
            for e in events:
                if not midi(limits[0]) <= e.key <= midi(limits[1]):
                    wrong.append(f"bar {int(e.at // BEATS) + 1}: {part} cannot play {name_of(e.key)}")
    return wrong
