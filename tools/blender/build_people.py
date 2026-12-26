"""Builds assets/models/man.glb and woman.glb: `blender --background --factory-startup --python tools/blender/build_people.py [-- man]`.

A person in everything they could wear, one mesh to a garment, bound to a skeleton that stands on the ground between the feet and looks along -Y
(+Z in the game). The game takes the garments a figure needs (`game/Figures/Person.cs`) and colours them.
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import person_data                  # noqa: E402
import person_rig                   # noqa: E402
import rigging                      # noqa: E402
from jockey_data import only        # noqa: E402

OUT = os.path.join(HERE, '..', '..', 'assets', 'models')


def build(kind):
    t0 = time.time()
    body, d = person_data.person(kind)
    d = dict(d, uv=d['f'][:, :, None] * [0., 0.])
    figure = person_rig.Figure(body)
    rigging.empty()
    rig = rigging.armature(figure.s.bones)
    obs = []
    for i, name in enumerate(person_data.EVERY):
        v, f, n, _, w = only(d, i)
        if len(f):
            ob = rigging.mesh(name + 'Mesh', v, f, n, [rigging.material(name, (.6, .6, .6))])
            rigging.skin(ob, rig, figure.s.names, w)
            obs.append(ob)
    acts = []
    for name, long, pose in figure.clips():
        poses = [pose(i / 30) for i in range(round(long * 30))]
        acts.append(rigging.action(rig, name + '-loop', poses + poses[:1]))
    rigging.play(rig, acts[0])
    rigging.export(os.path.join(OUT, kind + '.glb'), [rig] + obs)
    print('PERSON %s: %d triangles in %d garments, %d clips, %.0f s' % (kind, len(d['f']), len(obs), len(acts), time.time() - t0))


for k in (sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ['man', 'woman']):
    build(k)
