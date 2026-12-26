"""The people's meshes, garment by garment, from the clay of `person_shape`. Numpy only. `person(woman)` returns whole `Piece`s, standing, without
weights. The game picks the garments a figure wears, so they are made to go one over the other: skin, shirt, trousers or skirt, vest or jacket,
hair, hat."""
import numpy as np
from casting import Piece, before, box, cast, outside, sizes
from jockey_mesh import normals, outward_from, sheet
from person_shape import Body, P, SIDE
from sdf import smooth, unit, unit_rows

EVERY = ['Skin', 'Short', 'Bob', 'Bun', 'Shirt', 'Trousers', 'Skirt', 'Calves', 'Shoe', 'Hand', 'Vest', 'Jacket', 'Tie', 'FlatCap', 'Cap', 'Fedora', 'Sunhat', 'Helmet', 'SilkCap', 'Goggles']


def net(material, clay, cell, size, r, cut=(), lines=(), pad=.02):
    v, f = cast(clay, *box(clay, pad), cell, size, cut=list(cut), lines=lines)
    return Piece(material, v, f, normals(clay, v, r))


def ring(body, clay, place, way, fore, levels, count=18, reach=.13):
    """A band round a part of the body: at each level (how far along `way`, how far off the skin) a ring of points."""
    a = np.linspace(0, 2 * np.pi, count, endpoint=False)
    d = np.cos(a)[:, None] * fore + np.sin(a)[:, None] * SIDE
    rows = []
    for up, off in levels:
        start = place + way * up
        s = np.full(count, reach)
        for _ in range(26):
            s -= .85 * clay.field(start + d * s[:, None], .06)
        rows.append(start + d * (s + off)[:, None])
    return sheet(rows, closed=True)


def collar(b, head, material, high, wide):
    """The collar round the neck, open a little at the throat."""
    place = b.p(-.018, 1.476)
    way = unit(P(.22, 1.))
    fore = unit(P(1., -.22))
    v, f = ring(b, head, place, way, fore, [(-.026, wide + .006), (-.004, wide + .003), (high, wide), (high + .001, wide - .007)])
    return Piece(material, v, *outward_from(v, f, place))


def shirt(b, head):
    c = b.shirt()
    J = b.J
    size = sizes(.052, ([J['shoulder'], J['elbow'], J['wrist']], .06, .034, .25), ([J['elbow']], .05, .025, .2), ([J['wrist']], .03, .017, .16), ([b.p(.03, 1.47, .05)], .03, .024, .3))
    way = unit(J['wrist'] - J['elbow'])
    return [net('Shirt', c, .013, size, .009, [lambda p: np.maximum(p[:, 2] - 1.000 * b.k, b.torso.field(p) - b.arm.field(p)), outside(head, .020), before(J['wrist'] - way * .006, way, .10)]), collar(b, head, 'Shirt', .020, .008)]


def opened(b, low, button, top, wide, tails):
    """For `cut`: takes the front of a jacket away between its edges: a V from the button to the collar, and the tails under it."""
    k = b.k

    def g(p):
        z, x, f = p[:, 2] / k, np.abs(p[:, 0]) / k, -p[:, 1] / k
        v = np.where(z > button, wide * smooth((z - button) / (top - button)) ** .8 - .004, tails * np.clip((button - z) / (button - low), 0, 1) ** 1.6 - .004)
        return np.where(f > 0, x - v, .2)
    return g


def lapels(b, clay, button, top, wide):
    """The turned-back edges of a jacket, laid on its front."""
    z = np.linspace(button + .01, top - .015, 9)
    v = wide * smooth((z - button) / (top - button)) ** .8
    broad = np.interp((z - button) / (top - button), [0, .15, .62, .70, .74, 1.], [.004, .020, .046, .052, .034, .030])
    rows = []
    for t in (0., .5, 1.):
        p = np.stack([(v + broad * t) * b.k, np.full(len(z), -.16 * b.k), z * b.k], 1)
        p = clay.drop(p, 14, most=.05)
        rows.append(p + clay.normal(p, .004) * (.0075 if t < 1 else .0055))
    q, f = sheet(rows)
    one = Piece('Jacket', q, *outward_from(q, f, b.p(-.05, 1.3, .05)))
    return [one, one.flipped()]


def jacket(b, head):
    low = .800
    c = b.coat(low - .03, .022 if b.woman else .010)
    J = b.J
    way = unit(J['wrist'] - J['elbow'])
    size = sizes(.056, ([J['shoulder'], J['elbow'], J['wrist']], .06, .038, .25), ([J['elbow']], .05, .027, .2), ([b.p(.12, z, .05) for z in (.9, 1.1, 1.3, 1.45)], .03, .030, .25))
    button, top, wide = (1.10, 1.485, .080) if not b.woman else (1.10, 1.480, .066)
    parts = [net('Jacket', c, .014, size, .010, [before(b.p(0, low), P(0, -1.)), outside(head, .010), before(J['wrist'] - way * .016, way, .12), opened(b, low, button, top, wide, .050)])]
    return parts, lapels(b, c, button, top, wide)


