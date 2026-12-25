"""The finished horse as plain arrays (points, faces, masks, maps, weights), worked out by the numpy scripts and kept between builds."""
import numpy as np
from cached import cached

CLAY = ['sdf.py', 'remesh.py', 'horse_shape.py', 'horse_coat.py']
MATERIALS = ['Coat', 'Hair', 'Hoof', 'Eye']


def half(say=print):
    import horse_coat

    def make():
        h = horse_coat.half_coat(say)
        return dict(v=h['v'], f=h['f'], n=h['n'], tag=h['tag'], ring_f=h['rings']['f'], ring_h=h['rings']['h'])
    z = cached('half', CLAY, make, say)
    return dict(v=z['v'], f=z['f'], n=z['n'], tag=z['tag'], rings={'f': z['ring_f'], 'h': z['ring_h']})


def horse(say=print):
    """v, n: points and normals; f: faces; m: material of each face; uv0, uv1: per corner; colour: points mask, openness, dapples; w: weights
    (points, bones of `horse_rig.NAMES`); part: which part each point belongs to."""
    def make():
        import horse_mesh
        import horse_rig
        parts = horse_mesh.horse(half(say), say=say)
        weights = horse_rig.weigh(parts)
        start = np.cumsum([0] + [len(p.v) for p in parts])
        return dict(v=np.concatenate([p.v for p in parts]), n=np.concatenate([p.n for p in parts]), f=np.concatenate([p.f + s for p, s in zip(parts, start)]),
                    m=np.concatenate([np.full(len(p.f), MATERIALS.index(p.material)) for p in parts]), uv0=np.concatenate([p.uv0 for p in parts]),
                    uv1=np.concatenate([p.uv1 for p in parts]), colour=np.concatenate([np.stack([p.points, p.shade, p.dapple], 1) for p in parts]),
                    w=np.concatenate(weights), part=np.concatenate([np.full(len(p.v), i) for i, p in enumerate(parts)]), names=np.array([p.name for p in parts]))
    return cached('horse', CLAY + ['horse_mesh.py', 'horse_rig.py'], make, say)


if __name__ == '__main__':
    d = horse()
    print(len(d['v']), 'points', len(d['f']), 'faces')
