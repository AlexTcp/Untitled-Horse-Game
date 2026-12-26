"""Builds assets/models/jockey.glb: `blender --background --factory-startup --python tools/blender/build_jockey.py`.

One mesh to a material (his goggles twice, over the eyes and up on the cap), bound to his own skeleton, whose origin sits on the horse's `Saddle` bone. His rides are worked out against the horse's
own clips (`jockey_rig.py`), so build him again after changing the horse's gaits. Prints how his hands keep to the reins.

`ride` and `drive` belong to the gallops (same phase, either lead), `sit`, `salute` and `pat` to `alert`, `easy` to `canter`, `post` to `trot`. Out of the gate, `sit` fades into `ride`
over about half a second while the horse plays `break`.
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import jockey_data                  # noqa: E402
import jockey_rig                   # noqa: E402
import rigging                      # noqa: E402

OUT = os.path.join(HERE, '..', '..', 'assets', 'models', 'jockey.glb')
COLOURS = {'Silk': ((.43, .12, .17), .45), 'Cap': ((.43, .12, .17), .4), 'Breeches': ((.86, .84, .78), .7), 'Boot': ((.03, .025, .025), .25), 'Skin': ((.70, .46, .33), .6),
           'Goggle': ((.02, .02, .025), .1), 'Glove': ((.82, .78, .70), .7), 'GoggleUp': ((.02, .02, .025), .1), 'Chin': ((.05, .05, .055), .5)}


def main():
    t0 = time.time()
    d = jockey_data.jockey()
    rigging.empty()
    rig = rigging.armature(jockey_rig.SKELETON.bones)
    obs, count = [], {}
    for i, name in enumerate(jockey_data.MATERIALS):
        v, f, n, uv, w = jockey_data.only(d, i)
        ob = rigging.mesh(name, v, f, n, [rigging.material(name, *COLOURS[name])], None, (uv,) if name == 'Silk' else ())
        rigging.skin(ob, rig, jockey_rig.NAMES, w)
        obs.append(ob)
        count[name] = len(f)
    acts = []
    for name, long, loops, pose in jockey_rig.clips():
        n = round(long * 30)
        poses = [pose(i / 30) for i in range(n if loops else n + 1)]
        acts.append(rigging.action(rig, name, poses + poses[:1] if loops else poses))
    rigging.play(rig, acts[0])
    rigging.export(OUT, [rig] + obs)
    print('jockey: %d points, %d triangles %s, %d bones, %d clips, %.0f s' % (len(d['v']), sum(count.values()), count, len(jockey_rig.NAMES), len(acts), time.time() - t0))


main()
