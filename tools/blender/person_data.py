"""The people as plain arrays, kept between builds. `python tools/blender/person_data.py man woman` makes them."""
import sys
import numpy as np
from cached import cached
from person_mesh import EVERY
from person_shape import Body


def person(kind, say=print):
    """v, n: points and normals; f: faces; w: weights (points, bones of the skeleton); m, pm: garment of each face and point (its place in EVERY)."""
    def make():
        import person_mesh
        import person_rig
        from casting import join, table
        body, pieces = person_mesh.person(kind == 'woman', say)
        for p in pieces:
            p.w = person_rig.weigh(body, p.v, p.material)
        v, f, n, _ = join(pieces)
        return dict(v=v, f=f, n=n, w=table(pieces, person_rig.skeleton(body).names), m=np.concatenate([np.full(len(p.f), EVERY.index(p.material)) for p in pieces]),
                    pm=np.concatenate([np.full(len(p.v), EVERY.index(p.material)) for p in pieces]))
    return Body(kind == 'woman'), cached(kind, ['sdf.py', 'remesh.py', 'casting.py', 'person_shape.py', 'person_mesh.py', 'person_rig.py', 'jockey_shape.py', 'jockey_mesh.py'], make, say)


if __name__ == '__main__':
    for k in sys.argv[1:] or ['man', 'woman']:
        d = person(k)[1]
        print(k, len(d['v']), 'points', len(d['f']), 'faces')
