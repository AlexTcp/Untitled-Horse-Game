"""Reads a .glb back with numpy alone: meshes, skeleton and clips, posed the way the engine poses them (straight lines between keys)."""
import json
import struct
import numpy as np

KIND = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDE = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}


def matrix(t=(0, 0, 0), r=(0, 0, 0, 1), s=(1, 1, 1)):
    x, y, z, w = r
    m = np.eye(4)
    m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.asarray(s)
    m[:3, 3] = t
    return m


class Glb:
    def __init__(self, path):
        raw = open(path, 'rb').read()
        n = struct.unpack('<I', raw[12:16])[0]
        self.j = json.loads(raw[20:20 + n])
        self.bin = raw[28 + n:]
        self.nodes = self.j['nodes']
        self.name = [n.get('name', '') for n in self.nodes]
        self.at = {n: i for i, n in enumerate(self.name)}
        self.up = {c: i for i, n in enumerate(self.nodes) for c in n.get('children', [])}
        self.clips = {a['name']: self._clip(a) for a in self.j.get('animations', [])}

    def read(self, i):
        a = self.j['accessors'][i]
        v = self.j['bufferViews'][a['bufferView']]
        k, w = KIND[a['componentType']], WIDE[a['type']]
        start = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        out = np.frombuffer(self.bin, k, a['count'] * w, start).reshape(a['count'], w)
        if a.get('normalized'):
            out = out / float(np.iinfo(k).max)
        return out

    def _clip(self, a):
        out = {}
        for c in a['channels']:
            s = a['samplers'][c['sampler']]
            out[c['target']['node'], c['target']['path']] = (self.read(s['input'])[:, 0].astype(float), self.read(s['output']).astype(float), s.get('interpolation', 'LINEAR'))
        return out

    def length(self, clip):
        return max(t[-1] for t, _, _ in self.clips[clip].values())

    def pose(self, clip=None, t=0.):
        """World matrices of all nodes at time `t` of a clip."""
        c = self.clips[clip] if clip else {}
        out = {}

        def value(i, path, rest):
            if (i, path) not in c:
                return rest
            at, v, how = c[i, path]
            k = int(np.clip(np.searchsorted(at, t, 'right') - 1, 0, len(at) - 1))
            if k == len(at) - 1 or how == 'STEP':
                return v[k]
            f = np.clip((t - at[k]) / (at[k + 1] - at[k]), 0, 1)
            a, b = v[k], v[k + 1]
            if path != 'rotation':
                return a + (b - a) * f
            d = a @ b
            b, d = (-b, -d) if d < 0 else (b, d)
            if d > .99999:
                q = a + (b - a) * f
            else:
                w = np.arccos(d)
                q = (np.sin((1 - f) * w) * a + np.sin(f * w) * b) / np.sin(w)
            return q / np.linalg.norm(q)

        def go(i):
            if i in out:
                return out[i]
            n = self.nodes[i]
            m = matrix(value(i, 'translation', n.get('translation', (0, 0, 0))), value(i, 'rotation', n.get('rotation', (0, 0, 0, 1))), value(i, 'scale', n.get('scale', (1, 1, 1))))
            out[i] = go(self.up[i]) @ m if i in self.up else m
            return out[i]
        for i in range(len(self.nodes)):
            go(i)
        return out

    def path(self, clip, name, times):
        """World matrices of one node at many times of a clip, (times, 4, 4)."""
        times = np.asarray(times, float)
        i = self.at[name]
        chain = [i]
        while chain[-1] in self.up:
            chain.append(self.up[chain[-1]])
        out = np.repeat(np.eye(4)[None], len(times), 0)
        for i in reversed(chain):
            n = self.nodes[i]

            def value(path, rest):
                if (i, path) not in self.clips[clip]:
                    return np.repeat(np.array([rest], float), len(times), 0)
                at, v, _ = self.clips[clip][i, path]
                k = np.clip(np.searchsorted(at, times, 'right') - 1, 0, max(len(at) - 2, 0))
                if len(at) == 1:
                    return np.repeat(v, len(times), 0)
                f = np.clip((times - at[k]) / (at[k + 1] - at[k]), 0, 1)[:, None]
                a, b = v[k], v[k + 1]
                if path != 'rotation':
                    return a + (b - a) * f
                d = (a * b).sum(1, keepdims=True)
                b, d = np.where(d < 0, -b, b), np.abs(d)
                w = np.arccos(np.clip(d, -1, 1))
                near = w < 1e-4
                w = np.where(near, 1., w)
                q = np.where(near, a + (b - a) * f, (np.sin((1 - f) * w) * a + np.sin(f * w) * b) / np.sin(w))
                return q / np.linalg.norm(q, axis=1, keepdims=True)
            t, r, s = value('translation', n.get('translation', (0, 0, 0))), value('rotation', n.get('rotation', (0, 0, 0, 1))), value('scale', n.get('scale', (1, 1, 1)))
            x, y, z, w = r.T
            m = np.zeros((len(times), 4, 4))
            m[:, 0, 0], m[:, 0, 1], m[:, 0, 2] = 1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)
            m[:, 1, 0], m[:, 1, 1], m[:, 1, 2] = 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)
            m[:, 2, 0], m[:, 2, 1], m[:, 2, 2] = 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)
            m[:, :3, :3] *= s[:, None, :]
            m[:, :3, 3], m[:, 3, 3] = t, 1
            out = out @ m
        return out

    def meshes(self):
        """(node name, material name, points, normals, faces, weights by node or None, extras) for every surface."""
        for i, n in enumerate(self.nodes):
            if 'mesh' not in n:
                continue
            for p in self.j['meshes'][n['mesh']]['primitives']:
                a = {k: self.read(v) for k, v in p['attributes'].items()}
                f = self.read(p['indices']).reshape(-1, 3).astype(int)
                yield n.get('name', ''), self.j['materials'][p['material']]['name'] if 'material' in p else '', a, f, self.j['skins'][n['skin']] if 'skin' in n else None

    def posed(self, attributes, skin, world, node=None):
        """Points and normals of a skinned surface in a pose."""
        v = np.concatenate([attributes['POSITION'], np.ones((len(attributes['POSITION']), 1))], 1)
        n = attributes['NORMAL']
        back = self.read(skin['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)
        joints = np.array([world[j] @ b for j, b in zip(skin['joints'], back)])
        w, k = attributes['WEIGHTS_0'].astype(float), attributes['JOINTS_0'].astype(int)
        m = (joints[k] * w[:, :, None, None]).sum(1)
        out = np.einsum('nij,nj->ni', m, v)[:, :3]
        nn = np.einsum('nij,nj->ni', m[:, :3, :3], n)
        return out, nn / np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
