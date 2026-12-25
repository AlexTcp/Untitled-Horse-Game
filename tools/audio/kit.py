"""Shared parts of the sound scripts: noise, filters, struck bodies, spaces, loops, loudness and files.

Every sound in the game is worked out from numbers here; nothing is recorded or downloaded. A sound is an array of
floats at 44.1 kHz, mono (n,) or stereo (n, 2).

Loops are made on a circle: whatever runs past the end goes on at the start, in the events, the filters and the
echoes alike. So there is no seam to hide and nothing has to be cross-faded.

Every sound has its own random stream, named after it: working on one leaves all the others exactly as they were.
"""
import os
import subprocess
import wave
import zlib

import numpy as np
from scipy import signal
from scipy.fft import irfft, rfft

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "assets", "audio")

# Loudness each group is brought to, in LUFS, and how far a sound may sit from it. Effects are measured over their
# loudest eighth of a second, which is about how long the ear takes to judge a short sound; loops and music as a whole.
# These are the levels in the files. How loud a thing is in the game is set in Sound.cs.
TARGET = {"effect": -20.0, "ambience": -30.0, "music": -26.0}
BAND = 3.0
CEILING = -2.0   # highest peak before encoding, in dBFS. Vorbis can overshoot by a few tenths

SOUNDS = {}


class Sound:
    """One entry of the build: how to make it, which group it is mixed with, and whether it runs in a loop."""

    def __init__(self, name, make, group, loop, variants, quality, trim):
        self.name, self.make, self.group, self.loop = name, make, group, loop
        self.variants, self.quality, self.trim = variants, quality, trim

    def files(self):
        return [self.name] if self.variants == 1 else [f"{self.name}_{i + 1}" for i in range(self.variants)]


def sound(name, group="effect", loop=False, variants=1, quality=5, trim=0.0):
    """Registers a function that makes a sound. With variants it is called as make(r, i), otherwise as make(r).

    `trim` moves a sound inside its group's band, in dB: a stamp may land harder than a page turns.
    """
    def register(make):
        SOUNDS[name] = Sound(name, make, group, loop, variants, quality, trim)
        return make
    return register


def rng(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def samples(seconds):
    return int(round(seconds * SR))


def clock(n):
    return np.arange(n) / SR


def db(level):
    return 10 ** (np.asarray(level, dtype=float) / 20)


# ------------------------------------------------------------------------------------------------------ slow curves

def line(points, n):
    """A curve of n samples through (seconds, value) points, straight between them."""
    when, value = zip(*points)
    return np.interp(clock(n), when, value)


def drift(n, per_second, r, loop=False):
    """A slow random curve around 0 with a deviation of 1, changing about `per_second` times a second."""
    count = max(4, int(round(n / SR * per_second)))
    knots = r.standard_normal(count + 1)
    if loop:
        knots[-1] = knots[0]
    from scipy.interpolate import CubicSpline
    x = CubicSpline(np.linspace(0, n, count + 1), knots, bc_type="periodic" if loop else "natural")(np.arange(n))
    return x / max(1e-9, np.std(x))


def fade(x, start=0.001, end=0.01):
    """Rounds off both ends so neither can click."""
    x = np.array(x, dtype=float)
    a, b = min(len(x), samples(start)), min(len(x), samples(end))
    shape = (slice(None),) + (None,) * (x.ndim - 1)
    if a > 1:
        x[:a] *= (0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a))[shape]
    if b > 1:
        x[-b:] *= (0.5 + 0.5 * np.cos(np.pi * np.arange(1, b + 1) / b))[shape]
    return x


def unit(x):
    """The same sound with its highest peak at 1, so that parts can be mixed by hand."""
    return x / max(1e-12, np.abs(x).max())


def swell(n, rise, fall, power=1.0):
    """A single hump: up over `rise` seconds, then dying away so that it is down 60 dB after `fall` seconds."""
    t = clock(n)
    up = np.clip(t / max(rise, 1e-4), 0, 1)
    up = (0.5 - 0.5 * np.cos(np.pi * up)) ** power
    return up * np.exp(-6.91 * np.maximum(0, t - rise) / fall)


# ------------------------------------------------------------------------------------------------- noise and filters

