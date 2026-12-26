"""Draws the portraits of the people: heads sculpted out of distances (sculpt.py), printed with ink and washes like the cards.

    python tools/prints/portraits.py [NAME ...] [--out assets/prints/faces] [--small]

Who has one and what they look like stands in data/faces.json: the same colours, hat and clothes the figure at the track has, and under
"print" what only a drawing can tell (see SHAPES below). Everybody is made up; nobody is drawn after a real person.
"""
import argparse, json, os, re, unicodedata, zlib
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
from scipy import ndimage as nd
import sculpt as sc
from press import GREY, INK, PAPER, noise, paint, stroke, thin, without_crumbs

F = np.float32
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SHAPE = (104, 130)                        # what one fills in the game, in units of the interface
SPAN, MIDDLE = 35.5, -3.6                 # the width of the picture and its middle, in centimetres of the sitter
LIGHT = np.array([-.58, .60, .55])


def colour(text):
    text = text.lstrip("#")
    return np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)], F) / 255


def file_of(name):
    """The name of the file: "Teo Villaseñor" is in teo_villasenor."""
    plain = unicodedata.normalize("NFD", name.lower()).encode("ascii", "ignore").decode()
    return re.sub(r"[^a-z_]", "", plain.replace(" ", "_"))


HATS = {"Cap": "cap", "FlatCap": "flat", "Fedora": "fedora", "Sunhat": "sun"}


