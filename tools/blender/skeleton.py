"""Bones and how points follow them, shared by horse, jockey and tack. Numpy only.

A pose is told as turns: every bone's turn against its parent, written in the model's own axes, and a shift for the few that slide.
`Skeleton.stand(turns, shifts)` works out where all bones end up, `bend(v, w, pose)` carries points along.
"""
import numpy as np


def rx(a):
    """A turn in the side view, in degrees: above 0 lifts the nose and brings a hanging leg forward."""
    a = np.radians(-a)
    c, s = np.cos(a), np.sin(a)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(a):
    """A lean about the line of travel, in degrees: above 0 takes a hanging leg out to the left."""
    a = np.radians(-a)
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def rz(a):
    """A turn on the spot, in degrees: above 0 takes the nose to the left."""
    a = np.radians(a)
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


class Skeleton:
    def __init__(self, bones):
        """`bones`: (name, parent, head, tail), parents first."""
        self.bones = bones
        self.names = [b[0] for b in bones]
        self.index = {n: i for i, n in enumerate(self.names)}
        self.parent = {b[0]: b[1] for b in bones}
        self.head = {b[0]: np.array(b[2], float) for b in bones}

    def stand(self, turns, shifts=None):
        """Where the bones are: {name: (turn against the rest pose, place of its head)}."""
        shifts = shifts or {}
        out = {}
        for n, p, h, _ in self.bones:
            r, s = turns.get(n), shifts.get(n)
            if p is None:
                out[n] = (np.eye(3) if r is None else r, h if s is None else h + s)
                continue
            pr, ph = out[p]
            d = h - self.head[p]
            out[n] = (pr if r is None else pr @ r, ph + pr @ (d if s is None else d + s))
        return out

    def bend(self, v, w, pose):
        """Points `v` carried by weights `w` (points, bones)."""
        out = np.zeros_like(v)
        for i, n in enumerate(self.names):
            on = np.nonzero(w[:, i])[0]
            if len(on):
                r, h = pose[n]
                out[on] += w[on, i:i + 1] * ((v[on] - self.head[n]) @ r.T + h)
        return out

    def bend_normals(self, n, w, pose):
        out = np.zeros_like(n)
        for i, name in enumerate(self.names):
            on = np.nonzero(w[:, i])[0]
            if len(on):
                out[on] += w[on, i:i + 1] * (n[on] @ pose[name][0].T)
        return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)
