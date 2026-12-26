"""The finished jockey as plain arrays, worked out by the numpy scripts and kept between builds. `python tools/blender/jockey_data.py` makes them."""
import numpy as np
from cached import cached

MATERIALS = ['Silk', 'Cap', 'Breeches', 'Boot', 'Skin', 'Goggle', 'Glove', 'GoggleUp', 'Chin']


def jockey(say=print):
    """v, n: points and normals; f: faces; uv: per corner; w: weights (points, bones of `jockey_rig.NAMES`); m, pm: material of each face and point."""
    def make():
        import jockey_mesh
        import jockey_rig
        from casting import join, table
        pieces = jockey_mesh.jockey(say)
        for p in pieces:
            p.w = jockey_rig.weigh(p.v, p.material)
        v, f, n, uv = join(pieces)
        return dict(v=v, f=f, n=n, uv=uv, w=table(pieces, jockey_rig.NAMES), m=np.concatenate([np.full(len(p.f), MATERIALS.index(p.material)) for p in pieces]),
                    pm=np.concatenate([np.full(len(p.v), MATERIALS.index(p.material)) for p in pieces]))
    return cached('jockey', ['sdf.py', 'remesh.py', 'casting.py', 'jockey_shape.py', 'jockey_mesh.py', 'jockey_rig.py'], make, say)


def only(d, m):
    """The part of the arrays made of one material: points, faces, normals, uv, weights."""
    on = np.nonzero(d['pm'] == m)[0]
    to = np.full(len(d['v']), -1)
    to[on] = np.arange(len(on))
    fs = d['m'] == m
    return d['v'][on], to[d['f'][fs]], d['n'][on], d['uv'][fs], d['w'][on]


if __name__ == '__main__':
    d = jockey()
    print(len(d['v']), 'points', len(d['f']), 'faces')
