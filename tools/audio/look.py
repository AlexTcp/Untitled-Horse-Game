"""Draws sounds, to judge them without ears: waveform above, spectrogram below.

    python tools/audio/look.py OUT.png NAME [NAME...]             one row per sound
    python tools/audio/look.py OUT.png barn --from 3 --to 9       only a stretch of it
    python tools/audio/look.py OUT.png guitar.wav --top 5000      up to 5 kHz; paths work as well as names
    python tools/audio/look.py OUT.png call_to_post --fine        fine pitch resolution (partials, vibrato)

Needs matplotlib, which the build itself does not.
"""
import argparse
import os

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from scipy import signal

import kit


def draw(axes, x, title, top, fine, start, log):
    mono = x.mean(axis=1) if x.ndim == 2 else x
    wave_axis, sound_axis = axes
    t = np.arange(len(mono)) / kit.SR + start
    step = max(1, len(mono) // 6000)
    m = len(mono) // step * step
    blocks = mono[:m].reshape(-1, step)
    wave_axis.fill_between(t[:m:step], blocks.min(axis=1), blocks.max(axis=1), color="#1F3D2B", linewidth=0.3)
    wave_axis.set_xlim(t[0], t[-1])
    reach = max(0.02, np.abs(mono).max()) * 1.05
    wave_axis.set_ylim(-reach, reach)
    wave_axis.set_title(title, fontsize=9, loc="left")
    wave_axis.tick_params(labelsize=7, labelbottom=False)
    size = 8192 if fine else (2048 if len(mono) > kit.SR * 1.5 else 512)
    size = min(size, len(mono))
    hop = max(1, min(size // 8, max(size // 16, len(mono) // 3000)))
    f, when, z = signal.stft(mono, kit.SR, nperseg=size, noverlap=size - hop, nfft=max(size, 2048), boundary=None)
    level = 20 * np.log10(np.abs(z) + 1e-7)
    keep = f <= top
    high = np.percentile(level[keep], 99.9)
    sound_axis.pcolormesh(when + start, f[keep], level[keep], cmap="magma", vmin=high - 75, vmax=high, shading="nearest",
                          rasterized=True)
    if log:
        sound_axis.set_yscale("log")
        sound_axis.set_ylim(40, top)
    sound_axis.set_ylabel("Hz", fontsize=7)
    sound_axis.tick_params(labelsize=7)
    sound_axis.set_xlim(t[0], t[-1])


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("out")
    parser.add_argument("names", nargs="+")
    parser.add_argument("--from", dest="start", type=float, default=0)
    parser.add_argument("--to", dest="end", type=float, default=0)
    parser.add_argument("--top", type=float, default=12000)
    parser.add_argument("--fine", action="store_true")
    parser.add_argument("--log", action="store_true")
    parser.add_argument("--columns", type=int, default=1)
    args = parser.parse_args()
    columns = min(args.columns, len(args.names))
    rows = -(-len(args.names) // columns)
    figure, grid = plt.subplots(rows * 2, columns, figsize=(15 / (1 if columns == 1 else 1), 4.2 * rows),
                                gridspec_kw={"height_ratios": [1, 3] * rows}, squeeze=False)
    for i, name in enumerate(args.names):
        path = name if os.path.exists(name) else kit.find(name)
        if path is None:
            raise SystemExit(f"No such sound: {name}")
        x = kit.load(path)
        length = len(x) / kit.SR
        end = args.end or length
        part = x[kit.samples(args.start):kit.samples(end)]
        row, column = divmod(i, columns)
        draw((grid[row * 2][column], grid[row * 2 + 1][column]), part,
             f"{os.path.basename(path)}  {length:.2f} s  {'stereo' if x.ndim == 2 else 'mono'}", args.top, args.fine,
             args.start, args.log)
    for i in range(len(args.names), rows * columns):
        row, column = divmod(i, columns)
        grid[row * 2][column].axis("off")
        grid[row * 2 + 1][column].axis("off")
    figure.tight_layout(h_pad=0.4)
    figure.savefig(args.out, dpi=100)
    print(args.out)


if __name__ == "__main__":
    main()
