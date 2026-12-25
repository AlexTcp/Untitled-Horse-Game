"""People, by the hundred: talk for the murmur of a race day, and shouting for the stretch.

A crowd is not noise. It is a great many voices, each with its own pitch, its own vowels and its own pauses, and that is how it
is made here: a throat (a train of pulses whose pitch follows the sentence), a mouth (resonances that glide from vowel to
vowel) and the hiss of the consonants. Nobody says anything: the syllables are drawn at random.

A bank of such clips is made once and then scattered over the loop at different places, distances and speeds.
"""
import numpy as np
from scipy import signal

from kit import SR, drift, fade, samples

VSR = SR // 2       # voices hold nothing above 9 kHz worth keeping

# First three resonances of a man's mouth for each vowel, in Hz.
VOWELS = {
    "ee": (270, 2290, 3010), "i": (390, 1990, 2550), "e": (530, 1840, 2480), "a": (690, 1660, 2430), "ah": (740, 1120, 2440),
    "aw": (580, 850, 2410), "oo": (310, 870, 2240), "u": (440, 1020, 2240), "uh": (640, 1190, 2390), "er": (490, 1350, 1690),
}
TALK = ["ee", "i", "e", "a", "ah", "aw", "oo", "u", "uh", "uh", "er", "i", "e"]


def throat(turns, open_part):
    """The pulses of the vocal cords: a slow opening, a quicker closing, then rest. `turns` counts cycles."""
    u = turns % 1.0
    rise, fall = open_part * 0.66, open_part * 0.34
    flow = np.where(u < rise, 0.5 - 0.5 * np.cos(np.pi * u / rise), np.where(u < open_part, np.cos(np.pi / 2 * (u - rise) / fall), 0))
    return np.diff(flow, prepend=flow[0])


def mouth(x, path, widths, tilt):
    """Leads x through resonances that move. `path` is (frames, resonances) in Hz, one row every 128 samples."""
    size, hop = 512, 128
    f, _, z = signal.stft(x, VSR, nperseg=size, noverlap=size - hop)
    rows = np.minimum(np.arange(z.shape[1]), len(path) - 1)
    f = np.maximum(f, 40)[:, None]
    gain = np.ones(z.shape)
    for j in range(path.shape[1]):
        centre, width = path[rows, j][None, :], widths[j]
        gain *= centre ** 2 / np.sqrt((centre ** 2 - f ** 2) ** 2 + (f * width) ** 2)
    gain *= (f / 500) ** (tilt / 6.02)
    _, y = signal.istft(z * gain, VSR, nperseg=size, noverlap=size - hop)
    return y[:len(x)] if len(y) >= len(x) else np.pad(y, (0, len(x) - len(y)))


def glide(points, n, soft=0.03):
    """A curve through (seconds, value) points at the voice's rate, with its corners rounded over `soft` seconds."""
    when, value = zip(*points)
    x = np.interp(np.arange(n) / VSR, when, value)
    w = np.hanning(int(soft * VSR) | 1)
    pad = len(w) // 2
    return np.convolve(np.pad(x, pad, mode="edge"), w / w.sum(), "valid")


def shape_mouth(vowels, when, n, size):
    """Resonance tracks for a list of vowels reached at the given moments. `size` scales them: shorter throats sit higher."""
    rows = int(np.ceil(n / 128)) + 4
    t = np.arange(rows) * 128 / VSR
    tracks = []
    for j in range(3):
        tracks.append(np.interp(t, when, [VOWELS[v][j] * size for v in vowels]))
    tracks += [np.full(rows, 3400 * size), np.full(rows, 4300 * size)]
    path = np.stack(tracks, axis=1)
    w = np.hanning(9)
    return np.stack([np.convolve(np.pad(c, 4, mode="edge"), w / w.sum(), "valid") for c in path.T], axis=1)


