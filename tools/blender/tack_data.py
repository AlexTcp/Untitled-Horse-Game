"""The finished tack as plain arrays, worked out by the numpy scripts and kept between builds. `python tools/blender/tack_data.py` makes them."""
import numpy as np
from cached import cached

MESHES = ['Saddle', 'Cloth', 'Bridle', 'Reins', 'Girth', 'Blinkers', 'Stock', 'Blanket', 'Roll', 'Halter', 'Wraps', 'Flowers']
MATERIALS = ['Leather', 'Steel', 'Cloth', 'Girth', 'Blinkers', 'Saddle', 'Iron', 'Stock', 'Blanket', 'Roll', 'Halter', 'Brass', 'WrapF', 'WrapH', 'Flower', 'Leaf']


def tack(say=print):
    """v, n: points and normals; f: faces; uv: per corner; w: weights (points, bones of `horse_rig.NAMES`); which mesh (`o`, `po`) and material
    (`m`) each face, and which mesh each point, belongs to."""
    def make():
        import tack_mesh
        parts = tack_mesh.tack(say)
        start = np.cumsum([0] + [len(p.v) for p in parts])
        return dict(v=np.concatenate([p.v for p in parts]), n=np.concatenate([p.n for p in parts]), f=np.concatenate([p.f + s for p, s in zip(parts, start)]),
                    uv=np.concatenate([p.uv for p in parts]), w=np.concatenate([p.w for p in parts]),
                    o=np.concatenate([np.full(len(p.f), MESHES.index(p.mesh)) for p in parts]), po=np.concatenate([np.full(len(p.v), MESHES.index(p.mesh)) for p in parts]),
                    m=np.concatenate([np.full(len(p.f), MATERIALS.index(p.material)) for p in parts]))
    return cached('tack', ['sdf.py', 'remesh.py', 'casting.py', 'horse_shape.py', 'horse_coat.py', 'horse_mesh.py', 'horse_rig.py', 'horse_gaits.py', 'jockey_shape.py', 'jockey_mesh.py',
                           'reins.py', 'tack_mesh.py', 'tack_stock.py', 'tack_gear.py', 'person_shape.py', 'person_rig.py'], make, say)


def only(d, o):
    """The arrays of one mesh: points, faces, normals, uv, weights, and the material of each face."""
    on = np.nonzero(d['po'] == o)[0]
    to = np.full(len(d['v']), -1)
    to[on] = np.arange(len(on))
    fs = d['o'] == o
    return d['v'][on], to[d['f'][fs]], d['n'][on], d['uv'][fs], d['w'][on], d['m'][fs]


if __name__ == '__main__':
    d = tack()
    print(len(d['v']), 'points', len(d['f']), 'faces')
