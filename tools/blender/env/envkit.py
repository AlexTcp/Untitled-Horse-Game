"""Shared kit for the environment models (Blender 4.0): shapes, soft occlusion and glTF export.

Everything is written in the game's axes, in metres: x to the right, y up, z towards the front, which is the side the
viewer stands on. Blender's own axes appear only in `to_blender`.

A `Part` becomes one node of the model. Its shapes choose their own normals: a bevelled block keeps the flat normals of
its sides, so the bevel reads as a soft rounded edge and costs no extra vertices. `write` works out how much sky each
corner sees, puts it into COLOR_0 together with the tone the script gave, exports the .glb and prints its size.

Tones multiply the material's colour the way the eye would: 0.8 is four fifths as bright on screen.
"""
import math
import os
import random
import sys
from contextlib import contextmanager

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import tessellate_polygon

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "assets", "models", "env")

# Base colour, roughness, metallic. One table for the whole kit: a name means the same surface in every file.
MATERIALS = {
    # Painted timber and iron
    "Wood": ("#7A5233", 0.80, 0.0),
    "Trim": ("#F3E9D2", 0.62, 0.0),
    "Iron": ("#1F3D2B", 0.45, 0.0),
    "Seat": ("#3E6B47", 0.60, 0.0),
    "Roof": ("#6E1F2B", 0.72, 0.0),
    "Door": ("#2F5C3F", 0.58, 0.0),
    "Siding": ("#AD7C50", 0.85, 0.0),
    "Bunting": ("#FFFFFF", 0.85, 0.0),
    # Starting gate
    "Frame": ("#1F3D2B", 0.42, 0.0),
    "Pad": ("#6E1F2B", 0.48, 0.0),
    "Rubber": ("#2B2622", 0.90, 0.0),
    "Steel": ("#6B6A64", 0.42, 0.55),
    # Track furniture
    "Rail": ("#F8F4EA", 0.38, 0.0),
    "StripeA": ("#A32C33", 0.50, 0.0),
    "StripeB": ("#F6EFDF", 0.50, 0.0),
    "Plate": ("#F3E9D2", 0.55, 0.0),
    "Panel": ("#12261B", 0.55, 0.0),
    "Mirror": ("#DDE6E8", 0.06, 1.0),
    "Brass": ("#B8893B", 0.32, 0.65),
    # Ground and plants
    "Dirt": ("#A47C56", 0.95, 0.0),
    "Soil": ("#5A4030", 0.95, 0.0),
    "Stone": ("#C9BCA2", 0.85, 0.0),
    "Leaf": ("#7D9F54", 0.85, 0.0),
    "Hedge": ("#5E8A4C", 0.85, 0.0),
    "Bark": ("#7B6551", 0.92, 0.0),
    "Petal": ("#FFFFFF", 0.75, 0.0),
    # Barn
    "Straw": ("#DDBB6C", 0.92, 0.0),
    "Leather": ("#5B3320", 0.50, 0.0),
    "Cloth": ("#F3E9D2", 0.90, 0.0),
    "Glass": ("#F6E7C2", 0.12, 0.0),
    "Flame": ("#FFC766", 0.60, 0.0),
}
TWO_SIDED = set()

UP = Vector((0, 1, 0))
SHADE = (0.40, 0.375, 0.415)  # what a fully hidden corner is multiplied by: dark, a little cool


# ---------------------------------------------------------------------------------------------------- small helpers

def linear(c):
    """One sRGB channel to linear light."""
    c = max(0.0, min(1.0, c))
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def rgb(code):
    """'#RRGGBB' to three numbers from 0 to 1, still sRGB: right for a tone on a white material."""
    return tuple(int(code[i:i + 2], 16) / 255 for i in (1, 3, 5))


def as_tone(tone):
    return (tone, tone, tone) if isinstance(tone, (int, float)) else tuple(tone[:3])


def times(a, b):
    return tuple(x * y for x, y in zip(as_tone(a), as_tone(b)))


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(as_tone(a), as_tone(b)))


def vary(rng, value=0.06, warmth=0.02, base=1.0):
    """A tone a little darker than `base` and a little warmer or cooler: no two boards are quite alike."""
    v = 1.0 - rng.random() * value
    w = (rng.random() - 0.5) * 2 * warmth
    return times(base, (min(1.0, v + w), v, min(1.0, v - w)))


def lerp(a, b, t):
    return a + (b - a) * t


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def polar(radius, degrees):
    a = math.radians(degrees)
    return radius * math.cos(a), radius * math.sin(a)


def arc(cx, cy, rx, ry, start, end, steps):
    """Points on an ellipse, from `start` to `end` degrees, both included."""
    out = []
    for i in range(steps + 1):
        a = math.radians(start + (end - start) * i / steps)
        out.append((cx + rx * math.cos(a), cy + ry * math.sin(a)))
    return out


def turned(x=0.0, y=0.0, z=0.0):
    """Rotation in degrees, applied z, then x, then y (Godot's order)."""
    return (Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(x), 4, "X")
            @ Matrix.Rotation(math.radians(z), 4, "Z"))


def newell(points):
    """Unit normal of a polygon given anticlockwise as seen from outside (zero when it has no area)."""
    n = Vector((0, 0, 0))
    for i, a in enumerate(points):
        b = points[(i + 1) % len(points)]
        n.x += (a.y - b.y) * (a.z + b.z)
        n.y += (a.z - b.z) * (a.x + b.x)
        n.z += (a.x - b.x) * (a.y + b.y)
    return n.normalized() if n.length > 1e-12 else Vector((0, 0, 0))


