"""Builds the sounds of the game into assets/audio.

    python tools/audio/build.py               everything, a few at a time
    python tools/audio/build.py click page    only these (a name covers all its variants)
    python tools/audio/build.py --list        every name, its group and its files
    python tools/audio/build.py --jobs 2      how many to work on at once (default 4)

Needs numpy, scipy and ffmpeg. The same scripts always give the same files. Judge the result with check.py; look.py
draws spectrograms.
"""
import argparse
import os
import sys
import time
from concurrent.futures import ProcessPoolExecutor, as_completed

import kit

# Each module registers its sounds when it is imported.
import barn  # noqa: F401
import interface  # noqa: F401
import pieces  # noqa: F401
import race  # noqa: F401
import track  # noqa: F401


def step_aside():
    """This machine has other work: run below normal priority."""
    if os.name == "nt":
        import ctypes
        kernel = ctypes.windll.kernel32
        kernel.GetCurrentProcess.restype = ctypes.c_void_p
        kernel.SetPriorityClass.argtypes = [ctypes.c_void_p, ctypes.c_ulong]
        kernel.SetPriorityClass(kernel.GetCurrentProcess(), 0x4000)
    else:
        os.nice(10)


def build(name):
    entry, start, lines = kit.SOUNDS[name], time.time(), []
    for i, file in enumerate(entry.files()):
        r = kit.rng(file)
        x = entry.make(r) if entry.variants == 1 else entry.make(r, i)
        x = kit.finish(x, entry)
        path = kit.save(file, x, entry.quality)
        lines.append(f"{os.path.basename(path):24} {len(x) / kit.SR:6.2f} s  {os.path.getsize(path) / 1024:7.0f} kB")
    return lines, time.time() - start


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("names", nargs="*")
    parser.add_argument("--list", action="store_true")
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    if args.list:
        for name, entry in kit.SOUNDS.items():
            print(f"{name:14} {entry.group:9} {'loop' if entry.loop else 'once':5} {', '.join(entry.files())}")
        return 0
    unknown = [n for n in args.names if n not in kit.SOUNDS]
    if unknown:
        print("No such sound:", ", ".join(unknown), "\nThere are:", ", ".join(kit.SOUNDS))
        return 2
    names = args.names or list(kit.SOUNDS)
    failed = 0
    with ProcessPoolExecutor(min(args.jobs, len(names)), initializer=step_aside) as pool:
        work = {pool.submit(build, name): name for name in names}
        for done in as_completed(work):
            try:
                lines, took = done.result()
                print("\n".join(lines) + f"   ({took:.1f} s)", flush=True)
            except Exception as error:   # one broken sound should not hide the others
                failed += 1
                print(f"FAILED {work[done]}: {type(error).__name__}: {error}", flush=True)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
