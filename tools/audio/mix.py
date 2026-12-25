"""Measures the game as it would be heard: the recordings that scenes/dev/sound_check.tscn writes down.

    godot --headless --audio-driver Dummy --path . res://scenes/dev/sound_check.tscn -- --save=FOLDER
    python tools/audio/mix.py FOLDER

Says for every effect how far it stands out of the music and ambience behind it, how the race rises and falls, whether anything
gets past the limiter, and whether the engine joins the loops exactly and leaves the attack of short sounds alone.
"""
import os
import sys

import numpy as np
from scipy import signal

import kit
from kit import SR, THIRDS

CLEAR = 6.0       # dB by which a sound has to top what is behind it, in at least three neighbouring bands of hearing


def read(folder, name):
    x = np.fromfile(os.path.join(folder, name + ".f32"), "<f4").reshape(-1, 2).astype(float)
    marks = []
    with open(os.path.join(folder, name + ".txt"), encoding="utf-8") as f:
        for row in f:
            at, what = row.split()
            marks.append((int(at), what))
    return x, marks


def bands(x):
    """Third-octave levels in frames of 46 ms, with the ear's weighting: rows are bands."""
    f, _, z = signal.stft(x.mean(axis=1), SR, nperseg=2048, noverlap=1536)
    p = np.abs(z) ** 2
    edge = 2 ** (1 / 6)
    out = [p[(f >= c / edge) & (f < c * edge)].sum(axis=0) + 1e-13 for c in THIRDS[3:]]
    return 10 * np.log10(np.array(out))


def stands_out(before, after):
    """By how much a sound tops its background: the third best band at its best moment."""
    behind = np.percentile(bands(before), 80, axis=1)[:, None]
    above = bands(after) - behind
    return float(np.sort(above, axis=0)[-3].max())


def scene(folder, name):
    x, marks = read(folder, name)
    print(f"\n{name}: {len(x) / SR:.0f} s, {kit.loudness(x):.1f} LUFS as a whole, peak {kit.peak_db(x):.1f} dBFS")
    failed = 0
    if kit.peak_db(x) > -0.9:
        print("   <<< FAIL: louder than the limiter allows")
        failed += 1
    return x, marks, failed


def barn(folder):
    x, marks, failed = scene(folder, "barn")
    print(f"   music and birds alone: {kit.loudness(x[:marks[0][0]]):.1f} LUFS")
    for i, (at, what) in enumerate(marks):
        before, after = x[at - int(1.0 * SR):at], x[at:at + int(1.6 * SR)]
        out = stands_out(before, after)
        faint = out < CLEAR
        failed += faint
        print(f"   {what:12} {kit.loudest(after):6.1f} LUFS at its loudest, {kit.loudest(after) - kit.loudness(before):+5.1f} LU on what was there, "
              f"tops it by {out:4.1f} dB" + ("   <<< FAIL: drowned" if faint else ""))
    return failed


def race(folder):
    x, marks, failed = scene(folder, "race")
    for at, what in marks:
        print(f"   {at / SR:5.1f} s {what}")
    step = 2 * SR
    print("   every 2 s:", " ".join(f"{kit.loudness(x[i:i + step]):.0f}" for i in range(0, len(x) - step, step)))
    return failed


def engine(folder):
    """Compares what the engine made of a file with the file."""
    failed = 0
    print("\nthe engine against the files")
    for name in ("morning", "barn", "hooves_dirt", "click", "gate_bell"):
        x, _ = read(folder, "engine_" + name)
        heard = x.mean(axis=1)
        own = kit.load(kit.find(name))
        own = own.mean(axis=1) if own.ndim == 2 else own
        once = name in ("click", "gate_bell")
        want = own if once else np.concatenate([own[-int(0.9 * SR):], own[:int(1.6 * SR)]])
        want = np.concatenate([want, np.zeros(max(0, 2 * SR - len(want)))]) if once else want
        # Where in the recording the file begins.
        near = signal.correlate(heard, want[:SR // 2], "valid", method="fft")
        shift = int(np.argmax(np.abs(near)))
        n = min(len(want), len(heard) - shift, int(1.6 * SR))
        a, b = heard[shift:shift + n], want[:n]
        gain = float((a * b).sum() / (b * b).sum())
        rest = a / gain - b
        if once:
            first = int(0.012 * SR)
            lost = 10 * np.log10(((a[:first] / gain) ** 2).sum() / (b[:first] ** 2).sum())
            print(f"   {name:12} gain {20 * np.log10(abs(gain)):+.1f} dB, first 12 ms {lost:+.1f} dB, error {20 * np.log10(np.std(rest) / np.std(b)):.0f} dB")
        else:
            seam = int(0.9 * SR)
            around = slice(seam - 2205, seam + 2205)
            error = 20 * np.log10(np.std(rest[around]) / np.std(b[around]))
            bad = error > -30
            failed += bad
            print(f"   {name:12} error across the join {error:.0f} dB" + ("   <<< FAIL: the engine does not join it" if bad else ""))
    return failed


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    folder = sys.argv[1]
    failed = barn(folder) + race(folder) + scene(folder, "everything")[2] + engine(folder)
    print(f"\n{'ALL GOOD' if not failed else f'{failed} FAILED'}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