def outline_normals(points, closed, crease=38.0):
    """For each edge of a 2D line its outward normal at the start and at the end.

    Outward is to the right of the direction of travel, so a closed outline runs anticlockwise.
    Corners sharper than `crease` degrees stay sharp."""
    count = len(points) if closed else len(points) - 1
    flat = []
    for i in range(count):
        a, b = points[i], points[(i + 1) % len(points)]
        n = Vector((b[1] - a[1], a[0] - b[0]))
        flat.append(n.normalized() if n.length > 1e-9 else Vector((0, 0)))
    limit = math.cos(math.radians(crease))
    out = []
    for i in range(count):
        ends = []
        for j in (i - 1, i + 1):
            if not closed and (j < 0 or j >= count):
                ends.append(flat[i])
                continue
            other = flat[j % count]
            soft = other.dot(flat[i]) >= limit
            ends.append((flat[i] + other).normalized() if soft else flat[i])
        out.append((ends[0], ends[1]))
    return out


# ------------------------------------------------------------------------------------------------------------ shapes

class Face:
    __slots__ = ("points", "normals", "mat", "tones", "uvs", "sheet", "open")

    def __init__(self, points, normals, mat, tones, uvs, sheet, is_open):
        self.points, self.normals, self.mat, self.tones = points, normals, mat, tones
        self.uvs, self.sheet, self.open = uvs, sheet, is_open


