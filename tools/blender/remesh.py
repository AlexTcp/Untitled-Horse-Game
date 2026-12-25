"""An even net of triangles over a form, its density set place by place, with lines kept where the form needs them. Numpy only.

`Net` holds half a body (the +X side), its open edge on x = 0. `relax` splits long edges, folds away short ones, turns the rest for even
corners and slides points along the surface until every edge is near the length `size` asks for. `score` cuts a line into the net where a
function changes sign (an eyelid, the coronet), and that line then stays through any further `relax`.
"""
import numpy as np


def key(a, b):
    return (a, b) if a < b else (b, a)


def to_zero(g, p, flat, e=1e-4):
    """Points moved onto g = 0 along its slope."""
    grad = np.stack([(g(p + d) - g(p - d)) / (2 * e) for d in np.eye(3) * e], 1)
    grad[flat, 0] = 0.
    return p - (g(p) / np.maximum((grad * grad).sum(1), 1e-6))[:, None] * grad


class Net:
    def __init__(self, verts, faces):
        """`faces`: triangles or quads."""
        self.v = [np.array(p, float) for p in verts]
        self.f = {}
        self.at = [set() for _ in self.v]
        self.line = {}                # the kept edges: key -> name
        self.rules = {}               # what a named line runs along: name -> the function that is zero on it
        self.next = 0
        for q in faces:
            q = [int(i) for i in q]
            if len(q) == 4:
                p = [self.v[i] for i in q]
                if np.sum((p[0] - p[2]) ** 2) <= np.sum((p[1] - p[3]) ** 2):
                    tris = ((q[0], q[1], q[2]), (q[0], q[2], q[3]))
                else:
                    tris = ((q[0], q[1], q[3]), (q[1], q[2], q[3]))
            else:
                tris = (tuple(q),)
            for t in tris:
                if len(set(t)) == 3:
                    self.add(t)

    # ---- the net itself --------------------------------------------------------------------------------------------------

    def add(self, t):
        self.f[self.next] = t
        for i in t:
            self.at[i].add(self.next)
        self.next += 1
        return self.next - 1

    def drop_face(self, k):
        for i in self.f.pop(k):
            self.at[i].discard(k)

    def shared(self, a, b):
        return self.at[a] & self.at[b]

    def around(self, a):
        out = set()
        for k in self.at[a]:
            out.update(self.f[k])
        out.discard(a)
        return out

    def edges(self):
        out = set()
        for a, b, c in self.f.values():
            out.add(key(a, b))
            out.add(key(b, c))
            out.add(key(c, a))
        return out

    def rim(self, a, b):
        return len(self.shared(a, b)) == 1

    def mid(self, a):
        return self.v[a][0] == 0.

    def live(self):
        return [i for i, s in enumerate(self.at) if s]

    def new(self, p):
        self.v.append(np.array(p, float))
        self.at.append(set())
        return len(self.v) - 1

    def split(self, a, b, p=None):
        m = self.new((self.v[a] + self.v[b]) / 2 if p is None else p)
        for k in list(self.shared(a, b)):
            t = self.f[k]
            self.drop_face(k)
            self.add(tuple(m if i == b else i for i in t))
            self.add(tuple(m if i == a else i for i in t))
        name = self.line.pop(key(a, b), None)
        if name:
            self.line[key(a, m)] = self.line[key(m, b)] = name
        return m

    # ---- evening out -----------------------------------------------------------------------------------------------------

    def _kept(self, on):
        """What holds a point: how many kept or open edges meet in it."""
        out = {}
        for a, b in on:
            if key(a, b) in self.line or self.rim(a, b):
                out[a] = out.get(a, 0) + 1
                out[b] = out.get(b, 0) + 1
        return out

    def relax(self, size, project, rounds=6, still=(), step=.6):
        """`size(P)` gives the wanted edge length at points, `project(P, flat)` puts points back on the form. `still`: points not to move."""
        still = set(still)
        for r in range(rounds):
            want = size(np.array(self.v))
            # Long edges are cut in two.
            for _ in range(3):
                e = np.array(sorted(self.edges()))
                v = np.array(self.v)
                if len(want) < len(v):
                    want = np.concatenate([want, size(v[len(want):])])
                long = np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1) / ((want[e[:, 0]] + want[e[:, 1]]) / 2)
                order = np.argsort(-long)
                order = order[long[order] > 1.36]
                if not len(order):
                    break
                touched = set()
                for i in order:
                    a, b = int(e[i, 0]), int(e[i, 1])
                    fs = self.shared(a, b)
                    if any(k in touched for k in fs):
                        continue
                    before = self.next
                    self.split(a, b)
                    touched.update(range(before, self.next))
            v = np.array(self.v)
            if len(want) < len(v):
                want = np.concatenate([want, size(v[len(want):])])
            # Short ones are folded away.
            e = np.array(sorted(self.edges()))
            held = self._kept(map(tuple, e))
            short = np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1) / ((want[e[:, 0]] + want[e[:, 1]]) / 2)
            for i in np.argsort(short):
                if short[i] > .72:
                    break
                self.fold(int(e[i, 0]), int(e[i, 1]), held, want, still)
            # Edges turn where that evens out how many meet in a point.
            for a, b in sorted(self.edges()):
                self.turn(a, b)
            self.slide(project, step, still)
        return self

    def fold(self, a, b, held, want, still=()):
        fs = self.shared(a, b)
        if not fs or a in still and b in still:
            return False
        kept = key(a, b) in self.line or len(fs) == 1
        ha, hb = held.get(a, 0), held.get(b, 0)
        if ha and hb and not kept:
            return False
        # A point where lines meet or end stays; so does one on a line, against one off it.
        if b in still or (hb > 0 and hb != 2) or (hb == 2 and ha == 0):
            a, b, ha, hb = b, a, hb, ha
        if b in still or (hb > 0 and hb != 2):
            return False
        if ha == 0 and hb == 0 and a not in still:
            p = (self.v[a] + self.v[b]) / 2
        elif ha == 2 and hb == 2 and a not in still:
            p = (self.v[a] + self.v[b]) / 2
        else:
            p = self.v[a]
        ra, rb = self.around(a), self.around(b)
        if len(ra & rb) != len(fs):
            return False
        for c in (ra | rb) - {a, b}:
            if np.linalg.norm(self.v[c] - p) > 1.4 * (want[a] + want[c]) / 2:
                return False
        for i, o in ((a, b), (b, a)):
            for k in self.at[i]:
                t = self.f[k]
                if o in t:
                    continue
                q = [self.v[j] for j in t]
                n0 = np.cross(q[1] - q[0], q[2] - q[0])
                q = [p if j == i else self.v[j] for j in t]
                n1 = np.cross(q[1] - q[0], q[2] - q[0])
                if n0 @ n1 < .25 * np.linalg.norm(n0) * np.linalg.norm(n1) or np.linalg.norm(n1) < 1e-9:
                    return False
        for k in list(fs):
            self.drop_face(k)
        for k in list(self.at[b]):
            t = self.f[k]
            self.drop_face(k)
            self.add(tuple(a if j == b else j for j in t))
        self.line.pop(key(a, b), None)
        for c in rb:
            name = self.line.pop(key(b, c), None)
            if name and c != a:
                self.line[key(a, c)] = name
        self.v[a] = np.array(p, float)
        return True

    def turn(self, a, b):
        fs = self.shared(a, b)
        if len(fs) != 2 or key(a, b) in self.line:
            return False
        k1, k2 = fs
        c = next(i for i in self.f[k1] if i not in (a, b))
        d = next(i for i in self.f[k2] if i not in (a, b))
        if c == d or self.shared(c, d) or (self.mid(c) and self.mid(d)):
            return False
        if d in self.around(c):
            return False

        def off(i, more):
            open_ = any(self.rim(i, j) for j in self.around(i))
            return (len(self.around(i)) + more - (4 if open_ else 6)) ** 2
        now = sum(off(i, 0) for i in (a, b, c, d))
        then = off(a, -1) + off(b, -1) + off(c, 1) + off(d, 1)
        pa, pb, pc, pd = (self.v[i] for i in (a, b, c, d))

        def worst(*tris):
            out = 1.
            for p, q, s in tris:
                for x, y, z in ((p, q, s), (q, s, p), (s, p, q)):
                    u, w = y - x, z - x
                    out = min(out, 1 - (u @ w) / max(1e-12, np.linalg.norm(u) * np.linalg.norm(w)))
            return out
        w0, w1 = worst((pa, pb, pc), (pa, pb, pd)), worst((pc, pd, pa), (pc, pd, pb))
        if not (then < now and w1 > .3 * w0 or then == now and w1 > w0 * 1.1 or w1 > w0 * 3):
            return False
        # The two faces about the turned edge, wound as they were.
        t1 = self.f[k1]
        i = t1.index(c)
        x, y = t1[(i + 1) % 3], t1[(i + 2) % 3]           # c, x, y with x-y the old edge
        n0 = np.cross(self.v[x] - pc, self.v[y] - pc)
        t2 = self.f[k2]
        n0 = n0 + np.cross(self.v[t2[1]] - self.v[t2[0]], self.v[t2[2]] - self.v[t2[0]])
        f1, f2 = (c, x, d), (c, d, y)
        for t in (f1, f2):
            n1 = np.cross(self.v[t[1]] - self.v[t[0]], self.v[t[2]] - self.v[t[0]])
            if n1 @ n0 < .5 * np.linalg.norm(n1) * np.linalg.norm(n0) or np.linalg.norm(n1) < 1e-10:
                return False
        self.drop_face(k1)
        self.drop_face(k2)
        self.add(f1)
        self.add(f2)
        return True

    def slide(self, project, step=.6, still=()):
        """Each point toward the middle of its neighbours, along the surface; one on a line only along that line."""
        e = np.array(sorted(self.edges()))
        v = np.array(self.v)
        kept = np.array([key(a, b) in self.line or self.rim(a, b) for a, b in map(tuple, e)])
        n = len(v)
        total, count = np.zeros((n, 3)), np.zeros(n)
        for i, j in ((0, 1), (1, 0)):
            np.add.at(total, e[:, i], v[e[:, j]])
            np.add.at(count, e[:, i], 1)
        ltotal, lcount = np.zeros((n, 3)), np.zeros(n)
        k = e[kept]
        for i, j in ((0, 1), (1, 0)):
            np.add.at(ltotal, k[:, i], v[k[:, j]])
            np.add.at(lcount, k[:, i], 1)
        live = count > 0
        aim = v.copy()
        free = live & (lcount == 0)
        aim[free] = total[free] / count[free][:, None]
        on = live & (lcount == 2)
        aim[on] = ltotal[on] / 2
        if still:
            hold = np.array(sorted(still))
            aim[hold] = v[hold]
        move = (aim - v) * step
        nrm = self.normals(v)
        slip = free
        move[slip] -= (move[slip] * nrm[slip]).sum(1, keepdims=True) * nrm[slip]
        out = v + move
        flat = v[:, 0] == 0.
        out[flat, 0] = 0.
        idx = np.nonzero(live & ((lcount == 0) | (lcount == 2)))[0]
        if still:
            idx = idx[~np.isin(idx, hold)]
        out[idx] = project(out[idx], flat[idx])
        for name, g in self.rules.items():
            mine = np.array(sorted({i for k, m in self.line.items() if m == name for i in k} & set(idx.tolist())), int)
            for _ in range(3 if len(mine) else 0):
                out[mine] = project(to_zero(g, out[mine], flat[mine]), flat[mine])
        for i in idx:
            self.v[i] = out[i]

    def normals(self, v=None):
        v = np.array(self.v) if v is None else v
        f = np.array(list(self.f.values()))
        c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
        n = np.zeros_like(v)
        for i in range(3):
            np.add.at(n, f[:, i], c)
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)

    # ---- lines -----------------------------------------------------------------------------------------------------------

    def score(self, g, name, project, near=.28, within=None):
        """Cut the net along g(P) = 0, only where `within(P)` holds (all of an edge). Points close to the line are drawn onto it first."""
        self.rules[name] = g
        v = np.array(self.v)
        val = g(v)
        ok = np.ones(len(v), bool) if within is None else within(v)
        e = np.array(sorted(self.edges()))
        cross = (val[e[:, 0]] * val[e[:, 1]] < 0) & ok[e[:, 0]] & ok[e[:, 1]]
        lock = {i for k in self.line for i in k}
        # The point of an edge that lies close to the line moves to the crossing.
        best = {}
        for a, b in e[cross]:
            t = val[a] / (val[a] - val[b])
            for i, x in ((int(a), t), (int(b), 1 - t)):
                if x < near and i not in lock and (i not in best or x < best[i][0]):
                    p = v[a] + (v[b] - v[a]) * t
                    if self.mid(i) and p[0] != 0:
                        continue
                    best[i] = (x, p)
        for i, (_, p) in best.items():
            self.v[i] = p
            val[i] = 0.
        on = {i for i in best}
        for a, b in sorted(map(tuple, e[cross])):
            a, b = int(a), int(b)
            if val[a] * val[b] < 0 and self.shared(a, b):
                t = val[a] / (val[a] - val[b])
                p = self.v[a] + (self.v[b] - self.v[a]) * t
                if self.mid(a) and self.mid(b):
                    p[0] = 0.
                m = self.split(a, b, p)
                val = np.append(val, 0.)
                on.add(m)
        for i in sorted(on):
            for j in self.around(i):
                if j in on and j > i:
                    thirds = [next(x for x in self.f[k] if x not in (i, j)) for k in self.shared(i, j)]
                    signs = [np.sign(val[x]) for x in thirds]
                    if len(signs) == 2 and signs[0] * signs[1] < 0 or len(signs) == 1:
                        self.line[key(i, j)] = name
        idx = np.array(sorted(on), int)
        if len(idx):
            q = np.array([self.v[i] for i in idx])
            q = project(q, q[:, 0] == 0.)
            for i, p in zip(idx, q):
                self.v[i] = p
        return on

    def remove(self, where):
        """Take out every face whose middle `where(P)` says yes to."""
        ks = list(self.f)
        f = np.array([self.f[k] for k in ks])
        v = np.array(self.v)
        gone = where(v[f].mean(1))
        for k, x in zip(ks, gone):
            if x:
                self.drop_face(k)
        self.line = {k: n for k, n in self.line.items() if self.shared(*k)}

    def loops(self, start=None):
        """The open edges as runs of points, in the order the faces beside them go round (the hole on their right)."""
        follow = {}
        for a, b, c in self.f.values():
            for i, j in ((a, b), (b, c), (c, a)):
                if self.rim(i, j):
                    follow[i] = j
        out = []
        while follow:
            heads = set(follow) - set(follow.values())
            i = min(heads) if heads else min(follow)
            run = [i]
            while i in follow:
                i = follow.pop(i)
                if i == run[0]:
                    run.append(i)
                    break
                run.append(i)
            out.append(run)
        return out

    def rim_of(self, name):
        """The loop of open edges that were kept as line `name`, once one side of it is gone."""
        mine = {i for k, m in self.line.items() if m == name for i in k}
        for run in self.loops():
            if len(set(run) & mine) >= .8 * len(set(run)):
                return run
        raise ValueError('no open loop along ' + name)

    def line_run(self, name):
        """A kept line that has two ends, as a run of points from one to the other."""
        follow = {}
        for (a, b), m in self.line.items():
            if m == name:
                follow.setdefault(a, []).append(b)
                follow.setdefault(b, []).append(a)
        ends = sorted(i for i, js in follow.items() if len(js) == 1)
        run, last = [ends[0]], None
        while True:
            on = [j for j in follow[run[-1]] if j != last]
            if not on:
                return run
            last = run[-1]
            run.append(on[0])

    def extrude(self, run, rings, cap=False):
        """Grow the open edge `run` (from `loops`: closed when its first point ends it) by rings of points, one per point of the run each.
        Returns the new points, ring by ring."""
        closed = run[0] == run[-1]
        now = list(run[:-1] if closed else run)
        out = []
        for ring in rings:
            new = [self.new(p) for p in ring]
            m = len(now)
            for i in range(m if closed else m - 1):
                j = (i + 1) % m
                self.add((now[j], now[i], new[i]))
                self.add((now[j], new[i], new[j]))
            now = new
            out.append(new)
        if cap:
            mid = self.new(np.mean([self.v[i] for i in now], 0))
            m = len(now)
            for i in range(m):
                self.add((now[(i + 1) % m], now[i], mid))
            out.append([mid])
        return out

    def done(self):
        """Points and faces, renumbered; also the old number of each point."""
        old = self.live()
        to = {i: k for k, i in enumerate(old)}
        return np.array([self.v[i] for i in old]), np.array([[to[i] for i in t] for t in self.f.values()], int), old
