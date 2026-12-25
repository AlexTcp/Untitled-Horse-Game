"""Keeps slow results in .tmp/, named after the scripts that made them, so that a build redoes only what has changed."""
import hashlib
import os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
STORE = os.path.join(HERE, '..', '..', '.tmp', 'cache')


def cached(name, sources, make, say=print):
    """The arrays `make()` returns (a dict), from the store if nothing in `sources` has changed since."""
    h = hashlib.sha1()
    for s in sources:
        with open(os.path.join(HERE, s), 'rb') as f:
            h.update(f.read())
    path = os.path.join(STORE, '%s-%s.npz' % (name, h.hexdigest()[:12]))
    if os.path.exists(path):
        with np.load(path) as z:
            return {k: z[k] for k in z.files}
    out = make()
    os.makedirs(STORE, exist_ok=True)
    np.savez(path + '.part.npz', **out)
    os.replace(path + '.part.npz', path)
    say('  kept', os.path.basename(path))
    return out
