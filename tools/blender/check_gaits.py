"""Measures the feet of the finished horse.glb: how far a planted foot leaves the ground or slips against it, and that no hoof sinks into it.
`python tools/blender/check_gaits.py [horse.glb]`. The clips are read back from the file and followed between their keys, as the engine does.
"""
import os
import sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glb import Glb                 # noqa: E402

LEFT = {'RH': (.00, .21), 'LH': (.11, .32), 'RF': (.31, .51), 'LF': (.45, .65)}
SWAP = {'RH': 'LH', 'LH': 'RH', 'RF': 'LF', 'LF': 'RF'}
# Clip: metres a stride, and when each foot is down.
PLAN = {'gallop_left': (7.1, LEFT), 'gallop_right': (7.1, {SWAP[k]: v for k, v in LEFT.items()}),
        'canter': (3.4, {'RH': (.00, .34), 'LH': (.24, .58), 'RF': (.26, .60), 'LF': (.45, .79)}),
        'trot': (2.75, {'LH': (.00, .40), 'RF': (.00, .40), 'RH': (.50, .90), 'LF': (.50, .90)}),
        'walk': (1.7, {'LH': (.00, .62), 'LF': (.25, .87), 'RH': (.50, 1.12), 'RF': (.75, 1.37)})}
BONE = {'LF': 'HoofF.L', 'RF': 'HoofF.R', 'LH': 'HoofH.L', 'RH': 'HoofH.R'}
LIMIT = .02


def hooves(g):
    """The points of each hoof's rim on the ground, against its bone, and the one furthest forward."""
    rest = g.pose()
    out = {}
    for name, mat, a, f, skin in g.meshes():
        if mat != 'Hoof':
            continue
        for leg, bone in BONE.items():
            k = skin['joints'].index(g.at[bone])
            on = (a['JOINTS_0'][:, 0] == k) & (a['POSITION'][:, 1] < .004)
            p = a['POSITION'][on].astype(float)
            local = np.linalg.inv(rest[g.at[bone]])
            p = p @ local[:3, :3].T + local[:3, 3]
            out[leg] = p, int(np.argmax(a['POSITION'][on][:, 2]))
    return out


def follow(g, clip, hoof, bone, times):
    """The toe's place and the hoof's lowest height at the given times."""
    m = g.path(clip, bone, np.asarray(times) % g.length(clip))
    p = np.einsum('tij,pj->tpi', m[:, :3, :3], hoof[0]) + m[:, None, :3, 3]
    return p[:, hoof[1]], p[:, :, 1].min(1)


def report(path):
    g = Glb(path)
    feet = hooves(g)
    worst = 0
    clips = {c.replace('-loop', ''): c for c in g.clips}
    print('planted feet, from', os.path.basename(path), '(cm)')
    for clip, (stride, plan) in PLAN.items():
        name = clips[clip]
        long = g.length(name)
        for leg, (on, off) in plan.items():
            t = np.linspace(on, off, 121)
            toe, low = follow(g, name, feet[leg], BONE[leg], t * long)
            line = toe[:, 2] + stride * t
            slip = line - (line.max() + line.min()) / 2
            side = toe[:, 0] - toe[:, 0].mean()
            air, _ = follow(g, name, feet[leg], BONE[leg], np.linspace(off, on + 1, 121) * long)
            _, under = follow(g, name, feet[leg], BONE[leg], np.linspace(0, 1, 301) * long)
            print('  %-13s %s  down %.2f-%.2f  height %+.2f..%+.2f  slip +-%.2f  sideways +-%.2f  | in the air up to %3.0f, never below %+.1f'
                  % (clip, leg, on, off, low.min() * 100, low.max() * 100, np.abs(slip).max() * 100, np.abs(side).max() * 100, air[:, 1].max() * 100, under.min() * 100))
            worst = max(worst, np.abs(low).max(), np.abs(slip).max())
    print('  worst %.2f cm of %.0f allowed: %s' % (worst * 100, LIMIT * 100, 'ok' if worst <= LIMIT else 'TOO MUCH'))
    return worst


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    sys.exit(report(sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, '..', '..', 'assets', 'models', 'horse.glb')) > LIMIT)
