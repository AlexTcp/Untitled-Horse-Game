"""Where the reins run: shared by tack, jockey and the checks, so that the hands are where the leather is. Numpy only.

The end of the rein in the jockey's hand rides on the horse's neck. `GRIP` is where it lies on the mean of the gallop, against the `Saddle`
bone; `weights()` says which bones of the neck carry it, `rest()` where that puts it on the standing horse, and `held(pose)` where it is in any
pose, against the saddle again.
"""
import functools
import numpy as np
import horse_data
import horse_gaits
import horse_rig as R
from horse_shape import H

GRIP = {'.L': np.array([.070, -.655, .098]), '.R': np.array([-.070, -.655, .098])}          # left, back, up (the model's axes)
BIT = {'.L': H(.488, -.112, .055), '.R': H(.488, -.112, -.055)}                             # the bit's rings, on the standing horse


@functools.lru_cache(None)
def weights():
    """One row for the hand's place on the neck, the same for both sides."""
    d = horse_data.horse()
    on = d['part'] == 0
    p = R.SEAT + (GRIP['.L'] + GRIP['.R']) / 2
    return R.near_weights(np.array([p + [0, 0, .05]]), d['v'][on], d['w'][on], 24)[0]


def carried(pose, w):
    """The matrix (3, 4) by which weights `w` carry a point in a pose."""
    m = np.zeros((3, 4))
    for i in np.nonzero(w)[0]:
        r, h = pose[R.NAMES[i]]
        m[:, :3] += w[i] * r
        m[:, 3] += w[i] * (h - r @ R.HEAD[R.NAMES[i]])
    return m


def to_saddle(pose, p):
    r, h = pose['Saddle']
    return r.T @ (p - h)


@functools.lru_cache(None)
def mean_pose():
    """The gallop's poses, one in three frames."""
    g = horse_gaits.gallop()
    return [R.stand(*g.pose(i / 10)) for i in range(10)]


@functools.lru_cache(None)
def rest(side='.L'):
    """Where the end of the rein lies on the standing horse."""
    a, b = [], []
    for pose in mean_pose():
        m = carried(pose, weights())
        r, h = pose['Saddle']
        a.append(r.T @ m[:, :3])
        b.append(GRIP[side] - r.T @ (m[:, 3] - h))
    return np.linalg.lstsq(np.concatenate(a), np.concatenate(b), rcond=None)[0]


def held(pose, side='.L'):
    m = carried(pose, weights())
    return to_saddle(pose, m[:, :3] @ rest(side) + m[:, 3])


def bit(pose, side='.L'):
    r, h = pose['Head']
    return to_saddle(pose, r @ (BIT[side] - R.HEAD['Head']) + h)


if __name__ == '__main__':
    np.set_printoptions(precision=3, suppress=True)
    print('on the standing horse', rest(), 'by', {R.NAMES[i]: round(float(x), 2) for i, x in enumerate(weights()) if x})
    for name, long, _, pose in horse_gaits.clips():
        p = np.array([held(R.stand(*pose(t))) for t in np.linspace(0, long, 9)])
        print('%-18s' % name, 'ahead %.3f..%.3f  up %.3f..%.3f  aside %.3f..%.3f' % (-p[:, 1].max(), -p[:, 1].min(), p[:, 2].min(), p[:, 2].max(), p[:, 0].min(), p[:, 0].max()))