class Part:
    """One node of a model. `pivot` is its origin in the file (a door's hinge, say); shapes are given in file space."""

    def __init__(self, name, pivot=(0, 0, 0)):
        self.name, self.pivot = name, Vector(pivot)
        self.faces = []
        self._stack = [Matrix.Identity(4)]
        self._sheets = 0

    @contextmanager
    def at(self, position=(0, 0, 0), turn=(0, 0, 0), scale=(1, 1, 1)):
        """Place the shapes made inside the `with` block. A negative scale mirrors them properly."""
        move = Matrix.Translation(Vector(position)) @ turned(*turn) @ Matrix.Diagonal((*scale, 1))
        self._stack.append(self._stack[-1] @ move)
        try:
            yield self
        finally:
            self._stack.pop()

    def both_sides(self):
        """Yield once as is and once mirrored in x: `for _ in part.both_sides(): ...`."""
        for sign in (1, -1):
            with self.at(scale=(sign, 1, 1)):
                yield sign

    def face(self, points, mat, normals=None, tone=1.0, uvs=None, sheet=0, unshaded=False):
        """A polygon, anticlockwise from outside. tone: one for all corners or a list with one each."""
        m = self._stack[-1]
        basis = m.to_3x3()
        pts = [m @ Vector(p) for p in points]
        tones = [as_tone(t) for t in tone] if isinstance(tone, list) else [as_tone(tone)] * len(pts)
        if normals is None:
            nrm = None
        else:
            turn = basis.inverted_safe().transposed()
            nrm = [(turn @ Vector(n)).normalized() for n in normals]
        uvs = list(uvs) if uvs else None
        if basis.determinant() < 0:
            pts.reverse()
            tones = tones[::-1]
            nrm = nrm[::-1] if nrm else None
            uvs = uvs[::-1] if uvs else None
        true = newell(pts)
        if true.length < 0.5:
            return
        self.faces.append(Face(pts, nrm or [true] * len(pts), mat, tones, uvs, sheet, unshaded))

    def new_sheet(self):
        """An id that keeps a face from being welded to others at the same place (the back of a flag)."""
        self._sheets += 1
        return self._sheets

    # -- straight timber ------------------------------------------------------------------------------------------

    def box(self, x, y, z, mat, bevel=0.0, skip="", tone=1.0, along=None):
        """A block from x[0] to x[1] and so on. skip hides sides: "xyz" the low ones, "XYZ" the high ones.
        along="x" bevels only the edges that run along x."""
        corners = [Vector((x[i & 1], y[(i >> 1) & 1], z[(i >> 2) & 1])) for i in range(8)]
        self.block(corners, mat, bevel, skip, tone, along)

    def beam(self, a, b, width, height, mat, bevel=0.0, ends="", up=(0, 1, 0), tone=1.0, skip="", along="z",
             taper=1.0):
        """A timber from a to b. ends: "a", "b" or "ab" shows that end. width is across, height along `up`.
        skip hides long sides: x and X across, y below, Y above."""
        a, b = Vector(a), Vector(b)
        axis = (b - a).normalized()
        side = Vector(up).cross(axis)
        if side.length < 1e-4:
            side = Vector((1, 0, 0)).cross(axis)
            if side.length < 1e-4:
                side = Vector((0, 0, 1))
        side.normalize()
        top = axis.cross(side)
        corners = []
        for i in range(8):
            k = taper if i & 4 else 1.0
            corners.append((b if i & 4 else a) + side * (width / 2 * k * (1 if i & 1 else -1))
                           + top * (height / 2 * k * (1 if i & 2 else -1)))
        hidden = skip + ("" if "a" in ends else "z") + ("" if "b" in ends else "Z")
        self.block(corners, mat, bevel, hidden, tone, along if ends else None)

    def block(self, c, mat, bevel=0.0, skip="", tone=1.0, along=None):
        """Any six-sided solid. Corner i has bit 0 for x, bit 1 for y and bit 2 for z."""
        def shown(axis, side):
            return "xyz"[axis] not in skip if side == 0 else "XYZ"[axis] not in skip

        def cut(a, b):
            return bevel > 0 and (along is None or "xyz"[3 - a - b] in along)

        def bit(i, axis):
            return (i >> axis) & 1

        def step(i, axis):
            d = c[i ^ (1 << axis)] - c[i]
            length = d.length
            return d * (min(bevel, length * 0.45) / length) if length > 1e-9 else d

        def corner(axis, i):
            p = c[i].copy()
            for b in range(3):
                if b != axis and cut(axis, b) and shown(b, bit(i, b)):
                    p += step(i, b)
            return p

        normal = {}
        for a in range(3):
            b, d = (a + 1) % 3, (a + 2) % 3
            for s in (0, 1):
                base = s << a
                loop = [base, base | 1 << b, base | 1 << b | 1 << d, base | 1 << d]
                if s == 0:
                    loop.reverse()
                n = newell([c[i] for i in loop])
                normal[a, s] = n
                if not shown(a, s):
                    continue
                points = []
                for k, i in enumerate(loop):
                    nick = cut(b, d) and not cut(a, b) and not cut(a, d) and shown(b, bit(i, b)) and shown(d, bit(i, d))
                    if nick:
                        for other in (loop[k - 1], loop[(k + 1) % 4]):
                            points.append(c[i] + step(i, b if (other ^ i) == 1 << b else d))
                    else:
                        points.append(corner(a, i))
                self.face(points, mat, [n] * len(points), tone)
        for a, b in ((0, 1), (1, 2), (0, 2)):
            if not cut(a, b):
                continue
            d = 3 - a - b
            for sa in (0, 1):
                for sb in (0, 1):
                    if not (shown(a, sa) and shown(b, sb)):
                        continue
                    i0 = sa << a | sb << b
                    i1 = i0 | 1 << d
                    na, nb = normal[a, sa], normal[b, sb]
                    self._facing([corner(a, i0), corner(a, i1), corner(b, i1), corner(b, i0)], mat,
                                 [na, na, nb, nb], na + nb, tone)
        if cut(0, 1) and cut(1, 2) and cut(0, 2):
            for i in range(8):
                if all(shown(a, bit(i, a)) for a in range(3)):
                    ns = [normal[a, bit(i, a)] for a in range(3)]
                    self._facing([corner(a, i) for a in range(3)], mat, ns, ns[0] + ns[1] + ns[2], tone)

    def _facing(self, points, mat, normals, towards, tone, uvs=None, sheet=0):
        """A face turned so that it looks towards the given direction."""
        points = [Vector(p) for p in points]
        if newell(points).dot(towards) < 0:
            points, normals = points[::-1], normals and normals[::-1]
            tone = tone[::-1] if isinstance(tone, list) else tone
            uvs = uvs[::-1] if uvs else None
        self.face(points, mat, normals, tone, uvs, sheet)

    def skin(self, rows, mat, tone=1.0):
        """Flat panels between lines of points: the lowest line first, each running left to right as seen from
        outside. tone may be a list with one for each strip."""
        for j, (low, high) in enumerate(zip(rows, rows[1:])):
            for i in range(len(low) - 1):
                self.face([low[i], low[i + 1], high[i + 1], high[i]], mat, None,
                          tone[j] if isinstance(tone, list) else tone)

    def quad(self, points, mat, tone=1.0, uv=False, sheet=0):
        """Four corners: bottom left, bottom right, top right, top left as seen from the front."""
        self.face(points, mat, None, tone, [(0, 0), (1, 0), (1, 1), (0, 1)] if uv else None, sheet)

    # -- swept and turned shapes ----------------------------------------------------------------------------------

    def sweep(self, path, section, mat, up=(0, 1, 0), closed=False, ring=True, ends="", tone=1.0, crease=38.0,
              scales=None, hide=()):
        """Carry a 2D section (points (across, up), anticlockwise as seen looking back along the path) down a path.

        ring: the section is a closed outline. closed: the path is a loop. scales: a factor per path point.
        hide: numbers of section edges to leave out. Corners of the path are mitred."""
        pts = [Vector(p) for p in path]
        n = len(pts)
        dirs = [(pts[(i + 1) % n] - pts[i]).normalized() for i in range(n if closed else n - 1)]
        side = Vector(up).cross(dirs[0])
        if side.length < 1e-4:
            side = Vector((1, 0, 0)) if abs(dirs[0].x) < 0.9 else Vector((0, 0, 1))
        side = (side - dirs[0] * side.dot(dirs[0])).normalized()
        sides = [side]
        for i in range(1, len(dirs)):  # carry the frame along without twisting it
            turn = dirs[i - 1].rotation_difference(dirs[i])
            s = turn @ sides[-1]
            sides.append((s - dirs[i] * s.dot(dirs[i])).normalized())
        if closed:
            back = dirs[-1].rotation_difference(dirs[0]) @ sides[-1]
            slip = math.atan2(back.cross(sides[0]).dot(dirs[0]), back.dot(sides[0]))
            sides = [Matrix.Rotation(slip * i / len(sides), 3, dirs[i]) @ s for i, s in enumerate(sides)]
        scales = scales or [1.0] * n
        rows = []  # for every path point its section points, and the frame of the leg that starts there
        for i in range(n):
            leg = i if (closed or i < n - 1) else n - 2
            before = (i - 1) % n if closed else max(0, i - 1)
            d, s = dirs[leg], sides[leg]
            t = d.cross(s)
            plane = (dirs[before] + d) if (closed or 0 < i < n - 1) else d
            row = []
            for u, v in section:
                off = (s * u + t * v) * scales[i]
                if plane.length > 0.2 and abs(d.dot(plane)) > 1e-6:
                    off = off - d * (off.dot(plane) / d.dot(plane))
                row.append(pts[i] + off)
            rows.append((row, s, t, d))
        edge_normals = outline_normals(section, ring, crease)
        m = len(section)
        for i in range(n if closed else n - 1):
            (row, s, t, d), j = rows[i], (i + 1) % n
            after, s2, t2, d2 = rows[j]
            last = not closed and i == n - 2
            for e, (na, nb) in enumerate(edge_normals):
                if e in hide:
                    continue
                k = (e + 1) % m
                here = [s * v.x + t * v.y for v in (na, nb)]
                there = here if last else [s2 * v.x + t2 * v.y for v in (na, nb)]
                # Around a gentle bend the normals blend from leg to leg; a sharp corner keeps each leg's own.
                gentle = d.dot(d2) > 0.72
                before = dirs[(i - 1) % n] if (closed or i > 0) else d
                start = here
                if before.dot(d) > 0.72 and (closed or i > 0):
                    ps, pt = sides[(i - 1) % n], dirs[(i - 1) % n].cross(sides[(i - 1) % n])
                    start = [(h + ps * v.x + pt * v.y).normalized() for h, v in zip(here, (na, nb))]
                end = [(h + q).normalized() for h, q in zip(here, there)] if gentle else here
                tones = tone(i, e) if callable(tone) else tone
                self._facing([row[e], row[k], after[k], after[e]], mat, [start[0], start[1], end[1], end[0]],
                             here[0] + here[1], tones)
        for name, index, sign in (("a", 0, -1), ("b", n - 1, 1)):
            if name in ends and not closed:
                row, _, _, d = rows[index]
                t = tone(index, 0) if callable(tone) else tone
                self._facing(list(row), mat, [d * sign] * m, d * sign, t if not isinstance(t, list) else t[0])

    def tube(self, path, radius, mat, sides=6, ends="", tone=1.0, closed=False, up=(0, 1, 0), spin=0.0, scales=None):
        """A round bar."""
        section = [polar(radius, spin + 360 * i / sides) for i in range(sides)]
        self.sweep(path, section, mat, up, closed, True, ends, tone, 100.0, scales)

    def strap(self, path, width, thickness, mat, up=(0, 1, 0), ends="ab", tone=1.0, closed=False):
        """A flat band: width across, thin along `up`."""
        w, t = width / 2, thickness / 2
        self.sweep(path, [(-w, -t), (w, -t), (w, t), (-w, t)], mat, up, closed, True, ends, tone)

    def lathe(self, profile, mat, segments=8, crease=35.0, span=(0, 360), tone=1.0, squash=(1.0, 1.0)):
        """Turn a line of (radius, height) points, listed from the bottom up, about the y axis.
        span: only part of the circle, in degrees from +x towards -z. tone may be a function of (height, degrees)."""
        full = abs(span[1] - span[0]) >= 359.9
        angles = [span[0] + (span[1] - span[0]) * i / segments for i in range(segments + 1)]
        normals = outline_normals([(r, y) for r, y in profile], False, crease)

        def spot(r, y, a):
            c, s = polar(1.0, angles[a % segments if full else a])
            return Vector((r * c * squash[0], y, -r * s * squash[1]))

        def lean(n, a):
            c, s = polar(1.0, angles[a % segments if full else a])
            return Vector((n.x * c / squash[0], n.y, -n.x * s / squash[1])).normalized()

        for i, (na, nb) in enumerate(normals):
            (r0, y0), (r1, y1) = profile[i], profile[i + 1]
            for a in range(segments):
                pts, nrm, tones = [], [], []
                for r, y, n, k in ((r0, y0, na, a), (r0, y0, na, a + 1), (r1, y1, nb, a + 1), (r1, y1, nb, a)):
                    if r < 1e-6 and k == a + 1:
                        continue
                    pts.append(spot(r, y, k))
                    if r < 1e-6:  # the tip of a cone leans the way its facet does
                        mid = (lean(n, a) + lean(n, a + 1))
                        nrm.append(mid.normalized() if mid.length > 1e-6 else Vector((0, 1 if n.y >= 0 else -1, 0)))
                    else:
                        nrm.append(lean(n, k))
                    tones.append(as_tone(tone(y, angles[k]) if callable(tone) else tone))
                if len(pts) >= 3:
                    self.face(pts, mat, nrm, tones)

    def ball(self, centre, radius, mat, segments=8, rings=5, tone=1.0, squash=1.0):
        profile = [(radius * math.sin(math.pi * i / rings), -radius * squash * math.cos(math.pi * i / rings))
                   for i in range(rings + 1)]
        profile[0], profile[-1] = (0.0, profile[0][1]), (0.0, profile[-1][1])
        with self.at(centre):
            self.lathe(profile, mat, segments, 180.0, tone=tone)

    # -- flat shapes with an outline ------------------------------------------------------------------------------

    def plate(self, outline, z, mat, back=True, front=True, edge=True, crease=38.0, tone=1.0, edge_mat=None, hide=()):
        """A board cut to an outline (x, y), anticlockwise from the front, reaching from z[0] to z[1].
        hide: numbers of outline edges without a side (they meet another part)."""
        z0, z1 = z
        flat = [Vector((x, y, 0)) for x, y in outline]
        triangles = [(0, 1, 2)] if len(outline) == 3 else tessellate_polygon([flat])
        convex = all((flat[(i + 1) % len(flat)] - p).cross(flat[(i + 2) % len(flat)] - flat[(i + 1) % len(flat)]).z >= -1e-9
                     for i, p in enumerate(flat))
        loops = [tuple(range(len(outline)))] if convex else triangles
        for loop in loops:
            for level, sign, wanted in ((z1, 1, front), (z0, -1, back)):
                if wanted:
                    self._facing([Vector((*outline[i], level)) for i in loop], mat,
                                 [Vector((0, 0, sign))] * len(loop), Vector((0, 0, sign)), tone)
        if edge:
            for i, (na, nb) in enumerate(outline_normals(outline, True, crease)):
                if i in hide:
                    continue
                a, b = outline[i], outline[(i + 1) % len(outline)]
                ns = [Vector((n.x, n.y, 0)) for n in (na, nb, nb, na)]
                self._facing([Vector((*a, z1)), Vector((*b, z1)), Vector((*b, z0)), Vector((*a, z0))],
                             edge_mat or mat, ns, ns[0] + ns[1], tone)

    def ribbon(self, inner, outer, z, mat, back=True, inside=True, outside=True, ends="", tone=1.0, inside_mat=None,
               crease=50.0):
        """A curved board between two lines of (x, y) points with the same count, from z[0] to z[1]."""
        z0, z1 = z
        n = len(inner)
        for i in range(n - 1):
            quad = [inner[i], outer[i], outer[i + 1], inner[i + 1]]
            for level, sign, wanted in ((z1, 1, True), (z0, -1, back)):
                if wanted:
                    self._facing([Vector((*p, level)) for p in quad], mat, [Vector((0, 0, sign))] * 4,
                                 Vector((0, 0, sign)), tone)
        for line, other, wanted, material in ((inner, outer, inside, inside_mat or mat), (outer, inner, outside, mat)):
            if not wanted:
                continue
            for i, pair in enumerate(outline_normals(line, False, crease)):
                away = Vector((line[i][0] + line[i + 1][0] - other[i][0] - other[i + 1][0],
                               line[i][1] + line[i + 1][1] - other[i][1] - other[i + 1][1], 0))
                ns = [Vector((v.x, v.y, 0)) for v in pair]
                if (ns[0] + ns[1]).dot(away) < 0:
                    ns = [-v for v in ns]
                a, b = line[i], line[i + 1]
                self._facing([Vector((*a, z1)), Vector((*b, z1)), Vector((*b, z0)), Vector((*a, z0))], material,
                             [ns[0], ns[1], ns[1], ns[0]], ns[0] + ns[1], tone)
        for name, i, j in (("a", 0, 1), ("b", n - 1, n - 2)):
            if name in ends:
                pts = [Vector((*inner[i], z0)), Vector((*outer[i], z0)), Vector((*outer[i], z1)), Vector((*inner[i], z1))]
                away = Vector((inner[i][0] - inner[j][0], inner[i][1] - inner[j][1], 0)).normalized()
                self._facing(pts, mat, [away] * 4, away, tone)

    def grid(self, spot, nu, nv, mat, wrap=False, tone=1.0, flip=False, uvs=False, sheet=0, normal=None, skip=None):
        """A smooth surface through spot(u, v), u and v from 0 to 1. It faces the side from which u runs right and
        v runs up. tone may be a function of (u, v); normal(u, v) replaces the normals worked out from the shape."""
        columns = nu if wrap else nu + 1
        pts = [[Vector(spot(i / nu, j / nv)) for i in range(columns)] for j in range(nv + 1)]
        sums = [[Vector((0, 0, 0)) for _ in range(columns)] for _ in range(nv + 1)]
        cells = []
        for j in range(nv):
            for i in range(nu):
                if skip and skip(i, j):
                    continue
                k = (i + 1) % columns
                ids = [(j, i), (j, k), (j + 1, k), (j + 1, i)]
                if flip:
                    ids.reverse()
                p = [pts[a][b] for a, b in ids]
                weight = (p[2] - p[0]).cross(p[3] - p[1])
                for a, b in ids:
                    sums[a][b] += weight
                cells.append((ids, i, j))
        seen = {}
        for j in range(nv + 1):  # corners at the same place share a normal (the pole of a dome)
            for i in range(columns):
                key = tuple(round(x, 5) for x in pts[j][i])
                seen.setdefault(key, []).append((j, i))
        for group in seen.values():
            if len(group) > 1:
                total = sum((sums[j][i] for j, i in group), Vector((0, 0, 0)))
                for j, i in group:
                    sums[j][i] = total
        for ids, i0, j0 in cells:
            ns, ts, uv = [], [], []
            for a, b in ids:
                u = (i0 + 1) / nu if (wrap and b == 0 and i0 == nu - 1) else b / nu
                v = a / nv
                n = Vector(normal(u, v)) if normal else sums[a][b]
                ns.append(n.normalized() if n.length > 1e-12 else Vector((0, 1, 0)))
                ts.append(as_tone(tone(u, v) if callable(tone) else tone))
                uv.append((u, v))
            points, keep = [], []
            for k, (a, b) in enumerate(ids):
                if all((pts[a][b] - q).length > 1e-6 for q in points):
                    points.append(pts[a][b])
                    keep.append(k)
            if len(points) >= 3:
                self.face(points, mat, [ns[k] for k in keep], [ts[k] for k in keep],
                          [uv[k] for k in keep] if uvs else None, sheet)

    def cushion(self, x, y, z, mat, cells=(4, 4), swell=0.02, edge=0.12, tone=1.0, seam=0.86, back=False):
        """A padded panel facing +z: x and y give its outline, z its back and the front of its edge roll."""
        z0, z1 = z

        def stops(n, size):
            e = min(0.45, edge / size)
            inner = [e + (1 - 2 * e) * i / (n - 2) for i in range(n - 1)]
            return [0.0] + inner + [1.0]

        us, vs = stops(cells[0], x[1] - x[0]), stops(cells[1], y[1] - y[0])

        def spot(u, v):
            i, j = round(u * cells[0]), round(v * cells[1])
            rim = i in (0, cells[0]) or j in (0, cells[1])
            a, b = us[i], vs[j]
            puff = swell * math.sin(math.pi * a) ** 0.5 * math.sin(math.pi * b) ** 0.5 if not rim else 0
            return lerp(x[0], x[1], a), lerp(y[0], y[1], b), z0 if rim else z1 + puff

        def shade(u, v):
            rim = round(u * cells[0]) in (0, cells[0]) or round(v * cells[1]) in (0, cells[1])
            return times(tone, seam if rim else 1.0)

        self.grid(spot, cells[0], cells[1], mat, tone=shade)
        if back:
            self.quad([(x[1], y[0], z0), (x[0], y[0], z0), (x[0], y[1], z0), (x[1], y[1], z0)], mat, times(tone, seam))

    # -- plants ---------------------------------------------------------------------------------------------------

    def blossom(self, rng, centre, facing, size, colour, petals=5):
        """One small flower head: a shallow dome whose edge dips into the leaves. colour: '#RRGGBB'."""
        n = Vector(facing).normalized()
        side = n.orthogonal().normalized()
        other = n.cross(side)
        size *= 0.80 + 0.40 * rng.random()
        centre = Vector(centre)
        tone = vary(rng, 0.18, 0.02, rgb(colour))
        start = rng.random() * 360
        rim = [polar(size * (0.90 + 0.20 * rng.random()), start + 360 * i / petals) for i in range(petals)]
        points = [centre + side * a + other * b - n * size * 0.30 for a, b in rim]
        top = centre + n * size * 0.28
        for i in range(petals):
            a, b = points[i], points[(i + 1) % petals]
            lean = [((q - centre) / size * 0.6 + n).normalized() for q in (a, b)]
            self._facing([a, b, top], "Petal", [lean[0], lean[1], n], n, [times(tone, 0.80), times(tone, 0.80), tone])

    def flower_dome(self, rng, centre, radius, height, count, colours, size=0.06, petals=5, sides=9):
        """A mound of leaves set with flowers. Neighbouring flowers tend to share a colour."""
        cx, cy, cz = centre
        bump = [[rng.uniform(0.92, 1.10) for _ in range(sides)] for _ in range(4)]
        levels = [(0.86, -0.16), (1.0, 0.22), (0.80, 0.68), (0.0, 1.0)]

        def spot(u, v):
            j, i = round(v * 3), round(u * sides) % sides
            r, h = levels[j]
            c, s = polar(radius * r * bump[j][i], -360 * i / sides)
            return cx + c, cy + height * h * (bump[j][i] if j else 1), cz + s

        self.grid(spot, sides, 3, "Leaf", wrap=True, tone=lambda u, v: 0.52 + 0.30 * smooth(v * 1.6))
        phase = [rng.random() * 6.3 for _ in range(3)]
        for i in range(count):
            up = 1 - (i + 0.5) / count * 0.99
            c, s = polar(math.sqrt(1 - up * up), i * 137.5 + rng.uniform(-34, 34))
            drift = math.sin(3.1 * c + phase[0]) + math.sin(3.7 * s + phase[1]) + rng.uniform(-0.8, 0.8)
            colour = colours[int((drift + 2.8) / 5.6 * len(colours) * 0.999) % len(colours)]
            out = rng.uniform(0.97, 1.07)
            self.blossom(rng, (cx + c * radius * out, cy + up * height * out, cz + s * radius * out),
                         (c, up * radius / height + 0.25, s), size, colour, petals)

    # -- numbers --------------------------------------------------------------------------------------------------

    def triangles(self):
        return sum(len(f.points) - 2 for f in self.faces)

    def paint(self, change):
        """Give every corner a new tone: change(point, normal, tone, material) returns it."""
        for f in self.faces:
            f.tones = [as_tone(change(p, n, t, f.mat)) for p, n, t in zip(f.points, f.normals, f.tones)]