def curve(points, hz):
    """Levels in dB at the frequencies `hz`, straight between (Hz, dB) points on a logarithmic frequency axis."""
    at, level = zip(*points)
    return np.interp(np.log(np.maximum(hz, 1.0)), np.log(at), level)


def noise(n, r, points=None):
    """Noise with the spectrum drawn by `points`, RMS 1. Its end runs on into its start, so it loops as it is."""
    hz = np.fft.rfftfreq(n, 1 / SR)
    spectrum = r.standard_normal(len(hz)) + 1j * r.standard_normal(len(hz))
    if points:
        spectrum *= db(curve(points, hz))
    spectrum[hz < 12] = 0
    x = irfft(spectrum, n)
    return x / np.sqrt(np.mean(x ** 2))


def fir(points, size=4096):
    """The shortest filter (minimum phase) with the response drawn by `points`: no ringing before the sound."""
    hz = np.fft.rfftfreq(size, 1 / SR)
    log_gain = curve(points, hz) * np.log(10) / 20
    cepstrum = irfft(log_gain, size)
    cepstrum[1:size // 2] *= 2
    cepstrum[size // 2 + 1:] = 0
    return irfft(np.exp(rfft(cepstrum)), size)[:size // 2] * np.hanning(size)[size // 2:]


def convolve(x, ir, loop=False):
    """x heard through an impulse response. On a loop the tail runs round into the start."""
    x, ir = np.asarray(x, dtype=float), np.asarray(ir, dtype=float)
    if x.ndim == 1 and ir.ndim == 2:
        x = x[:, None]
    if ir.ndim == 1 and x.ndim == 2:
        ir = ir[:, None]
    n = len(x)
    if not loop:
        return signal.fftconvolve(x, ir, axes=0)
    if len(ir) > n:
        folded = np.zeros((n,) + ir.shape[1:])
        for i in range(0, len(ir), n):
            part = ir[i:i + n]
            folded[:len(part)] += part
        ir = folded
    return irfft(rfft(x, axis=0) * rfft(ir, n, axis=0), n, axis=0)


def eq(x, points, loop=False):
    out = convolve(x, fir(points), loop)
    return out if loop else out[:len(x)]


THIRDS = 1000 * 2.0 ** (np.arange(-14, 13) / 3)     # third-octave centres from 40 Hz to 16 kHz


def thirds(x):
    """The long-term spectrum of a sound as levels in third-octave bands, in dB, which is how the ear weighs it."""
    mono = x.mean(axis=1) if x.ndim == 2 else x
    f, p = signal.welch(mono, SR, nperseg=min(len(x), 16384))
    if x.ndim == 2:
        p = sum(signal.welch(side, SR, nperseg=min(len(x), 16384))[1] for side in x.T) / 2
    edge = 2 ** (1 / 6)
    power = [p[(f >= c / edge) & (f < c * edge)].sum() for c in THIRDS]
    return 10 * np.log10(np.maximum(power, 1e-20))


def match(x, points, loop=False, most=24.0):
    """Gives a texture the long-term balance drawn by `points`: third-octave levels in dB, as measured on the real thing."""
    want = curve(points, THIRDS)
    have = thirds(x)
    heard = want > want.max() - 45
    change = want - have
    change = np.clip(change - np.median(change[heard]), -most, most)
    change = np.convolve(np.pad(change, 1, mode="edge"), [0.25, 0.5, 0.25], "valid")
    return eq(x, list(zip(THIRDS, change)), loop)


def passband(x, low=None, high=None, order=2, loop=False):
    """Butterworth filter: keeps what lies above `low` and below `high`."""
    if low and high:
        sos = signal.butter(order, [low, high], "bandpass", fs=SR, output="sos")
    elif low:
        sos = signal.butter(order, low, "highpass", fs=SR, output="sos")
    else:
        sos = signal.butter(order, high, "lowpass", fs=SR, output="sos")
    if not loop:
        return signal.sosfilt(sos, x, axis=0)
    lead = min(len(x), samples(0.5))
    return signal.sosfilt(sos, np.concatenate([x[-lead:], x]), axis=0)[lead:]


def moving(x, gain, size=1024, loop=False):
    """A filter that changes with time. `gain(t, hz)` gets a column of seconds and a row of Hz and gives dB."""
    x = np.asarray(x, dtype=float)
    pad = size * 2
    head, foot = (x[-pad:], x[:pad]) if loop else (np.zeros(pad), np.zeros(pad))
    hop = size // 4
    grid, when, z = signal.stft(np.concatenate([head, x, foot]), SR, nperseg=size, noverlap=size - hop)
    level = gain((when - pad / SR)[:, None], np.maximum(grid, 1.0)[None, :])
    _, y = signal.istft(z * db(level).T, SR, nperseg=size, noverlap=size - hop)
    y = np.pad(y, (0, max(0, pad + len(x) - len(y))))
    return y[pad:pad + len(x)]


def bump(hz, centre, width, height):
    """A rounded peak for `moving`: `height` dB at `centre`, down by 1/e of it `width` octaves away."""
    return height * np.exp(-(np.log2(hz / centre) / width) ** 2)


# ------------------------------------------------------------------------------------------------------ struck things

def strike(hz, ring, level, seconds, contact=0.0):
    """A struck body. Each mode sounds at `hz` and is down 60 dB after `ring` seconds.

    `contact` is how long the blow lasts, in seconds: soft things stay in touch longer and sound duller.
    """
    n = samples(seconds)
    t = clock(n)
    x = np.zeros(n)
    for f, long, a in zip(np.atleast_1d(hz), np.atleast_1d(ring), np.atleast_1d(level)):
        if f >= SR * 0.46 or a == 0:
            continue
        m = min(n, samples(long * 1.35))
        x[:m] += a * np.exp(-6.91 * t[:m] / long) * np.sin(2 * np.pi * f * t[:m])
    if contact > 0:
        pulse = np.hanning(samples(contact) + 3)[1:-1]
        x = np.convolve(x, pulse / pulse.sum())[:n]
    return x


def body(r, low, high, count, q, slope=-6.0, wobble=3.0):
    """Modes of an irregular thing (a board, a box, a door): `count` of them spread between two frequencies.

    `q` says how long it rings for its pitch (wood 10 to 40, metal hundreds), `slope` is dB per octave.
    """
    at = np.sort(np.exp(r.uniform(np.log(low), np.log(high), count)))
    ring = 2.2 * q * np.exp(r.normal(0, 0.25, count)) / at
    level = db(slope * np.log2(at / low) + r.normal(0, wobble, count)) * r.choice([-1, 1], count)
    return at, ring, level


def crackle(n, density, r, grains, spread=0.9, loop=False):
    """Countless tiny breaks: straw, paper, grit, drops. `density` is breaks per second, a number or a curve.

    `grains` lists the kinds of break as (Hz, ring in seconds, level). Most breaks are small and a few are large.
    """
    out = np.zeros(n)
    hits = r.random(n) < np.broadcast_to(np.asarray(density, dtype=float), n) / SR
    at = np.flatnonzero(hits)
    size = np.exp(r.normal(0, spread, len(at))) * r.choice([-1, 1], len(at))
    kind = r.integers(0, len(grains), len(at))
    for i, (f, ring, level) in enumerate(grains):
        train = np.zeros(n)
        train[at[kind == i]] = size[kind == i] * level
        decay = np.exp(-6.91 / (ring * SR))
        w = 2 * np.pi * f / SR
        b, a = [np.sin(w)], [1, -2 * decay * np.cos(w), decay ** 2]
        if loop:
            lead = min(n, samples(ring * 2) + 64)
            out += signal.lfilter(b, a, np.concatenate([train[-lead:], train]))[lead:]
        else:
            out += signal.lfilter(b, a, train)
    return out


# ------------------------------------------------------------------------------------------------ placing and spaces

def place(x, pan):
    """A mono sound at a place between left (-1) and right (1): louder on its side, and there a moment earlier."""
    angle = (np.clip(pan, -1, 1) + 1) * np.pi / 4
    late = int(round(abs(pan) * 0.00022 * SR))
    left, right = x * np.cos(angle), x * np.sin(angle)
    if late:
        blank = np.zeros(late)
        left, right = ((np.concatenate([left, blank]), np.concatenate([blank, right])) if pan < 0 else
                       (np.concatenate([blank, left]), np.concatenate([right, blank])))
    return np.stack([left, right], axis=1)


def put(track, x, at, gain=1.0, pan=0.0, loop=False):
    """Adds x to the track, `at` seconds from its start. On a loop what passes the end goes on at the start."""
    if track.ndim == 2 and x.ndim == 1:
        x = place(x, pan)
    n, start = len(track), int(round(at * SR))
    if loop:
        start %= n
        for i in range(0, len(x), n):
            part = x[i:i + n] * gain
            first = min(len(part), n - start)
            track[start:start + first] += part[:first]
            track[:len(part) - first] += part[first:]
        return
    skip = max(0, -start)
    part = x[skip:max(skip, n - start)]
    track[start + skip:start + skip + len(part)] += part * gain


def space(r, ring, seconds, delay=0.0, colour=None, build=0.01, channels=2):
    """The impulse response of a place: noise dying away, faster for some frequencies than for others.

    `ring` lists (Hz, seconds to fall 60 dB), `colour` the overall balance in dB, `build` how slowly it gathers.
    """
    n, wait = samples(seconds), samples(delay)
    sides = []
    for _ in range(channels):
        x = noise(n, r, colour)
        x = moving(x, lambda t, hz: -60 * np.maximum(t, 0) / np.exp(curve([(f, np.log(s)) for f, s in ring], hz)), 512)
        x *= 1 - np.exp(-clock(n) / max(build, 1e-4))
        sides.append(np.concatenate([np.zeros(wait), fade(x, 0.0, seconds * 0.2)]))
    ir = np.stack(sides, axis=1) if channels > 1 else sides[0]
    return ir / np.sqrt(np.sum(ir ** 2) / channels)


def wet(x, ir, amount, loop=False):
    """The sound and, `amount` as loud, its reverberation. Gives stereo when the space is stereo."""
    tail = convolve(x, ir, loop) * amount
    dry = x if x.ndim == tail.ndim else np.stack([x, x], axis=1) * np.sqrt(0.5)
    if len(tail) > len(dry):
        dry = np.concatenate([dry, np.zeros((len(tail) - len(dry),) + dry.shape[1:])])
    return dry + tail


def distance(x, metres):
    """What the air takes from the top end on the way."""
    top = np.clip(16000 / (1 + (metres / 45) ** 1.1), 900, 18000)
    return signal.sosfilt(signal.butter(1, top, "lowpass", fs=SR, output="sos"), x, axis=0)


# ---------------------------------------------------------------------------------------------------------- loudness

def _k_weighting():
    """The two filters of ITU-R BS.1770, worked out for our sample rate."""
    k, q, gain = np.tan(np.pi * 1681.974450955533 / SR), 0.7071752369554196, 10 ** (3.999843853973347 / 20)
    mid, a0 = gain ** 0.4996667741545416, 1 + k / q + k * k
    shelf = [(gain + mid * k / q + k * k) / a0, 2 * (k * k - gain) / a0, (gain - mid * k / q + k * k) / a0,
             1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]
    k, q = np.tan(np.pi * 38.13547087602444 / SR), 0.5003270373238773
    a0 = 1 + k / q + k * k
    return np.array([shelf, [1, -2, 1, 1, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0]])


K_WEIGHTING = _k_weighting()


def _blocks(x, window, hop):
    """Mean power of the weighted signal in overlapping windows, channels added together."""
    y = signal.sosfilt(K_WEIGHTING, x, axis=0) ** 2
    power = y.sum(axis=1) if y.ndim == 2 else y
    total = np.concatenate([[0], np.cumsum(power)])
    size, step = samples(window), samples(hop)
    if len(power) <= size:
        return np.array([total[-1] / size])
    at = np.arange(0, len(power) - size + 1, step)
    return (total[at + size] - total[at]) / size


def lufs(power):
    return -0.691 + 10 * np.log10(np.maximum(power, 1e-12))


def loudness(x):
    """Integrated loudness in LUFS (BS.1770-4, with both gates)."""
    p = _blocks(x, 0.4, 0.1)
    p = p[lufs(p) > -70]
    if len(p) == 0:
        return -120.0
    p = p[lufs(p) > lufs(p.mean()) - 10]
    return float(lufs(p.mean()))


def loudest(x, window=0.125):
    """The loudest stretch of that length, in LUFS."""
    return float(lufs(_blocks(x, window, 0.005).max()))


def measure(x, group, loop=False):
    """Loudness the way this group is judged: short effects by their loudest moment, everything else as a whole."""
    return loudest(x) if group == "effect" and not loop else loudness(x)


def peak_db(x):
    return float(20 * np.log10(max(1e-9, np.abs(x).max())))


def tame(x, ceiling, release=0.05):
    """Holds peaks under `ceiling` (dBFS) by turning the sound down just before them and back up after."""
    limit = db(ceiling)
    level = np.abs(x).max(axis=1) if x.ndim == 2 else np.abs(x)
    need = np.minimum(1.0, limit / np.maximum(level, 1e-9))
    ahead = samples(0.002)
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    held = minimum_filter1d(need, 2 * ahead + 1)
    log_gain, fall = np.log(held), np.exp(-1 / (release * SR))
    # The gain drops at once and recovers slowly: run the recovery only where something had to be held back.
    if held.min() < 1:
        out, state = log_gain.copy(), 0.0
        busy = np.flatnonzero(held < 1)
        i, last = busy[0], min(len(out) - 1, busy[-1] + samples(release * 8))
        for j in range(i, last + 1):
            state = min(out[j], state * fall)
            out[j] = state
        log_gain = out
    gain = uniform_filter1d(np.exp(log_gain), ahead)
    gain = np.minimum(gain, need)
    return x * (gain[:, None] if x.ndim == 2 else gain)


# ------------------------------------------------------------------------------------------------------------- files

def finish(x, entry):
    """Centres the sound, rounds off its ends and brings it to the level of its group."""
    x = np.asarray(x, dtype=float)
    if entry.loop:
        x = x - x.mean(axis=0)
    else:
        x = passband(x, 24)
        level = np.abs(x).max(axis=1) if x.ndim == 2 else np.abs(x)
        heard = np.flatnonzero(level > level.max() * 0.0007)[-1]      # no silent tail: 63 dB down is the end
        x = fade(x[:min(len(x), heard + samples(0.03))], 0.0005, 0.03)
    goal = TARGET[entry.group] + entry.trim
    for _ in range(3):
        x = x * db(goal - measure(x, entry.group, entry.loop))
        if peak_db(x) > CEILING:
            x = tame(x, CEILING)
    return x


def save(name, x, quality=5):
    """Writes short effects as 16-bit WAV and everything else as Ogg Vorbis. The same input gives the same bytes."""
    os.makedirs(OUT, exist_ok=True)
    long = len(x) > 2 * SR
    path = os.path.join(OUT, name + (".ogg" if long else ".wav"))
    other = os.path.join(OUT, name + (".wav" if long else ".ogg"))
    for old in (other, other + ".import"):
        if os.path.exists(old):
            os.remove(old)
    if long:
        channels = 1 if x.ndim == 1 else x.shape[1]
        subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac",
                        str(channels), "-i", "-", "-c:a", "libvorbis", "-q:a", str(quality), "-map_metadata", "-1",
                        "-fflags", "+bitexact", "-flags:a", "+bitexact", path],
                       input=x.astype("<f4").tobytes(), check=True)
        return path
    dither = rng(name + " dither").triangular(-1, 0, 1, x.shape)
    whole = np.clip(np.round(x * 32767 + dither * (np.abs(x) > 1e-6)), -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as f:
        f.setnchannels(1 if x.ndim == 1 else x.shape[1])
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(whole.tobytes())
    return path


def load(path):
    """Reads a finished file back as floats, the way the game will hear it."""
    if path.endswith(".wav"):
        with wave.open(path, "rb") as f:
            x = np.frombuffer(f.readframes(f.getnframes()), "<i2").astype(float) / 32768
            return x.reshape(-1, f.getnchannels()) if f.getnchannels() > 1 else x
    probe = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=channels", "-of",
                            "csv=p=0", path], capture_output=True, text=True, check=True)
    channels = int(probe.stdout.strip().strip(","))
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ar", str(SR), "-"], capture_output=True,
                         check=True).stdout
    x = np.frombuffer(raw, "<f4").astype(float)
    return x.reshape(-1, channels) if channels > 1 else x


def find(name):
    for ending in (".wav", ".ogg"):
        path = os.path.join(OUT, name + ending)
        if os.path.exists(path):
            return path
    return None
