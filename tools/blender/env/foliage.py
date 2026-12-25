"""Leaves and flowers for the environment kit: soft crowns, clipped hedges and flower heads (Blender 4.0).

A crown is one continuous skin drawn over many round clumps of leaves: a few large masses with smaller clumps scattered on
them. The clumps melt together a little where they meet, so the skin is soft, and its colour is painted from the same
clumps: warm and light on top of each, cool and deep in the folds and underneath.
"""
import math

import numpy as np

import envkit as k
from envkit import Vector


class Clumps:
    """Round clumps of leaves that melt into one another. masses: (middle, half extents); each also carries smaller
    clumps, `clumps` per mass on average, whose size is `size` times that of the mass."""

    def __init__(self, rng, masses, clumps=9, size=0.44, stand=0.80, melt=0.16, base=0.72, tall=1.0):
        self.melt, self.base, self.rng = melt, base, rng
        balls = [(Vector(at), Vector(half)) for at, half in masses]
        areas = [half.x * half.y + half.y * half.z + half.x * half.z for _, half in balls]
        spots = []
        for _ in range(clumps * len(masses)):
            best, gap = None, -1.0
            for _ in range(24):
                i = rng.choices(range(len(masses)), areas)[0]
                at, half = balls[i]
                d = Vector((rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1))).normalized()
                p = at + Vector((d.x * half.x, d.y * half.y * (base if d.y < 0 else 1), d.z * half.z)) * stand
                if any(self.within(p, *other) < stand * 0.97 for j, other in enumerate(balls) if j != i):
                    continue
                r = (half.x * half.y * half.z) ** (1 / 3) * size
                room = min(((p - q).length / (r + s) for q, s in spots), default=9.0)
                if room > gap:
                    best, gap = (p, r), room
            if best:
                spots.append((best[0], best[1] * rng.uniform(0.74, 1.28)))
        self.at = np.array([tuple(b[0]) for b in balls] + [tuple(p) for p, _ in spots])
        self.half = np.array([tuple(b[1] * 0.93) for b in balls] + [(r, r * tall, r) for _, r in spots])
        self.gain = np.array([1.0] * len(balls) + [rng.uniform(0.90, 1.09) for _ in spots])
        self.warm = np.array([0.0] * len(balls) + [rng.uniform(-0.04, 0.04) for _ in spots])
        self.masses = len(balls)

    def within(self, p, at, half):
        d = p - at
        return math.sqrt((d.x / half.x) ** 2 + (d.y / (half.y * (self.base if d.y < 0 else 1))) ** 2 + (d.z / half.z) ** 2)

    def field(self, points, clumps=None):
        """(about how far inside the crown each point is, the outward direction there, how much each clump counts)."""
        at, half = (self.at, self.half) if clumps is None else (self.at[clumps], self.half[clumps])
        d = points[:, None, :] - at[None]
        size = np.repeat(half[None], len(points), 0)
        size[:, :, 1] = np.where(d[:, :, 1] < 0, size[:, :, 1] * self.base, size[:, :, 1])
        q = d / size
        r = np.maximum(np.linalg.norm(q, axis=2), 1e-6)
        n = q / size
        slope = np.maximum(np.linalg.norm(n, axis=2), 1e-9)
        deep = (1 - r) * r / slope                       # first-order distance to the surface of an ellipsoid
        top = deep.max(axis=1, keepdims=True)
        w = np.exp((deep - top) / self.melt)
        total = w.sum(axis=1, keepdims=True)
        out = ((w / total)[:, :, None] * (n / slope[:, :, None])).sum(axis=1)
        out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)
        return (top + self.melt * np.log(total))[:, 0], out, w / total

    def skin(self, budget, rough=0.24):
        """(smooth points, leafy points, quads, unevenness): the surface as a net on a grid, with the cell size that
        spends the budget of triangles. Neighbouring corners are pushed out and in by turns, by up to `rough` of a cell:
        that makes the outline leafy, while the light still falls on the smooth form."""
        low, high = (self.at - self.half).min(axis=0) - 1.0, (self.at + self.half).max(axis=0) + 1.0
        cell = 0.8
        for _ in range(40):
            steps = np.ceil((high - low) / cell).astype(int) + 1
            axes = [low[n] + cell * np.arange(steps[n]) for n in range(3)]
            grid = np.stack(np.meshgrid(*axes, indexing="ij"), axis=-1)
            value = self.field(grid.reshape(-1, 3))[0].reshape(steps)
            inside = value > 0
            crossings = sum(int((np.diff(inside.astype(np.int8), axis=n) != 0).sum()) for n in range(3))
            if budget * 0.965 <= crossings * 2 <= budget:
                break
            cell *= math.sqrt(crossings * 2 / (budget * 0.985)) if abs(crossings * 2 / budget - 1) > 0.05 else 1 + self.rng.uniform(-0.02, 0.02)
        ids, points, quads = {}, [], []

        def corner(c):
            if c not in ids:
                total, count = np.zeros(3), 0
                for n in range(3):  # the twelve edges of the cell
                    u, v = (n + 1) % 3, (n + 2) % 3
                    for i in (0, 1):
                        for j in (0, 1):
                            p = list(c)
                            p[u] += i
                            p[v] += j
                            q = list(p)
                            q[n] += 1
                            f, g = value[tuple(p)], value[tuple(q)]
                            if (f > 0) != (g > 0):
                                spot = np.array(p, float)
                                spot[n] += f / (f - g)
                                total += spot
                                count += 1
                ids[c] = len(points)
                points.append(low + cell * total / count)
            return ids[c]

        for n in range(3):
            u, v = (n + 1) % 3, (n + 2) % 3
            change = np.diff(inside.astype(np.int8), axis=n)
            for spot in np.argwhere(change != 0).tolist():
                ring = []
                for i, j in ((1, 1), (0, 1), (0, 0), (1, 0)):
                    c = list(spot)
                    c[u] -= i
                    c[v] -= j
                    ring.append(corner(tuple(c)))
                quads.append(ring if change[tuple(spot)] < 0 else ring[::-1])
        points, quads = np.array(points), np.array(quads)
        i = np.concatenate([quads[:, a] for a in range(4)] * 2)
        j = np.concatenate([quads[:, (a + 1) % 4] for a in range(4)] + [quads[:, a - 1] for a in range(4)])
        count = np.bincount(i, minlength=len(points))[:, None]
        for _ in range(6):  # even out the net and settle it on the surface
            total = np.zeros_like(points)
            np.add.at(total, i, points[j])
            deep, out, _ = self.field(points)
            pull = total / count - points
            pull -= out * (pull * out).sum(axis=1, keepdims=True)
            points = points + pull * 0.4 + out * np.clip(deep, -0.3 * cell, 0.3 * cell)[:, None]
        for _ in range(24):  # where the net folds over in a deep crease, let its corners go to the middle of their neighbours
            out = self.field(points)[1]
            across = np.cross(points[quads[:, 2]] - points[quads[:, 0]], points[quads[:, 3]] - points[quads[:, 1]])
            size = np.linalg.norm(across, axis=1)
            turned = (across * out[quads].mean(axis=1)).sum(axis=1) < 0.35 * size
            if not turned.any():
                break
            loose = np.unique(quads[turned])
            total = np.zeros_like(points)
            np.add.at(total, i, points[j])
            points[loose] = (total / count)[loose]
        out = self.field(points)[1]
        cells = sorted(ids, key=ids.get)     # neighbours in the net lie on different colours of a checkerboard
        uneven = np.array([(1 if sum(c) % 2 else -1) * self.rng.uniform(0.35, 1.0) for c in cells])
        uneven *= 0.15 + 0.85 * np.clip(-self.field(points + out * 0.6)[0] / 0.45, 0, 1)      # but calm in the creases
        return points, points + out * (uneven * rough * cell)[:, None], quads, uneven

    def paint(self, points, uneven, tint, light, shade, low=False):
        """(normal, colour) at each point of the skin; what stands out catches a little more light. low: a bed of
        plants, lit from above as a whole, not a crown that turns away from the light on all sides."""
        _, out, share = self.field(points)
        big = self.field(points, slice(0, self.masses))[1]
        middle = (self.at[:self.masses] * self.half[:self.masses].prod(axis=1, keepdims=True)).sum(axis=0) / self.half[:self.masses].prod(axis=1).sum()
        whole = points - middle if not low else np.zeros_like(points) + (0, 1, 0)
        whole /= np.linalg.norm(whole, axis=1, keepdims=True)
        normal = out * 0.52 + big * 0.28 + whole * 0.20
        normal /= np.linalg.norm(normal, axis=1, keepdims=True)

        def open_at(h):  # a step out from the skin: less far away than the step was long means there is a fold
            return np.clip(-self.field(points + out * h)[0] / h, 0, 1)

        near, wide = open_at(0.35), open_at(1.3)
        y = points[:, 1]
        height = (y - y.min()) / (y.max() - y.min())
        sky = 0.5 + 0.5 * out[:, 1]
        bright = 0.30 * sky + 0.20 * (0.5 + 0.5 * big[:, 1]) + 0.24 * height + 0.34 * near ** 1.6 + 0.26 * wide - 0.24
        bright = np.clip(bright, 0, 1)[:, None]
        colour = (np.array(shade) * (1 - bright) + np.array(light) * bright) * np.array(k.as_tone(tint))
        gain = (share * self.gain).sum(axis=1, keepdims=True) * (np.array([self.rng.uniform(0.94, 1.04) for _ in range(len(points))]) + 0.085 * uneven)[:, None]
        warm = (share * self.warm).sum(axis=1)
        colour = colour * gain
        colour[:, 0] *= 1 + warm
        colour[:, 2] *= 1 - warm
        return normal, colour