# ------------------------------------------------------------------------------------------------------------- roofs

def courses(part, rng, height, x0, x1, count, cell, step=0.045, tone=1.0):
    """Slates laid in stepped courses on a slope. Local x runs along the eave, y up the slope, z out of it.
    x0 and x1 give the ends of a course as functions of the distance up the slope."""
    for i in range(count):
        v0, v1 = height * i / count, height * (i + 1) / count
        a0, a1, b0, b1 = x0(v0), x0(v1), x1(v0), x1(v1)
        if max(b0 - a0, b1 - a1) < 0.05:
            continue
        b0, b1 = max(a0, b0), max(a1, b1)
        n = max(1, round(max(b0 - a0, b1 - a1) / cell))
        cuts = [0.0] + [(j + (0.5 if i % 2 else 0.0)) / n for j in range(0 if i % 2 else 1, n)] + [1.0]
        for s0, s1 in zip(cuts, cuts[1:]):
            part.face([(lerp(a0, b0, s0), v0, step), (lerp(a0, b0, s1), v0, step), (lerp(a1, b1, s1), v1, 0.0),
                       (lerp(a1, b1, s0), v1, 0.0)], "Roof", tone=vary(rng, 0.13, 0.025, tone))
        if b0 - a0 > 0.05:
            part.face([(a0, v0, -0.02), (b0, v0, -0.02), (b0, v0, step), (a0, v0, step)], "Roof", tone=times(tone, 0.55))