class Sitter:
    def __init__(self, name, o):
        p = dict(o.get("print", {}))
        self.name, self.o = name, o
        self.rng = np.random.default_rng(zlib.crc32(name.encode()))
        self.woman, self.age = o.get("woman", False), o.get("age", .3)
        self.side = p.pop("side", 1 if zlib.crc32(name.encode()) % 2 else -1)
        self.turn, self.nod, self.lean = p.pop("turn", .50), p.pop("nod", .02), p.pop("lean", .03)
        self.look = p.pop("look", None)
        self.style, self.part = p.pop("hair", "bob" if self.woman else "crop"), p.pop("part", 1)
        self.hat, self.wear = p.pop("hat", HATS.get(o.get("hat"))), p.pop("wear", None) or ["shirt"] + [k for k in ("vest", "tie", "jacket") if o.get(k)]
        self.beard, self.moustache, self.curl = p.pop("beard", o.get("beard", 0)), p.pop("moustache", .6 if o.get("moustache") else 0), p.pop("curl", 0.)
        self.glasses, self.ring, self.freckles = p.pop("glasses", None), p.pop("ring", False), p.pop("freckles", 0.)
        self.silks, self.wash = o.get("silks"), p.pop("wash", None)
        self.face = sc.Face(self.woman, self.age, **p)

    # ---- The sculpture ----

    def head(self, p):
        return sc.turned(p, self.side * self.turn, self.nod, self.side * self.lean, (0, -9, -3))

    def bust(self, p):
        return sc.turned(p, self.side * (self.turn + .16), 0, 0, (0, 0, -3))

    def parts(self, p):
        """Everything there is, as (name, distance)."""
        h, b, f = self.head(p), self.bust(p), self.face
        bare, eye = sc.skin(h, f)
        neck, body = sc.torso(b, f)
        flesh = sc.smin(sc.smin(bare, neck, 1.5), body, 1.2)
        out = [("skin", flesh), ("eye", eye)]
        grown = sc.hair(h, f, self.style, self.part)
        ribbon = None
        if self.hat:
            top, ribbon = sc.hat(h, f, self.hat)
            if grown is not None:
                # What is under the hat stays under it.
                grown = np.where(h[1] > 5.4, np.maximum(grown, top + F(.35)), grown)
            out.append(("hat", top))
            if ribbon is not None:
                out.append(("ribbon", ribbon))
            if self.hat == "jockey":
                out.append(("goggles", sc.goggles(h)))
        if grown is not None:
            out.append(("hair", grown))
        if not self.woman:
            grown = sc.beard(h, f, bare, self.beard)
            if grown is not None:
                out.append(("beard", grown))
            if self.moustache:
                out.append(("moustache", sc.moustache(h, f, self.moustache, self.curl)))
        out.append(("brows", sc.eyebrows(h, f)))
        if self.glasses:
            out.append(("glasses", sc.spectacles(h, self.glasses)))
        if self.ring:
            out.append(("gold", sc.ball((np.abs(h[0]), h[1], h[2]), (7.5, -5.0 - .5 * f.ears, -.6), (.5, .75, .5))))
        out += sc.clothes(b, f, body, self.wear)
        return out

    # ---- What it is painted with ----

    def paint(self, name, p, n):
        o, f, c = self.o, self.face, np.empty((p[0].size, 3), F)
        h, b = self.head(p), self.bust(p)
        w, l = 1 + .07 * f.wide - (.055 if self.woman else 0), 1 + .075 * f.long - (.03 if self.woman else 0)
        x, y, z = np.abs(h[0]) / F(w), h[1] / F(l), h[2]
        spot = lambda cx, cy, rx, ry: np.clip(1.4 - ((x - F(cx)) / F(rx)) ** 2 - ((y - F(cy)) / F(ry)) ** 2, 0, 1)[:, None]
        grey = np.array([.66, .64, .60], F)
        locks = colour(o["hair"])
        locks = locks + (grey - locks) * F(max(0, self.age - .75) * 1.4 if self.age < 1 else .35)
        if name == "skin":
            base = colour(o["skin"])
            base = base * F(1 + .85 * max(0, .50 - float(base @ GREY.astype(F))))
            c[:] = base
            front = (z > 3.0)[:, None]
            warm = np.array([1.04, .70, .62], F)
            blush = front * (.42 * spot(3.9, -3.4, 3.3, 2.7) + .42 * spot(0, -4.1, 1.9, 1.5) + .16 * spot(0, -10.6, 2.6, 1.6))
            blush = np.maximum(blush, .45 * ((x > 6.7) & (np.abs(z + 1) < 3))[:, None])
            c *= 1 + (warm - 1) * np.clip(blush, 0, 1)
            c *= 1 - (.07 if self.woman else .13) * front * spot(3.2, .4, 2.4, 1.6)
            wide, up = sc.mouth(f)
            bow = y + F(7.05) - F(up) * (x / F(wide)) ** 2
            lips = np.clip(1.25 - (x / F(wide)) ** 2 - (bow / F(.92 + .2 * f.lips)) ** 2, 0, 1)[:, None] * (z > 5)[:, None]
            red = base * np.array([.90, .52, .48], F) if self.woman else base * np.array([.88, .62, .56], F)
            c += (red - c) * np.clip(lips * (1.6 if self.woman else 1.1), 0, 1)
            # What is drawn on it with a pen: the parting of the lips, nostrils, lashes, lines of the years.
            pen = np.exp(-(bow / F(.15)) ** 2) * (x < wide) * (z > 5)
            low = -4.0 - .55 * f.nose + .7 * f.tip
            out_ = 10.35 + 1.25 * f.nose - (.5 if self.woman else 0)
            pen = np.maximum(pen, np.clip(1.5 - ((x - F(.85)) / F(.50)) ** 2 - ((y - F(low - .85)) / F(.42)) ** 2 - ((z - F(out_ - 1.3)) / F(.9)) ** 2, 0, 1))
            slit, ex, ey, big = sc.opening(x, y, f)
            # The line of the upper lid swells toward the outer corner; the lower one is only touched.
            lash = (F(.17) + F(.05) * np.clip(ex, -1.5, 1.5)) * F(1.5 if self.woman else 1)
            pen = np.maximum(pen, (np.abs(slit - lash * F(.6)) < lash) * (ey > -.05) * (z > 5) * 1.0)
            pen = np.maximum(pen, .45 * (np.abs(slit - F(.06)) < .09) * (ey < 0) * (ex > -.6) * (z > 5))
            pen = np.maximum(pen, .42 * (np.abs(slit - F(.62)) < .10) * (ey > .25) * (z > 5))
            years = max(0, self.age - .25) / .75
            if years > 0:
                line = lambda at, wide_: np.exp(-(at / F(wide_)) ** 2)
                pen = np.maximum(pen, .55 * years * (z > 4) * (x < 4.2) * np.maximum(line(y - F(4.5) - F(.22) * np.cos(x * F(1.5)), .10), line(y - F(5.6) - F(.18) * np.cos(x * F(1.3)), .10)))
                crow = np.maximum(line(y - F(.35) - F(.55) * (x - F(5.1)), .10), line(y + F(.50) + F(.35) * (x - F(5.1)), .10))
                pen = np.maximum(pen, .65 * years * crow * (x > 5.2) * (x < 6.6))
                pen = np.maximum(pen, .5 * years * line(x - F(.62), .10) * (np.abs(y - F(2.1)) < .8) * (z > 5))
            if self.freckles:
                dots = np.zeros(x.size, bool)
                spots = np.random.default_rng(zlib.crc32(self.name.encode()))
                for _ in range(int(64 * self.freckles)):
                    at, up_, r_ = spots.normal(0, 2.9), spots.normal(-2.7, 1.15), spots.uniform(.13, .24)
                    dots |= (h[0] / F(w) - F(at)) ** 2 + (y - F(up_)) ** 2 < r_ * r_
                c = np.where((dots & (z > 4))[:, None], c * np.array([.80, .60, .50], F), c)
            if not self.woman and 0 < self.beard < .45:
                # Not since yesterday.
                line = F(-5.0) + F(3.2) * np.clip((F(6.6) - z) / F(5), -.6, 1)
                stubble = np.clip((line - y) * F(.8), 0, 1) * (z > -.5) * np.clip(((x / F(wide)) ** 2 + (bow / F(1.0)) ** 2 - 1) * 2, 0, 1) * np.clip((y + F(13.5)) * F(.7), 0, 1)
                c += (locks * F(.9) - c) * (stubble * F(self.beard * 1.15))[:, None]
            return c * (1 - .80 * np.clip(pen, 0, 1))[:, None]
        if name == "eye":
            big = 1.12 + .14 * f.eyes + (.12 if self.woman else 0)
            c[:] = np.array([.97, .955, .91], F)
            gx, gy = self.look if self.look else (-self.side * .30, .02)
            s = np.sign(h[0])
            ex, ey = h[0] / F(w) - s * F(3.2) - F(gx), y + F(.05) - F(gy)
            at = np.sqrt(ex ** 2 + ey ** 2)
            c[at < 1.06 * big ** .5] = colour(o["eyes"]) * F(1.25) + F(.05)
            c[(at > .88 * big ** .5) & (at < 1.06 * big ** .5)] *= F(.5)
            c[at < .54] = .05
            c[(ex + F(.30)) ** 2 + (ey - F(.36)) ** 2 < .055] = 1
            c *= (1 - .30 * np.clip((y - F(.45)) / F(.5), 0, 1))[:, None]
            return c
        if name in ("hair", "beard", "moustache", "brows"):
            c[:] = locks * F(.72 if name == "brows" else .96)
            return c
        if name == "hat":
            c[:] = colour(o.get("hatColour", "#6d6252"))
            if self.hat == "jockey" and self.silks:
                q = np.arctan2(h[0], h[2] + F(.8))
                c[:] = np.where((np.floor(q / F(np.pi / 4)) % 2 == 0)[:, None] & (h[1] > 5.4)[:, None], colour(self.silks[1]), colour(self.silks[0]))
            if self.hat == "flat":
                c *= (F(.88) + F(.22) * (np.sin(h[0] * F(5.2)) * np.sin(h[2] * F(5.2)) > 0))[:, None]
            return c
        if name in ("ribbon", "tie"):
            c[:] = colour(o.get("band", "#5b1a22"))
            if name == "tie" and "kerchief" not in self.wear:
                c[np.sin((b[0] + b[1]) * F(3.6)) > .72] = colour(o.get("band", "#5b1a22")) * F(.5) + F(.42)
            elif name == "tie":
                c[(np.sin(b[0] * F(4.2)) * np.sin(b[1] * F(4.2)) > .62)] = np.array([.93, .90, .82], F)
            return c
        if name in ("shirt", "collar"):
            base, thread, weave = colour(o.get("shirt", "#e4dfd0")), colour(o.get("thread", "#7c2f33")), o.get("weave", "Plain")
            c[:] = base
            if weave == "Checks":
                one, two = np.abs((b[0] / F(2.3)) % 1 - F(.5)) < .24, np.abs((b[1] / F(2.3)) % 1 - F(.5)) < .24
                c += (thread - c) * (F(.48) * one + F(.48) * two)[:, None]
            elif weave == "Stripes":
                c += (thread - c) * (F(.75) * (np.abs((b[0] / F(1.35)) % 1 - F(.5)) < .13))[:, None]
            return c
        if name in ("vest", "jacket"):
            c[:] = colour(o.get("coat", "#5c4c36"))
            if o.get("tweed"):
                c *= (F(.86) + F(.24) * sc.bumps(b, .8, 4))[:, None]
            return c
        if name == "silks":
            one, two, kind = self.silks or ("#f1ece0", "#f1ece0", "Plain")
            c[:] = colour(one)
            sleeve = np.abs(b[0]) > 13.8
            c[silk(kind, b[0] / F(34), 1 + (b[1] + F(14.8)) / F(13)) & ~sleeve] = colour(two)
            c[sleeve] = colour(two) if kind not in ("Halves",) else c[sleeve]
            return c
        fixed = {"stock": "#f1ede2", "gold": "#c99a3c", "glasses": "#4a3524", "goggles": "#2b2d33", "pearls": "#efe8da"}
        c[:] = colour(fixed[name])
        return c


