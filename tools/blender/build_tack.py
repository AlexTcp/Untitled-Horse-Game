"""Builds assets/models/tack.glb: `blender --background --factory-startup --python tools/blender/build_tack.py`.

Racing tack on the horse's own skeleton (same bones, same rest pose), so the game can lay its meshes over the horse and move them with the same
pose. The leather that touches the horse follows the skin under it; seat and irons keep to the `Saddle` bone, where the jockey is.

The number goes on `Cloth`: `UV0` runs 0 to 1 over a panel of 0.50 by 0.42 m on each side and reads the right way round on both, so one picture
serves. In the middle of that square, u 0.27 to 0.73 and v 0.25 to 0.95, neither the flap nor the rider's leg covers it at any time in the stride.
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import horse_rig                    # noqa: E402
import rigging                      # noqa: E402
import tack_data                    # noqa: E402

OUT = os.path.join(HERE, '..', '..', 'assets', 'models', 'tack.glb')
COLOURS = {'Leather': ((.105, .033, .014), .45), 'Steel': ((.55, .56, .58), .3), 'Cloth': ((.86, .84, .78), .8), 'Girth': ((.72, .69, .62), .8), 'Blinkers': ((.012, .045, .024), .7),
           'Saddle': ((.105, .033, .014), .45), 'Iron': ((.55, .56, .58), .3), 'Stock': ((.22, .09, .04), .4), 'Blanket': ((.45, .08, .10), .95),
           'Roll': ((.86, .84, .78), .95), 'Halter': ((.12, .05, .02), .45), 'Brass': ((.62, .42, .16), .3), 'WrapF': ((.80, .80, .78), .9), 'WrapH': ((.80, .80, .78), .9), 'Flower': ((.43, .12, .17), .8), 'Leaf': ((.12, .24, .08), .9)}


def main():
    t0 = time.time()
    d = tack_data.tack()
    rigging.empty()
    rig = rigging.armature(horse_rig.BONES)
    obs, count = [], {}
    for i, name in enumerate(tack_data.MESHES):
        v, f, n, uv, w, m = tack_data.only(d, i)
        used = sorted(set(m.tolist()))
        names = [tack_data.MATERIALS[k] for k in used]
        ob = rigging.mesh(name, v, f, n, [rigging.material(x, *COLOURS[x]) for x in names], [used.index(k) for k in m.tolist()], (uv,) if name in ('Cloth', 'Flowers') else ())
        rigging.skin(ob, rig, horse_rig.NAMES, w)
        obs.append(ob)
        count[name] = len(f)
    rigging.export(OUT, [rig] + obs, animations=False)
    print('tack: %d points, %d triangles %s, %d bones, %.0f s' % (len(d['v']), sum(count.values()), count, len(horse_rig.BONES), time.time() - t0))


main()