def lean(pitch):
    """The turn about x that lays a local xy plane on a roof slope of this pitch."""
    return -(90 - math.degrees(math.atan(pitch)))


def cupola(part, rng, at, r, sink, louvres=3):
    """A louvred ventilator astride a ridge: `at` is the ridge under its middle, r half its width and `sink` how far its
    walls go down into the roof. Returns the height of its tip."""
    x, ridge, z = at
    y0, y1 = ridge + 0.38 * r / 0.72, ridge + 1.15 * r / 0.72
    with part.at((x, 0, z)):
        part.box((-r, r), (ridge - sink, y0 - 0.10 * r), (-r, r), "Trim", 0.0, "yY")
        part.box((-r * 1.11, r * 1.11), (y0 - 0.14 * r, y0), (-r * 1.11, r * 1.11), "Trim", 0.0, "")
        for turn in range(4):
            with part.at((0, 0, 0), (0, 90 * turn, 0)):
                part.box((-r, -r * 0.82), (y0, y1), (r * 0.82, r), "Trim", 0.0, "yYz")
                h, a, b = (y1 - y0) / louvres, r * 0.86, r * 0.96
                for i in range(louvres):
                    y = y0 + i * h
                    part.face([(-a, y, b), (a, y, b), (a, y + h, b * 0.83), (-a, y + h, b * 0.83)], "Seat", tone=[1.0, 1.0, 0.66, 0.66])
                    part.face([(-a, y + h, b), (-a, y + h, b * 0.83), (a, y + h, b * 0.83), (a, y + h, b)], "Seat", tone=0.45)
        part.box((-r * 1.3, r * 1.3), (y1, y1 + 0.12 * r), (-r * 1.3, r * 1.3), "Trim", 0.0, "Y")
        levels = [(r * 1.30, 0.12), (r * 0.62, 0.72), (r * 0.26, 1.55), (0.05, 2.42)]     # a bell-cast hipped roof
        for (ra, ya), (rb, yb) in zip(levels, levels[1:]):
            for turn in range(4):
                with part.at((0, y1, 0), (0, 90 * turn, 0)):
                    part.face([(-ra, ya * r, ra), (ra, ya * r, ra), (rb, yb * r, rb), (-rb, yb * r, rb)], "Roof", tone=vary(rng, 0.10, 0.02))
        tip = y1 + 2.36 * r
        with part.at((0, tip, 0)):
            part.lathe([(0.07, 0.0), (0.11, 0.08), (0.05, 0.16), (0.03, 0.24)], "Trim", 6, 60)
    return tip + 0.22