def cover(part, clumps, budget, tint=1.0, light=(1.02, 1.00, 0.84), shade=(0.22, 0.36, 0.44), mat="Leaf", ground=None):
    """Draw the skin of the clumps. ground: a bed of plants standing in the soil at this height; what is below is left out."""
    asked = budget
    for _ in range(1 if ground is None else 4):
        smooth, points, quads, uneven = clumps.skin(asked)
        if ground is not None:
            quads = quads[(points[quads][:, :, 1] > ground).any(axis=1)]
        if ground is None or budget * 0.94 <= len(quads) * 2 <= budget:
            break
        asked = round(asked * budget * 0.97 / (len(quads) * 2))
    normals, colours = clumps.paint(smooth, uneven, tint, light, shade, ground is not None)
    sheet = part.new_sheet()
    points, normals = [Vector(p) for p in points.tolist()], [Vector(n) for n in normals.tolist()]
    colours = [tuple(c) for c in colours.tolist()]
    for a, b, c, d in quads.tolist():
        if (points[a] - points[c]).length > (points[b] - points[d]).length:
            a, b, c, d = b, c, d, a
        for tri in ((a, b, c), (a, c, d)):
            part.face([points[i] for i in tri], mat, [normals[i] for i in tri], [colours[i] for i in tri], sheet=sheet)


