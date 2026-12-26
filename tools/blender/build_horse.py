"""Builds assets/models/horse.glb: `blender --background --factory-startup --python tools/blender/build_horse.py`.

The slow parts (clay, net, weights) are numpy and kept in .tmp/cache, so a second build takes seconds. `python tools/blender/horse_data.py` makes
them without Blender. Prints the planted feet's height and slip at the end (`check_gaits.py`).

Ground covered in one cycle, for setting the phase from the speed: gallops 7.1 m, canter 3.4 m, trot 2.75 m, walk 1.7 m. Change between gaits with a short
cross-fade at equal phase; do not hold a mix of two (half way from canter to gallop a hind foot sinks 12 cm). `break` moves off as 4 t^2 metres
(2.56 m and 6.4 m/s at its end, 0.8 s) and hands over to `gallop_left` at phase 0.
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import horse_data                   # noqa: E402
import horse_gaits                  # noqa: E402
import horse_rig                    # noqa: E402
import rigging                      # noqa: E402

OUT = os.path.join(HERE, '..', '..', 'assets', 'models', 'horse.glb')
COLOURS = {'Coat': ((.42, .20, .09), .45), 'Hair': ((.045, .035, .03), .6), 'Hoof': ((.20, .17, .15), .5), 'Eye': ((.03, .018, .015), .1)}


def main():
    t0 = time.time()
    d = horse_data.horse()
    rigging.empty()
    rig = rigging.armature(horse_rig.BONES)
    body = rigging.mesh('Horse', d['v'], d['f'], d['n'], [rigging.material(m, *COLOURS[m]) for m in horse_data.MATERIALS], d['m'], (d['uv0'], d['uv1']), d['colour'])
    rigging.skin(body, rig, horse_rig.NAMES, d['w'])
    acts = []
    for name, long, loops, pose in horse_gaits.clips():
        n = round(long * horse_gaits.FPS)
        poses = [horse_rig.stand(*pose(i / horse_gaits.FPS)) for i in range(n if loops else n + 1)]
        acts.append(rigging.action(rig, name, poses + poses[:1] if loops else poses))
        print('  %-20s %3d frames' % (name, n))
    rigging.play(rig, acts[0])
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    rigging.export(OUT, [rig, body])
    print('horse: %d points, %d triangles, %d bones, %d clips, %.0f s' % (len(d['v']), len(d['f']), len(horse_rig.BONES), len(acts), time.time() - t0))
    import check_gaits
    check_gaits.report(OUT)


main()
