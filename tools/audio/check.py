"""Measures every sound file and says plainly what is wrong with it.

    python tools/audio/check.py               all files, one line each; exit code 1 when anything fails
    python tools/audio/check.py hooves_dirt   only these
    python tools/audio/check.py --self-test   spoils good sounds and scores on purpose and makes sure every check notices
    python tools/audio/check.py --score       prints the music as notes and checks it by the rules in tune.py

The columns: length; peak; loudness (effects: loudest eighth of a second, loops and music: the whole) and how far that is
from its group's target; share of the energy above 6 kHz; centre of the spectrum; dead time before the sound; the worst
click (how far one sample sticks out of its surroundings); for loops the step over the join against the steps inside, and how
unusual the change of spectrum over the join is among all moments of the file, or for music among all its bar lines (50 % is
an ordinary moment).
"""
import argparse
import os
import sys

import numpy as np
from scipy import signal

import kit
import tune
from kit import SR

PEAK = -1.0             # dBFS
OFFSET = 0.002
DEAD = 0.015            # seconds before a short effect must be heard
CLICK = 6.5
CLICK_ROUGH = 22.0      # for sounds made of tiny breaks: paper, grit, drops
ROUGH = {"page", "stamp", "hoof_step", "hoof_dirt", "hoof_turf", "rain"}
STEP = 1.0              # the step over the join, against the 99.9th percentile of the steps inside
UNUSUAL = 99.3          # per cent
HARSH = {"effect": 0.12, "ambience": 0.10, "music": 0.02}
# Things that are bright by nature: paper, coins, a crowd's whistles, rain on a roof.
HARSH_OWN = {"page": 0.20, "draw": 0.20, "spend": 0.20, "coins": 0.30, "rain": 0.20, "shutter": 0.20, "gate_bell": 0.15}
MEGABYTES = 12.0


def mono_of(x):
    return x.mean(axis=1) if x.ndim == 2 else x


def spectrum(x):
    f, p = signal.welch(mono_of(x), SR, nperseg=min(len(x), 4096))
    return f, p


def share_above(x, hz):
    f, p = spectrum(x)
    return float(p[f >= hz].sum() / max(p.sum(), 1e-30))


def centre(x):
    f, p = spectrum(x)
    return float((f * p).sum() / max(p.sum(), 1e-30))


def dead_time(x):
    m = np.abs(mono_of(x))
    return float(np.argmax(m > m.max() * kit.db(-46)) / SR)


def flat_tops(x):
    """Longest run of samples stuck at the same extreme value: what clipping leaves behind."""
    worst = 0
    for side in np.atleast_2d(x.T):
        top = np.abs(side).max()
        if top < 0.3:
            continue
        run = np.abs(side) > top - 2e-5
        edges = np.flatnonzero(np.diff(np.concatenate([[0], run.astype(int), [0]])))
        worst = max(worst, int((edges[1::2] - edges[::2]).max()))
    return worst


def worst_click(x, loop):
    """How far a single bend in the waveform sticks out of the bends within a millisecond of it.

    A sound that starts, however sharply, bends many times in that millisecond; a fault in the file bends once.
    """
    worst, when = 0.0, 0.0
    for side in np.atleast_2d(x.T):
        if loop:
            side = np.concatenate([side[-200:], side, side[:200]])
        bend = np.abs(np.diff(side, 2))
        near, own = 44, 3
        total = np.concatenate([[0], np.cumsum(bend ** 2)])
        n = len(bend)
        i = np.arange(near, n - near)
        around = (total[i + near + 1] - total[i - near]) - (total[i + own + 1] - total[i - own])
        around = np.sqrt(np.maximum(around, 0) / (2 * (near - own)))
        score = bend[i] / (around + 0.0006)
        j = int(np.argmax(score))
        if score[j] > worst:
            worst, when = float(score[j]), (i[j] - (200 if loop else 0)) / SR
    return worst, when


def bar_lines(name):
    """Where the bars of a piece of music begin. Its join is a bar line too, so it is compared with these."""
    piece = tune.PIECES[name]()
    return (tune.timing(piece)[tune.BEATS:-1:tune.BEATS] * SR).astype(int)