def _section(width, height, cell, round_off=0.10):
    """The outline of a clipped hedge, (across, up), from its right foot over the top to its left foot."""
    half = width / 2
    corners = [(half, 0.0), (half * 1.05, height * 0.35), (half, height - round_off), (half - round_off * 0.8, height)]
    side = []
    for (x0, y0), (x1, y1) in zip(corners, corners[1:]):
        n = max(1, round(math.hypot(x1 - x0, y1 - y0) / cell))
        side += [(k.lerp(x0, x1, i / n), k.lerp(y0, y1, i / n)) for i in range(n)]
    side.append(corners[-1])
    n = max(1, round(2 * corners[-1][0] / cell))
    top = [(k.lerp(corners[-1][0], -corners[-1][0], i / n), height) for i in range(1, n)]
    return side + top + [(-x, y) for x, y in side[::-1]]


def clipped(part, rng, path, width, height, cell=0.15, tiled=False, rough=0.036, mat="Hedge"):
    """A clipped hedge along the points of `path`, which lie on the ground about `cell` apart. tiled: the last point is
    the first one of the next piece, so both ends get the same bumps and light."""
    path = [Vector(p) for p in path]
    section = _section(width, height, cell)
    n, m = len(path) - 1, len(section)
    wrap = (lambda i: i % n) if tiled else (lambda i: i)
    step = path[-1] - path[0]
    across = []
    for i in range(n + 1):
        d = (path[min(n, i + 1)] - path[max(0, i - 1)]).normalized()
        across.append(Vector((-d.z, 0, d.x)))                       # to the right of someone walking along the path
    shake = [[(rng.uniform(-1, 1), rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), rng.uniform(0.68, 1.08), rng.uniform(-0.04, 0.04))
              for _ in range(m)] for _ in range(n + 1)]

    def at(i, j):
        base = path[i % n] + step * (i // n) if tiled else path[i]
        side = across[wrap(i)] if tiled else across[i]
        along = Vector((side.z, 0, -side.x))
        x, y = section[j]
        inner, outer = section[max(0, j - 1)], section[min(m - 1, j + 1)]
        tx, ty = inner[0] - outer[0], inner[1] - outer[1]
        size = math.hypot(tx, ty)
        nx, ny = -ty / size, tx / size                               # out of the hedge
        out, slide, up, _, _ = shake[wrap(i)][j]
        if j in (0, m - 1):
            up, ny = 0.0, 0.0
        spot = base + side * (x + nx * out * rough) + Vector((0, y + ny * out * rough + up * cell * (0.7 if 0 < y < height else 0), 0))
        return spot + along * slide * cell * (1 if i % n else 0)

    sums = {}
    for i in (range(-1, n + 1) if tiled else range(n)):
        for j in range(m - 1):
            ids = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            q = [at(*c) for c in ids]
            normal = (q[2] - q[0]).cross(q[3] - q[1])
            for c in ids:
                sums[c] = sums.get(c, Vector((0, 0, 0))) + normal

    def tone(i, j):
        _, _, _, mottle, warm = shake[wrap(i)][j]
        up = k.smooth(section[j][1] / height)
        base = k.times(k.mix((0.40, 0.52, 0.55), (1.0, 1.0, 0.90), up), mottle)
        return base[0] * (1 + warm), base[1], base[2] * (1 - warm)

    part.grid(lambda u, v: at(round(u * n), round(v * (m - 1))), n, m - 1, mat, tone=lambda u, v: tone(round(u * n), round(v * (m - 1))),
              normal=lambda u, v: sums[round(u * n), round(v * (m - 1))].normalized())
    for i, way in ((0, -1), (n, 1)):  # the two ends, slightly rounded; where pieces meet they are hidden inside
        side = across[wrap(i)] if tiled else across[i]
        d = Vector((side.z, 0, -side.x)) * way
        ring = [at(i, j) for j in range(m)]
        inner = [path[i] + (q - path[i]) * 0.62 + d * 0.06 for q in ring]
        for j in range(m - 1):
            part._facing([ring[j], ring[j + 1], inner[j + 1], inner[j]], mat, None, d, [k.times(tone(i, c), 0.92) for c in (j, j + 1, j + 1, j)])
        part._facing(inner, mat, None, d, [k.times(tone(i, j), 0.92) for j in range(m)])


def bloom(part, rng, centre, facing, size, colour, sides=6, full=True):
    """A round flower head of radius `size`. full: a pompom of two rings, otherwise a single shallow dome."""
    n = Vector(facing).normalized()
    side = n.orthogonal().normalized()
    other = n.cross(side)
    size *= rng.uniform(0.84, 1.16)
    centre = Vector(centre)
    tone = k.vary(rng, 0.16, 0.02, k.rgb(colour))
    turn = rng.random() * 360
    rings = [(0.62, 0.62, 1.04), (1.0, -0.18, 0.70)] if full else [(1.0, -0.20, 0.74)]
    levels = []
    for r, h, light in rings:
        row = []
        for i in range(sides):
            a, b = k.polar(size * r * rng.uniform(0.92, 1.08), turn + 360 * i / sides)
            p = centre + side * a + other * b + n * size * h
            row.append((p, (p - centre + n * size * 0.35).normalized(), k.times(tone, light * rng.uniform(0.92, 1.06))))
        levels.append(row)
        turn += 180 / sides
    top = (centre + n * size * (0.86 if full else 0.42), n, k.times(tone, 1.08))
    sheet = part.new_sheet()

    def tri(*corners):
        part._facing([c[0] for c in corners], "Petal", [c[1] for c in corners], sum((c[1] for c in corners), Vector((0, 0, 0))),
                     [c[2] for c in corners], sheet=sheet)

    for i in range(sides):
        j = (i + 1) % sides
        tri(levels[0][i], levels[0][j], top)
        if full:
            a, b = levels
            tri(b[i], b[j], a[j])          # the outer ring is turned by half a step
            tri(b[i], a[j], a[i])


def posy(part, rng, centre, radius, height, count, colours, size, sides=9):
    """A mound of leaves nearly covered with flower heads."""
    cx, cy, cz = centre
    bump = [[rng.uniform(0.90, 1.12) for _ in range(sides)] for _ in range(4)]
    levels = [(0.90, -0.20), (1.0, 0.20), (0.76, 0.66), (0.0, 0.92)]

    def spot(u, v):
        j, i = round(v * 3), round(u * sides) % sides
        r, h = levels[j]
        c, s = k.polar(radius * r * bump[j][i], -360 * i / sides)
        return cx + c, cy + height * h, cz + s

    part.grid(spot, sides, 3, "Leaf", wrap=True, tone=lambda u, v: k.times((0.80, 0.92, 0.85), 0.42 + 0.34 * k.smooth(v * 1.6)))
    for i in range(count):
        up = 1 - (i + 0.35) / count * 1.02
        c, s = k.polar(math.sqrt(max(0.0, 1 - up * up)), i * 137.5 + rng.uniform(-12, 12))
        out = rng.uniform(0.94, 1.06)
        bloom(part, rng, (cx + c * radius * out, cy + max(-0.05, up) * height * out, cz + s * radius * out),
              (c, max(0.0, up) * radius / height + 0.30, s), size, colours[(i * 7 + i // 3) % len(colours)], 5)


def bedding(part, rng, plants, budget, tint=(0.80, 0.95, 0.84), melt=0.030):
    """Bedding plants grown together into one soft leafy mass with flower heads on it. budget: triangles for the leaves.
    plants: (foot, radius, height, count of flowers, colours, size of a flower)."""
    big = 10.0       # the measures of the skin suit a tree, so the bed is grown ten times as large and set down small
    balls = [((x * big, (y + h * 0.40) * big, z * big), (r * big, h * 0.64 * big, r * big)) for (x, y, z), r, h, *_ in plants]
    clumps = Clumps(rng, balls, 0, melt=melt * big, base=1.0)
    clumps.gain = np.array([rng.uniform(0.88, 1.10) for _ in balls])
    clumps.warm = np.array([rng.uniform(-0.05, 0.05) for _ in balls])
    with part.at(scale=(1 / big, 1 / big, 1 / big)):
        cover(part, clumps, budget, tint, ground=min(y for (_, y, _), *_ in plants) * big)
    for (x, y, z), radius, height, count, colours, size in plants:
        turn = rng.random() * 360
        for i in range(count):
            c, s = k.polar(radius * 0.80 * math.sqrt((i + 0.35) / count), turn + i * 137.5 + rng.uniform(-10, 10))
            column = np.array([(x + c, h, z + s) for h in np.linspace(y, y + height * 1.3, 40)]) * big
            deep, out, _ = clumps.field(column)
            top = max((n for n in range(40) if deep[n] > 0), default=0)
            foot = Vector(column[top].tolist()) / big
            facing = Vector(out[top].tolist()) + Vector((0, 0.8, 0))
            bloom(part, rng, foot + facing.normalized() * size * rng.uniform(-0.05, 0.15), facing, size, colours[i % len(colours)], 5)