def silk(kind, side, y):
    """Where the second colour of the silks is on the chest: `side` from -.5 to .5, `y` 1 at the collar. As in game/Figures/silks.gdshaderinc."""
    mid = np.abs(side)
    bands = lambda v: np.abs(v % 1 - .5) < .25
    if kind == "Star":
        a = (np.arctan2(side, y - .52) + np.pi / 5) % (2 * np.pi / 5) - np.pi / 5
        far, tenth, r = np.hypot(side, y - .52), np.pi / 5, .40
        qx, qy = far * np.sin(np.abs(a)), far * np.cos(a)
        ex, ey = .42 * r * np.sin(tenth), .42 * r * np.cos(tenth) - r
        return ex * (qy - r) - ey * qx < 0
    if kind == "Spots":
        row = np.floor(y * 4.4)
        return np.hypot((side * 5 + .5 * (row % 2)) % 1 - .5, (y * 4.4) % 1 - .5) < .29
    return {
        "Plain": lambda: mid > 9, "Hoops": lambda: bands(y * 3 + .25), "Stripes": lambda: bands(side * 4), "Sash": lambda: np.abs(y - .5 - side * 1.15) < .17,
        "Chevron": lambda: np.abs(y - .70 + mid * .95) < .115, "Diamonds": lambda: np.abs((side * 4) % 1 - .5) + np.abs((y * 3) % 1 - .5) < .40,
        "Quarters": lambda: (side > 0) == (y > .5), "Halves": lambda: side > 0, "CrossBelts": lambda: np.minimum(np.abs(y - .5 - side * 1.15), np.abs(y - .5 + side * 1.15)) < .105,
        "Yoke": lambda: y > .66, "Band": lambda: np.abs(y - .47) < .135, "Braces": lambda: np.abs(mid - .20) < .055,
    }[kind]()