# --------------------------------------------------------------------------------------------------------- occlusion

def _hemisphere(count):
    """Directions about +z, spread so that each stands for the same share of the light."""
    golden = math.pi * (3 - math.sqrt(5))
    out = []
    for i in range(count):
        r = math.sqrt((i + 0.5) / count)
        out.append((r * math.cos(i * golden), r * math.sin(i * golden), math.sqrt(max(0.0, 1 - r * r))))
    return out


def occlusion(parts, reach=1.6, tile=0.0, floor=True, rays=64, extra=()):
    """How open every corner is, 1 in the open and 0 when hidden: a list per part, face and corner.

    tile: the piece repeats at this step along x, so its neighbours cast shade as well and seams match.
    extra: further parts that stand beside the piece in the game, for shade only."""
    points, polygons = [], []

    def add(part, shift):
        for f in part.faces:
            first = len(points)
            points.extend(p + shift for p in f.points)
            polygons.append(tuple(range(first, first + len(f.points))))

    for part in list(parts) + list(extra):
        for k in ((-1, 0, 1) if tile else (0,)):
            add(part, Vector((k * tile, 0, 0)))
    if floor:
        first = len(points)
        points.extend(Vector(p) for p in ((-400, 0, 400), (400, 0, 400), (400, 0, -400), (-400, 0, -400)))
        polygons.append((first, first + 1, first + 2, first + 3))
    tree = BVHTree.FromPolygons(points, polygons)
    rough = _hemisphere(rays)

    def look(start, normal):
        side = normal.orthogonal().normalized()
        other = normal.cross(side)
        blocked = inside = 0.0
        for a, b, c in rough:
            d = side * a + other * b + normal * c
            _, hit_normal, _, distance = tree.ray_cast(start, d, reach)
            if distance is None:
                continue
            blocked += 1 - distance / reach
            if hit_normal.dot(d) > 0:
                inside += 1
        return 1 - blocked / rays, inside / rays

    sums, keys = {}, []
    for part in parts:
        for f in part.faces:
            centre = sum(f.points, Vector((0, 0, 0))) / len(f.points)
            row = []
            for p, n in zip(f.points, f.normals):
                key = (part.name, *(round(x, 4) for x in p), *(round(x, 1) for x in n))
                row.append(key)
                total = sums.setdefault(key, [0.0, 0])
                for t in (0.03, 0.12, 0.3, 0.55, 0.85):  # a corner buried in another timber looks from further in
                    spot = p.lerp(centre, t)
                    value, inside = look(spot + n * 0.006, n)
                    if inside < 0.4:
                        total[0] += value
                        total[1] += 1
                        break
            keys.append(row)
    out, at = [], 0
    for part in parts:
        rows = []
        for f in part.faces:
            rows.append([sums[k][0] / sums[k][1] if sums[k][1] else 0.15 for k in keys[at]])
            at += 1
        out.append(rows)
    return out