def vest(b, head):
    """A sleeveless vest, zipped to the breast bone."""
    c = b.coat(.86, .004, .016, False)
    size = sizes(.056, ([b.J['shoulder'] + P(0, -.05, -.03)], .08, .034, .25), ([b.p(.12, 1.42, .04)], .04, .027, .25))
    edge = b.J['shoulder'][0] / b.k - .012
    return net('Vest', c, .014, size, .010, [before(b.p(0, .885), P(0, -1.)), outside(head, .012), lambda p: edge + .30 * np.maximum(0, 1.42 - p[:, 2] / b.k) - np.abs(p[:, 0]) / b.k, opened(b, .885, 1.31, 1.485, .050, .0)])


def tie(b, shirt_clay):
    z = np.array([1.468, 1.452, 1.436, 1.40, 1.33, 1.25, 1.17, 1.10, 1.075]) * b.k
    w = np.array([.013, .019, .012, .014, .018, .022, .025, .027, .004]) * b.k
    rows = []
    for s, lift in ((-1, .004), (0, .0085), (1, .004)):
        p = np.stack([s * w, np.full(len(z), -.17), z], 1)
        p = shirt_clay.drop(p, 14, most=.05)
        rows.append(p + P(1., .1) * (lift + .003))
    v, f = sheet(rows)
    return Piece('Tie', v, *outward_from(v, f, b.p(0, 1.3)))


def trousers(b):
    c = b.trousers()
    size = sizes(.052, ([b.J['knee']], .06, .036, .25), ([b.J['ankle']], .04, .030, .25))
    return net('Trousers', c, .013, size, .010, [before(b.p(0, 1.035), P(0, 1.)), before(b.J['ankle'] + P(0, -.030 * b.k), P(0, -1.))])


def skirt(b):
    c = b.skirt()
    return net('Skirt', c, .013, sizes(.052, ([b.p(0, .5, .1)], .25, .040, .2)), .009, [before(b.p(0, 1.045), P(0, 1.)), before(b.p(0, .505), P(0, -1.))])


def hand(b):
    c = b.hand()
    size = sizes(.018, ([b.J['knuckle'] + P(.02, -.05)], .03, .0155, .3))
    way = unit(b.J['knuckle'] - b.J['wrist'])
    return net('Hand', c, .0048, size, .005, [before(b.J['wrist'] - way * .030, -way)], pad=.01)


def head(b, clay):
    F = b.F
    size = sizes(.028, ([F(.10, -.03)], .012, .0090, .18), ([F(.092, -.062), F(.080, -.063, .026)], .009, .0078, .18), ([F(-.012, -.016, .080)], .025, .0130, .25))
    return net('Skin', clay, .0052, size, .004, [before(b.p(-.02, 1.435), P(0, -1.))], pad=.01)


def hair(b, kind):
    c = b.hair(kind)
    v, f = cast(c, *box(c, .01), .009, sizes(.030), cut=[b.above_hairline(kind)])
    return Piece(kind.capitalize(), v, f, normals(c, v, .007))


# ---- hats: rings round the head -----------------------------------------------------------------------------------------------------

def turned(b, rows, count=20):
    """A hat from rings about the head's own up: (half length, half width, height, how far forward), closed on top."""
    a = np.linspace(0, 2 * np.pi, count, endpoint=False)
    pts = [[b.F(l * np.cos(t) + f, h, w * np.sin(t)) for t in a] for l, w, h, f in rows]
    v, f = sheet(np.array(pts), closed=True)
    top = b.F(rows[-1][3], rows[-1][2] - .002)
    n = (len(rows) - 1) * count
    f = np.concatenate([f, [(n + i, n + (i + 1) % count, len(v)) for i in range(count)]])
    return np.concatenate([v, [top]]), f


def hat(b, name, rows, count=20):
    v, f = turned(b, rows, count)
    return Piece(name, v, *outward_from(v, f, b.F(0, .06)))


def two_sided(p, off=.0012):
    """A thin brim seen from both sides."""
    return Piece(p.material, np.concatenate([p.v, p.v - p.n * off]), np.concatenate([p.f, p.f[:, ::-1] + len(p.v)]), np.concatenate([p.n, -p.n]))


def brim(b, name, inner, outer, height, dip, curl, count=24):
    """A brim: from (half length, half width) to further out, `dip` lower at front and back, `curl` higher at the sides."""
    a = np.linspace(0, 2 * np.pi, count, endpoint=False)
    rows = []
    for t in (0., .5, 1.):
        l, w = inner[0] + (outer[0] - inner[0]) * t, inner[1] + (outer[1] - inner[1]) * t
        rows.append([b.F(l * np.cos(x) - .010, height + t * t * (curl * np.sin(x) ** 2 - dip * np.cos(x) ** 2), w * np.sin(x)) for x in a])
    v, f = sheet(np.array(rows), closed=True)
    f, n = outward_from(v, f, b.F(0, -.4))
    return two_sided(Piece(name, v, f, n))


