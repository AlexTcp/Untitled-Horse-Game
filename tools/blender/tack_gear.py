"""What some horses wear and others do not: a sheepskin roll over the nose, bandages on the cannons, and the halter of the barn.
Laid on the standing horse like the rest of the tack. Numpy only."""
import numpy as np
import horse_shape as S
from horse_shape import H, P
from jockey_mesh import sheet, smooth_normals
from sdf import through, unit, unit_rows
from tack_mesh import FLIP, JOIN, SIDE, Part, facing, ring_of, rigid, strap, under


def roll(head):
    """A thick tube of fleece on the nose band, so that the horse does not look at shadows on the ground."""
    line, _ = through([H(.352, -.150, .034), H(.348, -.092, .054), H(.344, -.030, .048), H(.341, -.004, .024), H(.340, 0, 0)], 12)
    line = head.drop(line, 8, flat=np.abs(line[:, 0]) < 1e-6)
    line = np.concatenate([line, line[-2::-1] * FLIP])
    left = np.where(line[:, :1] < 0, line * FLIP, line)
    out = head.broad_normal(left, .015)
    out = np.where(line[:, :1] < 0, out * FLIP, out)
    way = unit_rows(np.gradient(line, axis=0))
    out = unit_rows(out - way * (out * way).sum(1, keepdims=True))
    across = np.cross(way, out)
    n, k = len(line), 12
    t = np.linspace(-1, 1, n)
    thick = .0235 * (1 - .32 * np.abs(t) ** 2.5)
    a = np.linspace(0, 2 * np.pi, k, endpoint=False)
    rng = np.random.default_rng(3)
    lump = 1 + rng.uniform(-.09, .09, (k, n))
    rows = [line + out * (thick * .62)[:, None] + (out * np.cos(x) * 1.0 + across * np.sin(x) * 1.18) * (thick * lump[i])[:, None] for i, x in enumerate(a)]
    # Both ends close to a point.
    rows = [np.concatenate([[(line + out * (thick * .62)[:, None])[0] - way[0] * .012], r, [(line + out * (thick * .62)[:, None])[-1] + way[-1] * .012]]) for r in rows]
    v, f = sheet(np.array(rows + rows[:1]), closed=False)
    m = n + 2
    v, f = v[:k * m], f % (k * m)
    f = f[[len(set(x)) == 3 for x in f.tolist()]]
    middle = np.tile(np.concatenate([line[:1], line, line[-1:]]) + np.concatenate([out[:1], out, out[-1:]]) * .014, (k, 1))
    f = facing(v, f, v[f].mean(1) - middle[f].mean(1))
    return [Part('Roll', 'Roll', v, f, smooth_normals(v, f), None, rigid(v, 'Head'))]


def halter(head):
    """Leather with brass: worn whenever there is no bridle on."""
    def leather(path, wide, count, **more):
        p = strap(head, path, wide, count, **more)
        p.mesh, p.material = 'Halter', 'Halter'
        return p

    ring = H(.292, -.104, .062)
    out = [leather([JOIN, H(.000, -.075, .070), H(-.046, -.055, .040), H(-.052, -.036, 0)], .024, 8, mirror=True, lift=[0, 0, .004, .007]),
           leather([H(.306, -.196, 0), H(.303, -.160, .036), ring, H(.286, -.024, .052), H(.284, .006, 0)], .026, 12, mirror=True),
           leather([JOIN, H(.030, -.130, .076), H(.040, -.190, .074), H(.072, -.243, .062), H(.112, -.282, .030), H(.128, -.293, 0)], .016, 12, mirror=True),
           leather([H(.128, -.293, 0), H(.200, -.255, 0), H(.306, -.196, 0)], .018, 7)]
    cheek = leather([JOIN, H(.130, -.110, .086), H(.215, -.108, .075), ring], .024, 9)
    out += [cheek, cheek.flipped()]
    for place, radius, both in ((ring, .021, True), (JOIN + S.FACE * .012, .016, True)):
        at = head.drop([place], 6)[0]
        way = head.normal([at], .004)[0]
        v, f = ring_of(at + way * .009, radius, .0044)
        p = Part('Halter', 'Brass', v, f, smooth_normals(v, f), None, rigid(v, 'Head'))
        out += [p, p.flipped()] if both else [p]
    return out


LEGS = {'WrapF': ((.412, .186), lambda z: P(.522, z, .1265)), 'WrapH': ((.470, .192), lambda z: P(-.736, z, .1252))}


def wraps(clay):
    """A sleeve round each cannon, from under the knee or hock to the fetlock. The turns of the bandage are drawn by the shader."""
    out = []
    for name, ((top, low), axis) in LEGS.items():
        rows, k = [], 14
        share = np.array([0, .02, .10, .30, .52, .74, .90, .98, 1.])
        lift = np.array([.0010, .0062, .0074, .0072, .0072, .0074, .0080, .0064, .0010])
        a = np.linspace(0, 2 * np.pi, k, endpoint=False)
        for t, h in zip(share, lift):
            z = top + (low - top) * t
            ring = axis(z) + (np.cos(a)[:, None] * P(1, 0) + np.sin(a)[:, None] * SIDE) * .060
            p = clay.drop(ring, 9)
            p[:, 2] = z
            p = clay.drop(p, 3)
            n = clay.normal(p, .006)
            rows.append(p + n * h)
        v, f = sheet(np.array(rows), closed=True)
        middle = np.concatenate([np.repeat(axis(top + (low - top) * t)[None], k, 0) for t in share])
        f = facing(v, f, v[f].mean(1) - middle[f].mean(1))
        p = Part('Wraps', name, v, f, smooth_normals(v, f), None, under(v))
        out += [p, p.flipped()]
    return out


def gear(clay, head):
    return roll(head) + halter(head) + wraps(clay)