def join(x, places=None):
    """(step over the join against the big steps inside, percentile of the change of spectrum over the join, and its size)"""
    m = np.atleast_2d(x.T)
    step = max(abs(s[0] - s[-1]) / max(1e-9, np.percentile(np.abs(np.diff(s)), 99.9)) for s in m)
    y = mono_of(x)
    size = 4096
    window = np.hanning(size)
    f = np.fft.rfftfreq(size, 1 / SR)
    edges = 60 * 2 ** (np.arange(0, 25) / 3)
    wrapped = np.concatenate([y, y[:2 * size]])

    def bands(at):
        p = np.abs(np.fft.rfft(wrapped[at:at + size] * window)) ** 2
        return np.array([10 * np.log10(p[(f >= a) & (f < b)].sum() + 1e-9) for a, b in zip(edges[:-1], edges[1:])])

    def change(at):          # the spectrum just before a moment against the one just after it
        return np.sqrt(np.mean((bands((at - size) % len(y)) - bands(at % len(y))) ** 2))

    if places is None:
        places = np.linspace(size, len(y) - size, 400).astype(int)
    inside = np.array([change(p) for p in places])
    here = change(0)
    return float(step), float((inside < here).mean() * 100), here / np.median(inside)


def judge(x, entry):
    """Numbers and complaints for one sound."""
    wrong, note = [], {}
    note["peak"] = kit.peak_db(x)
    if not np.isfinite(x).all():
        return note, ["not a number"]
    if note["peak"] > PEAK:
        wrong.append(f"peak {note['peak']:.1f} dBFS")
    run = flat_tops(x)
    if run >= 4:
        wrong.append(f"clipped: {run} samples stuck at the top")
    offset = float(np.abs(np.atleast_1d(x.mean(axis=0))).max())
    if offset > OFFSET:
        wrong.append(f"offset {offset:.4f}")
    note["loud"] = kit.measure(x, entry.group, entry.loop)
    note["off"] = note["loud"] - kit.TARGET[entry.group]
    if abs(note["off"]) > kit.BAND:
        wrong.append(f"loudness {note['off']:+.1f} LU from its group")
    note["high"] = share_above(x, 6000)
    if note["high"] > HARSH_OWN.get(entry.name, HARSH[entry.group]):
        wrong.append(f"harsh: {note['high'] * 100:.0f} % above 6 kHz")
    note["centre"] = centre(x)
    note["dead"] = 0.0 if entry.loop else dead_time(x)
    if note["dead"] > DEAD:
        wrong.append(f"{note['dead'] * 1000:.0f} ms of silence first")
    note["click"], when = worst_click(x, entry.loop)
    if note["click"] > (CLICK_ROUGH if entry.name in ROUGH else CLICK):
        wrong.append(f"click at {when:.3f} s ({note['click']:.0f})")
    if entry.loop:
        note["step"], note["rank"], note["ratio"] = join(x, bar_lines(entry.name) if entry.group == "music" else None)
        if note["step"] > STEP:
            wrong.append(f"step of {note['step']:.1f} over the join")
        if note["rank"] > UNUSUAL and note["ratio"] > 1.5:
            wrong.append(f"the spectrum jumps over the join ({note['rank']:.1f} %)")
    else:
        ends = max(np.abs(np.atleast_1d(x[0])).max(), np.abs(np.atleast_1d(x[-1])).max())
        if ends > 0.004:
            wrong.append(f"starts or ends away from zero ({ends:.3f})")
    return note, wrong