def talk(r):
    """A phrase of easy talk, one to three seconds, by somebody."""
    man = r.random() < 0.62
    base = r.normal(118, 17) if man else r.normal(203, 24)
    size = r.normal(1.0, 0.03) if man else r.normal(1.16, 0.04)
    count = int(r.integers(4, 14))
    long = np.exp(r.normal(np.log(0.165), 0.32, count)).clip(0.08, 0.36)
    long[-1] *= 1.5
    ends = np.cumsum(long)
    starts = ends - long
    n = int((ends[-1] + 0.12) * VSR)
    # Pitch: falls slowly through the phrase, jumps on the words that matter, and drops or lifts at the end.
    stress = r.random(count) < 0.32
    stress[r.integers(count)] = True
    tune = [(0, 2.0)]
    for i in range(count):
        level = 2.0 - 4.5 * starts[i] / ends[-1] + (r.uniform(2, 5.5) if stress[i] else r.normal(0, 0.8))
        tune.append((starts[i] + long[i] * 0.45, level))
    tune.append((ends[-1], tune[-1][1] + (r.uniform(-5, -2) if r.random() < 0.75 else r.uniform(2, 5))))
    pitch = base * 2 ** (glide(tune, n, 0.07) / 12) * (1 + 0.006 * drift(n, 60, r))
    voice = throat(np.cumsum(pitch) / VSR, r.uniform(0.52, 0.68))
    voice /= np.sqrt(np.mean(voice ** 2))
    voice += 0.10 * np.diff(r.standard_normal(n), prepend=0) * 0.5
    picked = [TALK[r.integers(len(TALK))] for _ in range(count)]
    path = shape_mouth(picked, starts + long * 0.5, n, size)
    voice = mouth(voice, path, (90, 110, 170, 260, 320), -1.0)
    voice /= np.sqrt(np.mean(voice ** 2))
    # Loudness: every syllable opens and closes the mouth.
    loud = [(0, 0.0)]
    hiss = np.zeros(n)
    for i in range(count):
        full = (1.0 if stress[i] else r.uniform(0.45, 0.75)) * (1 - 0.35 * starts[i] / ends[-1])
        shut = r.choice([0.06, 0.25, 0.45], p=[0.40, 0.35, 0.25])
        loud += [(starts[i] + 0.02 + 0.03 * (shut < 0.1), shut * full), (starts[i] + long[i] * 0.38, full), (ends[i] - 0.02, full * 0.6)]
        if shut < 0.1 and r.random() < 0.6:                 # s, sh, f, t, k
            m = int(r.uniform(0.03, 0.10) * VSR)
            at = int(max(0, starts[i]) * VSR)
            centre = r.uniform(2600, 6200)
            sos = signal.butter(2, [centre * 0.7, min(centre * 1.35, VSR * 0.48)], "bandpass", fs=VSR, output="sos")
            piece = signal.sosfilt(sos, r.standard_normal(m)) * np.hanning(m) * r.uniform(0.08, 0.30)
            hiss[at:at + m] += piece[:max(0, n - at)]
    loud += [(ends[-1] + 0.05, 0), (n / VSR, 0)]
    loud = sorted(loud)
    return fade_v(voice * glide(loud, n, 0.035) + hiss)


SHOUTS = [["e", "a", "a"], ["e", "a", "ah"], ["ah", "ah"], ["oo", "aw", "oo"], ["aw", "aw", "u"], ["uh", "ah", "aw"], ["a", "a", "e"],
          ["oo", "oo"], ["e", "i"], ["u", "uh", "ah"]]


