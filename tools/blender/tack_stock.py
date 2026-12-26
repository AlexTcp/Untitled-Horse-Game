"""What a working pony carries: a stock saddle with horn, fenders and wide stirrups, over a woven blanket. Laid on the standing horse like the racing
tack, and it hangs to the feet of a grown rider in the pose `mount`. Numpy only."""
import numpy as np
import horse_rig as R
import person_rig
from horse_shape import P
from jockey_mesh import sheet, smooth_normals
from person_shape import Body
from sdf import smooth, spline, through, unit, unit_rows
from tack_mesh import SIDE, Part, band, facing, hoop, lies, rigid, rise, slab, under

# The seat's height over the `Saddle` bone along the spine, from cantle to fork, and the outline of the skirts: (down the skin, back edge, front edge).
RIDGE = [(-.262, .018), (-.246, .086), (-.222, .104), (-.195, .084), (-.150, .048), (-.070, .029), (.010, .030), (.065, .046), (.100, .090), (.130, .108), (.165, .096), (.195, .056), (.222, .022)]
OUTLINE = np.array([(0, -.262, .222), (.05, -.266, .224), (.12, -.272, .226), (.20, -.275, .226), (.28, -.262, .214), (.33, -.225, .180)])


def blanket(b):
    s = np.array([0, .06, .12, .18, .24, .30, .36, .42, .475, .515])
    ff, ss = np.meshgrid(np.linspace(.405, -.290, 13), s)
    for col, way in ((0, -1), (-1, 1)):
        ff[-1, col] += way * .022
        ss[-1, col] -= .012
    lift = .0125 + .0035 * np.sin(ff * 41.) * smooth((ss - .30) / .2)                          # its lower edge does not lie quite flat
    out = slab('Blanket', 'Blanket', b.off(ff, ss, lift), b.off(ff, ss, .0012))
    for p in out:
        p.w = under(p.v)
    return out + [p.flipped() for p in out]


def seat(b, below):
    """Seat, fork and skirts in one sheet, high enough that the blanket never comes through."""
    s = np.array([0, .025, .055, .085, .115, .145, .175, .210, .250, .290, .330])
    t = np.array([0, .05, .11, .17, .23, .30, .38, .47, .57, .67, .76, .83, .89, .94, .97, 1.])
    back, front = np.interp(s, OUTLINE[:, 0], OUTLINE[:, 1]), np.interp(s, OUTLINE[:, 0], OUTLINE[:, 2])
    ff = front[:, None] * (1 - t) + back[:, None] * t
    ss = np.repeat(s[:, None], len(t), 1)
    spine = b.at(ff + .14, 0 * ff)
    ridge = 1.600 + spline(*np.array(RIDGE).T, ff.ravel()).reshape(ff.shape) - spine[..., 2]
    broad = .165 + .030 * smooth((-.12 - ff) / .08) + .012 * smooth((ff - .07) / .05)
    lift = .0200 + (ridge - .0200) * smooth(1.05 - ss / broad)
    one = slab('Stock', 'Stock', b.off(ff + .14, ss, lift), b.off(ff + .14, ss, lift))[0]
    one.w = lies(one.v)
    extra = rise(one, below, .003).reshape(lift.shape)
    for _ in range(4):
        wide = np.pad(extra, 1, 'edge')
        extra = np.maximum(extra, (wide[:-2, 1:-1] + wide[2:, 1:-1] + wide[1:-1, :-2] + wide[1:-1, 2:]) / 4)
    lift = lift + extra
    out = slab('Stock', 'Stock', b.off(ff + .14, ss, lift), b.off(ff + .14, ss, lift - .011))
    for p in out:
        p.w = lies(p.v)
    return out, lambda f, down: float(np.interp(down, s, [np.interp(-f, -ff[i], lift[i]) for i in range(len(s))]))


def horn():
    place, way = R.SEAT + P(.138, .092), unit(P(.30, 1.))
    ahead = unit(np.cross(SIDE, way))
    a = np.linspace(0, 2 * np.pi, 10, endpoint=False)
    rows = [place + way * up + (np.cos(a)[:, None] * ahead + np.sin(a)[:, None] * SIDE) * r for up, r in ((0, .026), (.025, .016), (.052, .015), (.056, .029), (.066, .031), (.073, .024), (.075, .001))]
    v, f = sheet(np.array(rows), closed=True)
    f = facing(v, f, v[f].mean(1) - (place + way * .03))
    return Part('Stock', 'Stock', v, f, smooth_normals(v, f), None, rigid(v, 'Saddle'))


def stirrup(b, over):
    """A broad fender down the rider's leg, and the stirrup under the ball of the foot."""
    body = Body(False)
    turn, ankle = person_rig.Figure(body).mount(0.)['Foot.L']
    tread = R.SEAT + ankle + turn @ (body.J['ball'] - body.J['ankle'] + P(0, -.034))
    path = [(-.062, .004), (-.040, 0), (.040, 0), (.062, .004), (.066, .024), (.060, .060), (.044, .098), (.022, .124), (0, .130), (-.022, .124), (-.044, .098), (-.060, .060), (-.066, .024)]
    ring = tread + np.array([(turn @ np.array([x, 0, 0]))+ np.array([0, 0, z]) for x, z in path])
    out = [hoop('Stock', 'Stock', ring, tread + np.array([0, 0, .055]), unit(turn @ P(1., 0)), np.array([.024] * 4 + [.021, .018, .016, .015, .015, .015, .016, .018, .021]), .0055)]
    top = tread + np.array([-.004, 0, .134])
    held = [b.off(.14 + x, y, over(x, y) + .005 if y < .33 else .034) for x, y in ((.020, .15), (.030, .24), (.040, .325), (.058, .395))]
    line, marks = through([np.array(p) for p in held] + [np.array(held[-1]) * .45 + top * .55 + np.array([.004, -.012, .010]), top], 13)
    t = np.gradient(line, axis=0)
    across = unit_rows(P(1, 0) - (t @ P(1, 0) / (t * t).sum(1))[:, None] * t)
    face = unit_rows(np.cross(across, t))
    face = face * np.sign(face[:, :1])
    down = np.linspace(0, 1, 13)
    v, f = band(line, across, face, np.interp(down, [0, .3, .62, .85, 1.], [.040, .058, .062, .034, .017])[:, None], .0030)
    w = lies(line)
    free = smooth((down - .42) / .3)[:, None]
    w = R.four(w * (1 - free) + rigid(line, 'Saddle') * free)
    return out + [Part('Stock', 'Stock', v, f, smooth_normals(v, f), None, np.tile(w, (4, 1)))]


def stock(b):
    under_it = blanket(b)
    body, over = seat(b, under_it[0])
    side = body + stirrup(b, over)
    for p in side:
        if p.w is None:
            p.w = rigid(p.v, 'Saddle')
    return under_it + side + [p.flipped() for p in side] + [horn()]