def self_test():
    """Each check has to notice the fault it is there for, and to leave the healthy sound alone."""
    r = np.random.default_rng(5)
    n = SR * 6
    healthy = kit.noise(n, r, [(60, -10), (300, 0), (2000, -10), (6000, -30), (14000, -60)])
    healthy *= 1 + 0.2 * kit.drift(n, 0.5, r, loop=True)
    loop = kit.Sound("healthy", None, "ambience", True, 1, 5, 0)
    once = kit.Sound("healthy", None, "effect", False, 1, 5, 0)
    loop_x = kit.finish(healthy, loop)
    tap = kit.finish(kit.strike([300, 710, 1300], [0.2, 0.1, 0.05], [1, 0.6, 0.3], 0.4, 0.002), once)

    def spoil(kind):
        x = (tap if kind in ("late", "offset", "ends", "click in a tap") else loop_x).copy()
        if kind == "peak":
            x = x / np.abs(x).max() * 0.97
        if kind == "clipping":
            x = np.clip(x * kit.db(20), -0.8, 0.8)
        if kind == "offset":
            x = x + 0.01
        if kind == "late":
            x = np.concatenate([np.zeros(kit.samples(0.03)), x])
        if kind == "ends":
            x = x[:kit.samples(0.02)]
        if kind == "loudness":
            x = x * kit.db(-6)
        if kind == "harsh":
            hiss = kit.noise(n, r, [(5000, -60), (8000, 0)])
            x = x + hiss * np.sqrt(np.mean(x ** 2)) * 0.8
        if kind in ("click", "click in a tap"):
            at = len(x) // 2 if kind == "click" else kit.samples(0.05)
            x[at:] += 0.02 * np.exp(-np.arange(len(x) - at) / 2000)
        if kind == "cut":                      # a loop cut out of a longer recording
            x = loop_x[:int(n * 0.61)]
            x = x * np.linspace(1, 0.5, len(x))
        if kind == "colour":                   # the end sounds different from the start
            dull = kit.passband(loop_x, None, 250, 4)
            mix = np.linspace(0, 1, n) ** 2
            x = loop_x * (1 - mix) + dull * mix
        return x

    failed = 0
    for sound_, entry in ((loop_x, loop), (tap, once)):
        wrong = judge(sound_, entry)[1]
        print(f"healthy {'loop' if entry.loop else 'tap '}: {'nothing found' if not wrong else wrong}")
        failed += bool(wrong)
    for kind, word, entry in (("peak", "peak", loop), ("clipping", "clipped", loop), ("offset", "offset", once), ("late", "silence", once),
                              ("ends", "zero", once), ("loudness", "loudness", loop), ("harsh", "harsh", loop), ("click", "click", loop),
                              ("click in a tap", "click", once), ("cut", "join", loop), ("colour", "join", loop)):
        wrong = judge(spoil(kind), entry)[1]
        found = any(word in w for w in wrong)
        print(f"{'noticed' if found else 'MISSED '} {kind}: {'; '.join(wrong)}")
        failed += not found
    return failed


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("names", nargs="*")
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--score", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        return 1 if self_test() + tune.self_test() else 0
    if args.score:
        return 1 if tune.review() else 0
    import build  # noqa: F401  (registers every sound)
    names = args.names or list(kit.SOUNDS)
    print(f"{'file':20}{'length':>8}{'peak':>7}{'LUFS':>7}{'off':>6}{'>6 kHz':>8}{'centre':>8}{'dead':>7}{'click':>7}  join")
    failed, size, files = 0, 0, 0
    for name in names:
        entry = kit.SOUNDS[name]
        for file in entry.files():
            path = kit.find(file)
            if path is None:
                print(f"{file:20} MISSING")
                failed += 1
                continue
            files += 1
            size += os.path.getsize(path)
            x = kit.load(path)
            note, wrong = judge(x, entry)
            stereo = "" if x.ndim == 1 else " st"
            seam = f"step {note['step']:.2f}, change {note['rank']:.0f} %" if entry.loop else "-"
            print(f"{file:20}{len(x) / SR:7.2f}s{note['peak']:7.1f}{note['loud']:7.1f}{note['off']:+6.1f}{note['high'] * 100:7.1f}%"
                  f"{note['centre']:8.0f}{note['dead'] * 1000:5.0f}ms{note['click']:7.1f}  {seam}{stereo}"
                  + (f"   <<< FAIL: {'; '.join(wrong)}" if wrong else ""), flush=True)
            failed += bool(wrong)
    print(f"{files} files, {size / 1048576:.2f} MB", end="")
    if not args.names and size / 1048576 > MEGABYTES:
        print(f"   <<< FAIL: over {MEGABYTES:.0f} MB", end="")
        failed += 1
    print(f"\n{'ALL GOOD' if not failed else f'{failed} FAILED'}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