def peak(b, name, half, reach, height, drop):
    """The stiff peak of a cap."""
    t = np.linspace(-1.0, 1.0, 11)
    rows = []
    for s in (0., .5, 1.):
        rows.append([b.F(.090 * np.cos(x) + reach * s * max(0., np.cos(x * 1.45)) ** .7, height - drop * s * s - .010 * abs(np.sin(x)) * s, half * np.sin(x) / np.sin(1.)) for x in t])
    v, f = sheet(np.array(rows))
    f, n = outward_from(v, f, b.F(.09, -.4))
    return two_sided(Piece(name, v, f, n), .004)


def hats(b):
    out = []
    # A flat cap: a low, full crown drawn forward over a short peak.
    out += [hat(b, 'FlatCap', [(.112, .091, .036, -.012), (.127, .104, .062, -.004), (.130, .105, .092, .003), (.108, .086, .118, .007), (.056, .046, .131, .004)]), peak(b, 'FlatCap', .066, .034, .050, .016)]
    # A stable hand's cap with a long peak.
    out += [hat(b, 'Cap', [(.112, .091, .030, -.012), (.115, .094, .066, -.010), (.109, .089, .102, -.008), (.082, .068, .131, -.008), (.038, .032, .144, -.008)]), peak(b, 'Cap', .062, .070, .046, .018)]
    # A felt hat: a pinched crown over a band, the brim down before and behind.
    out += [hat(b, 'Fedora', [(.113, .092, .038, -.012), (.116, .094, .066, -.010), (.111, .088, .118, -.008), (.092, .066, .154, -.008), (.064, .036, .145, -.012)]), brim(b, 'Fedora', (.112, .091), (.176, .150), .042, .018, .020)]
    # A lady's wide hat for the races.
    out += [hat(b, 'Sunhat', [(.114, .093, .040, -.012), (.116, .095, .064, -.010), (.110, .090, .102, -.008), (.080, .067, .129, -.008), (.038, .032, .137, -.008)]), brim(b, 'Sunhat', (.113, .092), (.236, .226), .046, .030, -.006, 28)]
    flowers = [(b.F(-.014 + .100 * np.cos(t), .070, .092 * np.sin(t)), r) for t, r in ((1.05, .026), (1.45, .031), (1.85, .024))]
    for c, r in flowers:
        v, f = sheet(np.array([[c + r * (np.cos(p) * (np.cos(a) * b.FACE + np.sin(a) * SIDE) + np.sin(p) * b.CROWN) for a in np.linspace(0, 2 * np.pi, 7, endpoint=False)] for p in (-1.3, -.4, .5, 1.3)]), closed=True)
        out.append(Piece('Sunhat', v, *outward_from(v, f, c)))
    # The gate crew's helmet.
    out += [hat(b, 'Helmet', [(.116, .094, .022, -.012), (.119, .097, .056, -.012), (.112, .092, .096, -.012), (.084, .070, .128, -.012), (.040, .034, .142, -.012)]), peak(b, 'Helmet', .058, .030, .040, .008)]
    return out


def silk_cap(b):
    """What a jockey has on the head, as in the saddle, with the goggles pushed up. The two heads have one form, so it only moves over."""
    import jockey_mesh
    import jockey_shape as K

    def over(p, name):
        def turn(d):
            return (d @ K.FACE)[:, None] * b.FACE + (d @ K.CROWN)[:, None] * b.CROWN + d[:, :1] * SIDE
        return Piece(name, b.SKULL + turn(p.v - K.SKULL) * b.h, p.f, turn(p.n))
    gear = [p for p in jockey_mesh.goggle(K.face(), K.cap()) if p.material in ('GoggleUp', 'Chin')]
    return [over(p, 'SilkCap') for p in jockey_mesh.cap(fine=True)] + [over(p, 'Goggles') for p in gear]


def person(woman, say=print):
    b = Body(woman)
    skin = b.head()
    out = [head(b, skin).both()]
    out += [hair(b, k).both() for k in (('short', 'bob', 'bun') if woman else ('short',))]
    s, c = shirt(b, skin)
    out += [s.both(), c, trousers(b).both()]
    if woman:
        out += [skirt(b).both()]
        calf = net('Calves', b.calves(), .010, sizes(.040), .008, [before(b.J['ankle'] + P(0, -.034), P(0, -1.))])
        out += [calf, calf.flipped()]
    shoe = net('Shoe', b.shoe(), .009, sizes(.036, ([b.J['ball']], .04, .027, .3)), .007)
    h = hand(b)
    out += [shoe, shoe.flipped(), h, h.flipped(), vest(b, skin).both()]
    parts, turn = jacket(b, skin)
    out += [p.both() for p in parts] + turn
    if not woman:
        out.append(tie(b, b.shirt()))
    out += hats(b) + silk_cap(b)
    total = {}
    for p in out:
        total[p.material] = total.get(p.material, 0) + len(p.f)
    say('  triangles:', total)
    return b, out