def plates(s, wide):
    """What the press needs, in points: colours in their light, normals, nearness, and which part is where (-1 for nothing)."""
    high = int(round(wide * SHAPE[1] / SHAPE[0]))
    far = 170.
    u, v = (np.arange(wide, dtype=F) + .5) / wide - .5, .5 - (np.arange(high, dtype=F) + .5) / high
    x, y = np.meshgrid(u * SPAN, v * SPAN * high / wide)
    rays = np.stack([x, y, np.full_like(x, -far)], -1).reshape(-1, 3)
    rays /= np.linalg.norm(rays, axis=1, keepdims=True)
    eye = (F(0), F(MIDDLE), F(far))
    field = lambda p: np.minimum.reduce([d for _, d in s.parts(p)])
    rays = rays.astype(F)
    # First a coarse look at every fourth ray: it tells the others where to start, and where nothing is.
    grid = np.zeros((high, wide), bool)
    grid[::4, ::4] = True
    first = sc.march(field, eye, rays[grid.ravel()], far - 23, far + 22).reshape(grid[::4, ::4].shape)
    start = nd.minimum_filter(first, 3).repeat(4, 0).repeat(4, 1)[:high, :wide].ravel()
    t = sc.march(field, eye, rays, np.where(start < 1e8, start - F(1.6), F(far - 23)), far + 22, live=np.flatnonzero(start < 1e8))
    hit = t < 1e8
    p = tuple(eye[i] + rays[hit][:, i].astype(F) * t[hit] for i in range(3))
    names = [n for n, _ in s.parts(tuple(q[:1] for q in p))]
    which = np.argmin(np.stack([d for _, d in s.parts(p)]), 0)
    e = F(.05)
    n = np.stack([field(tuple(p[j] + e * (i == j) for j in range(3))) - field(tuple(p[j] - e * (i == j) for j in range(3))) for i in range(3)], -1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    c = np.zeros((hit.sum(), 3), F)
    for i, name in enumerate(names):
        at = which == i
        if at.any():
            c[at] = s.paint(name, tuple(q[at] for q in p), n[at])
    # The light from the side, and what stands in its way: a few steps toward it are enough.
    lit = np.clip(n @ LIGHT, 0, 1)
    shade = np.ones(lit.shape, F)
    for step in (.5, 1.1, 2.0, 3.4, 5.4):
        d = field(tuple(p[i] + n[:, i].astype(F) * F(.12) + F(LIGHT[i] * step) for i in range(3)))
        shade = np.minimum(shade, np.clip(d / F(.34 * step) + F(.25), 0, 1))
    # Where things are close to each other little light gets in.
    air = np.clip(field(tuple(p[i] + n[:, i].astype(F) * F(1.3) for i in range(3))) / F(1.3), 0, 1)
    back = np.clip(n @ np.array([.86, -.12, .20]), 0, 1) ** 2
    glow = (.52 + .10 * n[:, 1] + .60 * lit * shade + .20 * back) * (.64 + .36 * air)
    shine = np.clip(n @ np.array([-.33, .34, .88]), 0, 1) ** 26 * .20 * shade
    c = c + (1 - c) * (shine * np.isin(which, [i for i, k in enumerate(names) if k in ("skin", "goggles", "gold", "pearls", "tie", "silks") or (k == "hair" and s.style not in ("curls", "afro"))]))[:, None]
    out = {"c": np.zeros((high * wide, 3), F), "n": np.zeros((high * wide, 3), F), "near": np.zeros(high * wide, F), "part": np.full(high * wide, -1, np.int16), "lit": np.ones(high * wide, F)}
    out["c"][hit], out["n"][hit], out["near"][hit], out["part"][hit], out["lit"][hit] = np.clip(c * glow[:, None], 0, 1), n, 1 / (t[hit] - far + 60), which, glow
    q = s.head(p)
    for key, value in (("hx", q[0]), ("hy", q[1]), ("hz", q[2])):
        out[key] = np.zeros(high * wide, F)
        out[key][hit] = value
    return {k: a.reshape((high, wide) + a.shape[1:]) for k, a in out.items()}, names


def draw(s, wide):
    a, names = plates(s, wide)
    c, n, near, part, lit = a["c"], a["n"], a["near"], a["part"], a["lit"]
    h, w = part.shape
    unit = wide / SHAPE[0]
    rng = s.rng
    fig = part >= 0
    wobble = noise(rng, (h, w), 9 * unit)
    index = {name: i for i, name in enumerate(names)}
    has = lambda *which: np.isin(part, [index[k] for k in which if k in index])
    grown = has("hair", "beard", "moustache")
    # ---- Lines: the outline, where one thing ends and the next begins, and folds ----
    edge = np.zeros((h, w), bool)
    for axis in (0, 1):
        other = np.roll(part, 1, axis)
        edge |= (part != other) & (fig | (other >= 0))
    quiet = has("eye", "brows") | nd.binary_dilation(has("brows"), iterations=2) | nd.binary_dilation(has("eye"), iterations=2)
    outline = fig ^ nd.binary_erosion(fig)
    outline[[0, -1]] = outline[:, [0, -1]] = edge[[0, -1]] = edge[:, [0, -1]] = False
    seams = edge & ~outline & ~quiet
    lap = np.abs(nd.convolve1d(near, [1, -2, 1], 0)) + np.abs(nd.convolve1d(near, [1, -2, 1], 1))
    lap = lap / np.maximum(near, 1e-4)
    label, _ = nd.label((lap > .0035) & nd.binary_erosion(fig, iterations=2) & ~quiet, np.ones((3, 3)))
    steps = np.isin(label, np.unique(label[lap > .012])[1:]) & (label > 0)
    steps = nd.binary_closing(steps, np.ones((3, 3)), iterations=max(1, int(.7 * unit)))
    turn = nd.gaussian_filter(sum(np.abs(np.roll(n[..., i], 1, k) - np.roll(n[..., i], -1, k)) for i in range(3) for k in (0, 1)), .10 * unit)
    folds = without_crumbs(thin(turn, .62) & nd.binary_erosion(fig, iterations=2) & ~quiet & ~grown, int(3.5 * unit))
    ink = np.maximum(stroke(outline, 1.05 * unit, wobble), .90 * stroke(seams, .66 * unit, wobble))
    ink = np.maximum(ink, .92 * stroke(without_crumbs(steps, int(2 * unit)), .60 * unit, wobble))
    ink = np.maximum(ink, .55 * stroke(folds, .42 * unit, wobble))
    # What is dark and small was drawn with a pen: lashes, pupils, the mouth.
    sharp = c @ GREY
    small = nd.gaussian_filter(sharp, .95 * unit) - nd.gaussian_filter(sharp, .10 * unit)
    ink = np.maximum(ink, .95 * np.clip((small / np.maximum(sharp, .10) - .22) * 4.5, 0, 1) * (has("skin", "eye", "glasses", "pearls", "gold")))
    # ---- Washes ----
    dabs = paint(paint(c, max(3, int(1.1 * unit))), max(3, int(.7 * unit)))
    tone = dabs.max(-1)
    held = (np.floor(tone * 5) + nd.gaussian_filter((tone * 5 % 1 > .5).astype(F), .3 * unit)) / 5 + .1
    dabs = dabs * np.clip(1 + .45 * (held / np.maximum(tone, .02) - 1), .75, 1.3)[..., None]
    wash = np.clip(dabs, .01, 1) ** (.80 * (1 + .08 * noise(rng, (h, w), 14 * unit) + .05 * noise(rng, (h, w), 1.0 * unit)))[..., None]
    # Behind the sitter one broad wash, darker on the side of the light.
    yy, xx = np.mgrid[0:h, 0:w].astype(F)
    behind = colour(s.wash or ("#93a7b3" if s.silks else "#9fae93" if " " in s.name else "#c9ae7c"))
    oval = ((xx / w - .5) / .46) ** 2 + ((yy / h - .43) / .42) ** 2
    ragged = 1 - oval + .16 * noise(rng, (h, w), 12 * unit) + .06 * noise(rng, (h, w), 2.5 * unit)
    veil = np.clip(ragged * 5, 0, 1) * (.62 + .10 * noise(rng, (h, w), 9 * unit) + .22 * (s.side * (xx / w - .5) + .1))
    veil *= 1 - .45 * np.clip(1 - np.abs(ragged - .10) / .10, 0, 1) * -1
    ground = 1 - np.clip(veil, 0, 1)[..., None] * (1 - behind)
    # ---- Hatching: on the shadow side of the form, and hair as locks ----
    pitch = 1.45 * unit
    line = lambda phase, t: np.clip((t - np.abs((phase % 1) - .5) * 2) * pitch * .5 + .5, 0, 1) * np.clip(t * 12, 0, 1)
    dark = nd.gaussian_filter(1 - np.clip(lit, 0, 1.1), .3 * unit)
    way = (xx * .60 + yy * .80) / pitch + np.where(fig, 2.2 * n[..., 0] * s.side + 1.4 * n[..., 1], 0)
    cross = (xx * .84 - yy * .54) / pitch + np.where(fig, 1.6 * n[..., 0], 0)
    hatch = np.maximum(line(way, np.clip((dark - .34) * 1.3, 0, .40)), line(cross, np.clip((dark - .54) * 1.4, 0, .34))) * np.where(has("skin"), .50, .62) * ~grown
    drift = nd.gaussian_filter(noise(rng, (h, w), 11 * unit), 1.2 * unit)
    x, y, z = a["hx"] * s.part, a["hy"], a["hz"]
    around = np.arctan2(x - 2.4, y - 2.0)
    flow = np.where(y > 2, around * 9.5, x * 1.3 + z * .8)
    if s.style in ("back", "bun", "knot", "pony", "braid", "crew", "crop", "rim"):
        flow = np.arctan2(x, y + 3) * 11
    if s.style in ("bob", "fringe", "long"):
        flow = np.where(z > 2, x * 1.7, z * 1.2 + x * .9)
    flow = np.where(has("beard", "moustache"), x * 1.5 + y * .25 * np.sign(x), flow) + .55 * drift
    if s.style in ("curls", "afro"):
        flow = np.where(has("hair"), sc.bumps((a["hx"], y, z), 2.6 if s.style == "curls" else 1.7, 1 if s.style == "curls" else 2) * 3.0 + .5 * drift, flow)
    thick = np.clip(.10 + .62 * dark + .22 * drift, .03, .8)
    locks = np.clip((thick - np.abs((flow % 1) - .5) * 2) * 3.2, 0, 1)
    hatch = np.maximum(hatch, .62 * locks * grown)
    # ---- On paper; toward the bottom the drawing comes to an end ----
    grain = 1 + .020 * noise(rng, (h, w), .9 * unit) + .016 * noise(rng, (h, w), 7 * unit)
    out = np.where(fig[..., None], PAPER * wash, PAPER * ground)
    cover = np.clip(np.maximum(ink, hatch) * (.95 + .10 * noise(rng, (h, w), .8 * unit)), 0, 1)
    end = 1 - ((xx / w - .5) / .56) ** 2 * .5 - np.clip((yy / h - .80) / .20, 0, None) * 1.02 + .13 * noise(rng, (h, w), 10 * unit) + .025 * noise(rng, (h, w), 2.2 * unit)
    colour_ends, ink_ends = np.clip((end - .30) * 2.6, 0, 1), np.clip((end - .10) * 4, 0, 1)
    alpha = np.where(fig, np.maximum(colour_ends, cover * ink_ends), np.clip(ragged * 5, 0, 1) * colour_ends)
    # The outline has to stay where the wash behind it has ended.
    alpha = np.maximum(alpha, cover * ink_ends)
    out = out * grain[..., None] * (1 - cover * ink_ends)[..., None] + INK * (cover * ink_ends)[..., None]
    return Image.fromarray((np.dstack([np.clip(out, 0, 1), np.clip(alpha, 0, 1)]) * 255 + .5).astype(np.uint8), "RGBA")


def sitters():
    read = lambda file: json.loads(re.sub(r"^\s*//.*$", "", open(f"{ROOT}/data/{file}.json", encoding="utf-8").read(), flags=re.M))
    faces, stables = read("faces"), read("trainers")
    # A rider sits in the silks of the stable that puts them up most; the others in those of the stables without a rider of their own.
    colours = lambda t: (t["silks"]["main"], t["silks"]["second"], t["silks"]["pattern"])
    rides = {t["jockey"]: colours(t) for t in stables if t.get("jockey")}
    free = iter([colours(t) for t in stables if not t.get("jockey")])
    for one in read("jockeys"):
        faces[one["name"]]["silks"] = rides.get(one["name"]) or next(free)
    return {file_of(name): (name, look) for name, look in faces.items()}


def make(key, out, wide):
    name, look = sitters()[key]
    draw(Sitter(name, look), wide).resize((256, 320), Image.LANCZOS).save(f"{out}/{key}.webp", quality=90, method=6)
    return key


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("names", nargs="*"); a.add_argument("--out", default=f"{ROOT}/assets/prints/faces"); a.add_argument("--small", action="store_true", help="a quick look")
    o = a.parse_args()
    names = o.names or list(sitters())
    os.makedirs(o.out, exist_ok=True)
    with ProcessPoolExecutor(5) as presses:
        for done in presses.map(make, names, [o.out] * len(names), [320 if o.small else 624] * len(names)):
            print(done, end=" ", flush=True)
    print()


if __name__ == "__main__":
    main()