def shout(r, wild=0.5):
    """One person cheering a horse home: a long open vowel, high in the voice, that rises and tips over."""
    man = r.random() < 0.6
    base = np.exp(r.normal(np.log(245 if man else 395), 0.20)) * (0.9 + 0.35 * wild)
    size = (r.normal(1.02, 0.04) if man else r.normal(1.17, 0.05))
    vowels = SHOUTS[r.integers(len(SHOUTS))]
    long = np.exp(r.normal(np.log(0.62 + 0.35 * wild), 0.42)).clip(0.22, 2.2)
    n = int((long + 0.15) * VSR)
    top = r.uniform(0.2, 0.55)
    tune = [(0, r.uniform(-5, -2)), (long * top, 0), (long * 0.8, r.uniform(-3, -0.5)), (long, r.uniform(-9, -4))]
    pitch = base * 2 ** (glide(tune, n, 0.09) / 12) * (1 + 0.010 * drift(n, 45, r)) * (1 + 0.012 * np.sin(2 * np.pi * r.uniform(5, 7) *
                                                                                              np.arange(n) / VSR))
    # A strained voice closes hard, which makes it bright, and it is a little rough.
    voice = throat(np.cumsum(pitch) / VSR, r.uniform(0.42, 0.55))
    voice /= np.sqrt(np.mean(voice ** 2))
    voice = voice * (1 + 0.25 * drift(n, 70, r)) + 0.24 * r.standard_normal(n)
    path = shape_mouth(vowels, np.linspace(0.04, long * 0.85, len(vowels)), n, size)
    path[:, 0] = np.maximum(path[:, 0] * 1.22, pitch[np.minimum(np.arange(len(path)) * 128, n - 1)] * 1.02)
    voice = mouth(voice, path, (130, 150, 210, 300, 380), 3.0)
    voice /= np.sqrt(np.mean(voice ** 2))
    loud = glide([(0, 0), (min(0.09, long * 0.25), 0.8), (long * top, 1), (long * 0.8, 0.6), (long, 0.1), (long + 0.1, 0), (n / VSR, 0)], n, 0.05)
    return fade_v(voice * loud)


def fade_v(x):
    m = int(0.004 * VSR)
    x = x.copy()
    x[:m] *= np.linspace(0, 1, m)
    x[-m:] *= np.linspace(1, 0, m)
    return x


def scatter(clips, seconds, count, r, spread=0.55, loop=True, when=None, stereo=1.0):
    """Many voices over a stretch of time, stereo, at the voice's rate. `when` draws the moments; by default anywhere."""
    n = int(seconds * VSR)
    out = np.zeros((n, 2))
    for _ in range(count):
        x = clips[r.integers(len(clips))]
        rate = np.exp(r.normal(0, 0.05))
        x = np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)
        if r.random() < 0.7:                     # those further back are duller
            pole = r.uniform(0.25, 0.65)
            x = signal.lfilter([1 - pole], [1, -pole], x)
        gain = np.exp(r.normal(0, spread))
        side = (np.clip(r.normal(0, 0.55), -1, 1) * stereo + 1) * np.pi / 4
        at = int((r.uniform(0, seconds) if when is None else when(r)) * VSR)
        both = np.stack([x * np.cos(side), x * np.sin(side)], axis=1) * gain
        if loop:
            at %= n
            first = min(len(both), n - at)
            out[at:at + first] += both[:first]
            out[:len(both) - first] += both[first:]
        else:
            both = both[:max(0, n - at)]
            out[at:at + len(both)] += both
    return out


def full_rate(x, loop=True):
    """From the voice's rate to the game's, round the loop."""
    if loop:
        lead = 2048
        y = signal.resample_poly(np.concatenate([x[-lead:], x, x[:lead]]), 2, 1, axis=0)
        return y[2 * lead:2 * lead + 2 * len(x)]
    return signal.resample_poly(x, 2, 1, axis=0)


def clap(r):
    """Two hands: a short burst with the hollow of the palms in it."""
    n = samples(0.05)
    hollow = r.uniform(850, 1900)
    sos = signal.butter(1, [hollow * 0.6, hollow * 2.2], "bandpass", fs=SR, output="sos")
    x = signal.sosfilt(sos, r.standard_normal(n)) * np.exp(-np.arange(n) / SR / r.uniform(0.004, 0.009))
    return fade(x / np.abs(x).max(), 0.0004, 0.01)


def finger_whistle(r):
    """Two fingers in the mouth: up, down, and off."""
    low, high = r.uniform(1500, 1900), r.uniform(2300, 3000)
    long = r.uniform(0.45, 0.85)
    n = samples(long)
    t = np.arange(n) / SR
    f = np.interp(t, [0, long * 0.25, long * 0.42, long * 0.8, long], [low, high, low * 1.15, high * 0.95, low])
    w = np.hanning(samples(0.05))
    f = np.convolve(np.pad(f, len(w) // 2, mode="edge"), w / w.sum(), "same")[len(w) // 2:len(w) // 2 + n]
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.06 * r.standard_normal(n)
    return fade(x * np.interp(t, [0, 0.03, long * 0.4, long * 0.45, long * 0.9, long], [0, 0.8, 0.9, 0.5, 1, 0]), 0.004, 0.02)