def shade_by_occlusion(parts, strength=1.0, dark=SHADE, **options):
    """Multiply the tones by soft occlusion."""
    for part, rows in zip(parts, occlusion(parts, **options)):
        for f, row in zip(part.faces, rows):
            if f.open:
                continue
            f.tones = [times(t, mix(1.0, mix(dark, 1.0, min(1.0, o * 1.08)), strength)) for t, o in zip(f.tones, row)]


# ------------------------------------------------------------------------------------------------------------ output

def to_blender(p):
    return Vector((p[0], -p[2], p[1]))


def _material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found
    colour, roughness, metallic = MATERIALS[name]
    base = tuple(linear(c) for c in rgb(colour)) + (1.0,)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.use_backface_culling = name not in TWO_SIDED
    m.diffuse_color = base
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = base
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    if name == "Flame":
        shader.inputs["Emission Color"].default_value = base
        shader.inputs["Emission Strength"].default_value = 1.0
    return m


def _object(part):
    index, points, loops, normals, colours, uvs, slots, names = {}, [], [], [], [], [], [], []
    has_uv = any(f.uvs for f in part.faces)
    for f in part.faces:
        ids, keep = [], []
        for k, p in enumerate(f.points):
            q = p - part.pivot
            key = (round(q.x, 5), round(q.y, 5), round(q.z, 5), f.sheet)
            if key not in index:
                index[key] = len(points)
                points.append(to_blender(q))
            if index[key] not in ids:
                ids.append(index[key])
                keep.append(k)
        if len(ids) < 3:
            continue
        if f.mat not in names:
            names.append(f.mat)
        slots.append(names.index(f.mat))
        loops.append(ids)
        for k in keep:
            normals.append(to_blender(f.normals[k]))
            colours.extend([linear(c) for c in f.tones[k]] + [1.0])
            if has_uv:
                uvs.extend(f.uvs[k] if f.uvs else (0.0, 0.0))
    mesh = bpy.data.meshes.new(part.name)
    mesh.from_pydata(points, [], loops)
    for name in names:
        mesh.materials.append(_material(name))
    mesh.polygons.foreach_set("material_index", slots)
    mesh.polygons.foreach_set("use_smooth", [True] * len(loops))
    layer = mesh.color_attributes.new("Color", "BYTE_COLOR", "CORNER")
    layer.data.foreach_set("color", colours)
    mesh.color_attributes.render_color_index = 0
    if has_uv:
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", uvs)
    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.pi
    mesh.normals_split_custom_set(normals)
    mesh.update()
    obj = bpy.data.objects.new(part.name, mesh)
    obj.location = to_blender(part.pivot)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def write(file, parts, budget=None):
    """Export the parts as assets/models/env/<file>.glb and print what is in it."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objects = [_object(p) for p in parts]
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(o in objects)
    bpy.context.view_layer.objects.active = objects[0]
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=os.path.join(OUT, file + ".glb"), export_format="GLB", use_selection=True, export_yup=True,
        export_apply=False, export_normals=True, export_tangents=False, export_texcoords=True, export_colors=True,
        export_materials="EXPORT", export_animations=False, export_skins=False, export_morph=False,
        export_cameras=False, export_lights=False, export_extras=False)
    total = sum(p.triangles() for p in parts)
    low = [min(p[i] for part in parts for f in part.faces for p in f.points) for i in range(3)]
    high = [max(p[i] for part in parts for f in part.faces for p in f.points) for i in range(3)]
    print("MODEL %s: %d triangles%s, x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f" % (
        file, total, " of %d" % budget if budget else "", low[0], high[0], low[1], high[1], low[2], high[2]))
    for part in parts:
        count = {}
        for f in part.faces:
            count[f.mat] = count.get(f.mat, 0) + len(f.points) - 2
        print("   %-14s %5d  %s" % (part.name, part.triangles(), ", ".join("%s %d" % i for i in sorted(count.items()))))
    if budget and total > budget:
        raise SystemExit("%s is over its budget: %d of %d triangles" % (file, total, budget))


def run(models):
    """Build the models named after `--` on the command line, or all of them. models: name -> function."""
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    unknown = [w for w in wanted if w not in models]
    if unknown:
        raise SystemExit("unknown model: %s (there are: %s)" % (", ".join(unknown), ", ".join(models)))
    for name in wanted or models:
        models[name]()
    print("BUILD_OK")


def seeded(name):
    """A random stream that belongs to one model, so building it alone or with others gives the same file."""
    return random.Random("env:" + name)
