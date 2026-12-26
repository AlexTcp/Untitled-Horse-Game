"""Track furniture: starting gate, safety rail, poles, finish post, results board and winner's circle (Blender 4.0).

blender --background --factory-startup --python tools/blender/env/build_track.py [-- gate_stall rail_post ...]
Axes and shapes: see envkit.py. +z is the way the horses break, or the side the public stands on.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import envkit as k
import foliage
from envkit import Part, Vector

# ------------------------------------------------------------------------------------------------------ starting gate
#
# Built like the real thing: every pair of stalls is parted by a steel pontoon with bevelled noses, hung from two
# trusses by a front and a rear column. The padded partition stands on the pontoon and carries the ledge the assistant
# starters stand on. The front doors hang on sprung pipes at the front columns and close to a V that points down the
# track; the tail gates close behind the horse in the same way. A plank catwalk runs between the trusses.
#
# z = 0 is the hinge line of the front doors, x = 0 the middle of the stall. The stall holds the near half of the
# partition on both sides, so any number stand side by side and `gate_end` finishes the outer face.

STALL = 1.05
HALF = STALL / 2
HINGE = HALF - 0.088          # x of the door hinges
POINT = 0.32                  # how far the closed doors reach forward of their hinges
LEAF = math.hypot(HINGE, POINT)
SWING = math.degrees(math.atan2(POINT, HINGE))
FRONT, REAR = (-0.17, -0.05), (-1.71, -1.59)      # the two columns, in z
TAIL = -2.30                  # hinge line of the tail gates
FLOOR, LEDGE, BEAM = 0.54, 1.24, 2.60             # top of the pontoon, top of the pads, underside of the trusses
RAIL_TOP = 3.46


def partition(part, rng):
    """Half a partition. Local x runs from the middle of the partition out into the stall."""
    # Pontoon: flat top to stand on, sides folded in underneath, a nose at both ends.
    stations = [(0.38, 0.030, 0.40), (0.22, 0.120, 0.34), (0.02, 0.165, 0.30), (-1.1, 0.165, 0.30),
                (-2.18, 0.165, 0.30), (-2.36, 0.120, 0.34), (-2.46, 0.035, 0.40)]
    rows = [[(0, b, z) for z, d, b in stations], [(d * 0.5, b, z) for z, d, b in stations],
            [(d, b + 0.13, z) for z, d, b in stations], [(d, FLOOR, z) for z, d, b in stations],
            [(0, FLOOR, z) for z, d, b in stations]]
    part.skin(rows, "Frame")
    for at, towards in ((0, 1), (-1, -1)):  # close the two noses
        tip = [rows[r][at] for r in range(5)]
        part.face(tip if towards > 0 else tip[::-1], "Frame")
    part.skin([[(0.135, FLOOR + 0.004, z) for z in (-0.02, -2.1)], [(0.02, FLOOR + 0.004, z) for z in (-0.02, -2.1)]],
              "Rubber")
    # Columns, and the padding round them at the height of a rider's knee and a horse's head
    for z0, z1 in (FRONT, REAR):
        part.box((0, 0.058), (FLOOR, BEAM + 0.05), (z0, z1), "Frame", 0.012, "xyY", along="y")
        ring = [(0.0, z1 + 0.030), (0.055, z1 + 0.030), (0.094, z1 - 0.010), (0.094, z0 + 0.010), (0.055, z0 - 0.030),
                (0.0, z0 - 0.030)]
        levels = [(LEDGE + 0.05, 0.60), (LEDGE + 0.085, 1.0), (1.72, 1.04), (2.07, 1.0), (2.10, 0.60)]

        def sleeve(u, v, ring=ring, levels=levels, middle=(z0 + z1) / 2):
            d, z = ring[round(u * 5)]
            y, grow = levels[round(v * 4)]
            return d * grow, y, middle + (z - middle) * (grow if grow > 0.7 else 0.72)

        part.grid(sleeve, 5, 4, "Pad", tone=lambda u, v: 0.84 if v in (0, 1) else 1.0)
    # The padded partition: two long cushions between the columns, one behind the rear column
    with part.at(turn=(0, 90, 0)):
        for a, b in ((0.185, 0.875), (0.885, 1.575), (1.735, 2.225)):
            part.cushion((a, b), (FLOOR + 0.03, LEDGE - 0.03), (0.02, 0.088), "Pad", (4, 4), 0.022, 0.07,
                         k.vary(rng, 0.06, 0.01))
    # The ledge along the top, with a strip of grip
    part.box((0, 0.108), (LEDGE - 0.035, LEDGE), (-2.35, -0.04), "Frame", 0.012, "x", along="z")
    part.skin([[(0.085, LEDGE + 0.004, z) for z in (-0.18, -2.2)], [(0.0, LEDGE + 0.004, z) for z in (-0.18, -2.2)]],
              "Rubber")
    # The frame the assistants hold on to
    for z0, z1, y0, y1 in ((-0.335, -0.30, LEDGE, 1.90), (-0.90, -0.865, LEDGE, 1.90)):
        part.box((0, 0.016), (y0, y1), (z0, z1), "Frame", 0, "xy")
    part.box((0, 0.016), (1.90, 1.935), (-0.90, -0.30), "Frame", 0, "x")
    for i in range(1, 4):
        z = -0.335 - 0.53 * i / 4
        part.box((0, 0.009), (LEDGE, 1.90), (z - 0.009, z + 0.009), "Trim", 0, "xyY")
    # Hinge pipes: the front one carries the coil spring that throws the door open
    d = HALF - HINGE
    part.tube([(d, FLOOR, 0), (d, 2.34, 0)], 0.017, "Steel", 6)
    coils = 4
    spring = []
    for i in range(coils):
        spring += [(0.024, 2.085 + i * 0.05), (0.034, 2.085 + i * 0.05 + 0.025)]
    with part.at((d, 0, 0)):
        part.lathe(spring + [(0.024, 2.085 + coils * 0.05)], "Steel", 6, 100)
    for y in (0.60, 1.30, 2.34):
        part.box((d - 0.034, d + 0.026), (y - 0.022, y + 0.022), (-0.060, 0.022), "Frame")
    # Stern: the post of the tail gate
    part.box((0, 0.108), (FLOOR, LEDGE - 0.035), (-2.345, -2.235), "Frame", 0.02, "xyY", along="y")
    part.tube([(d, FLOOR, TAIL - 0.01), (d, 1.56, TAIL - 0.01)], 0.017, "Steel", 6, "b")
    part.box((0, d + 0.02), (1.44, 1.48), (TAIL - 0.03, TAIL + 0.03), "Frame", 0.0, "x")
    part.box((0, 0.045), (LEDGE, 1.46), (TAIL - 0.03, TAIL + 0.03), "Frame", 0.0, "xyY")
    # Half of the beam that ties the trusses together and carries the catwalk
    part.box((0, 0.035), (BEAM + 0.05, 2.755), (REAR[0], FRONT[1]), "Frame", 0.0, "xzZ")


def portal(part, z0, z1):
    """The arch between the columns, with a padded lip."""
    inner = k.arc(0, 2.10, HALF - 0.058, 0.40, 0, 90, 6)
    top = BEAM + 0.05
    outer = [(HALF, 2.10), (HALF, 2.24), (HALF, 2.42), (HALF, top), (0.30, top), (0.15, top), (0, top)]
    for _ in part.both_sides():
        part.ribbon(inner, outer, (z0 + 0.02, z1 - 0.02), "Frame", outside=False, inside_mat="Pad")


def truss(part, z, a=-HALF, b=HALF):
    """One bay of a truss, whose top chord is also the catwalk's guard rail."""
    part.box((a, b), (RAIL_TOP - 0.07, RAIL_TOP), (z - 0.035, z + 0.035), "Trim", 0.012, "xX", along="x")
    part.box((a, b), (BEAM + 0.05, BEAM + 0.16), (z - 0.05, z + 0.05), "Trim", 0.0, "xX")


def front_door(part):
    """A front door from its hinge (x = 0) to the edge where it meets the other one; +z faces down the track."""
    edge = LEAF - 0.012
    t = 0.017

    def top(u):
        return 1.95 + 0.10 * u / edge

    part.box((-0.012, 0.024), (0.62, 1.96), (-t, t), "Frame", 0.0)
    part.box((edge - 0.036, edge), (0.34, 2.07), (-t, t), "Frame", 0.008)
    part.beam((0.02, top(0.02) - 0.016, 0), (edge - 0.03, top(edge - 0.03) - 0.016, 0), 2 * t, 0.036, "Frame")
    for y in (1.285, 0.635):
        part.box((0.024, edge - 0.036), (y - 0.018, y + 0.018), (-t, t), "Frame", 0.0, "xX")
    # Below the padding the door is cut away at the hinge side, so that it clears the nose of the pontoon.
    part.box((0.235, 0.268), (0.34, 0.617), (-t, t), "Frame", 0.0, "Y")
    for y in (0.357, 0.49):
        part.box((0.268, edge - 0.036), (y - 0.017, y + 0.017), (-t, t), "Frame", 0.0, "xX")
    for i in range(1, 6):
        u = 0.024 + (edge - 0.060) * i / 6
        part.tube([(u, 1.30, 0), (u, top(u) - 0.03, 0)], 0.0105, "Trim", 4, spin=45, up=(0, 0, 1))
    part.box((0.024, edge - 0.036), (1.63, 1.652), (-0.007, 0.007), "Trim", 0.0, "xX")
    for turn in (0, 180):
        with part.at(((0.024 + edge - 0.036) / 2, 0, 0), (0, turn, 0)):
            half = (edge - 0.060) / 2
            part.cushion((-half - 0.002, half + 0.002), (0.65, 1.27), (0.0, 0.042), "Pad", (4, 4), 0.016, 0.06)
    part.box((edge - 0.10, edge + 0.004), (1.33, 1.40), (t, t + 0.022), "Steel", 0.006, "")


def tail_gate(part, rng):
    """A tail gate from its hinge (x = 0) to the edge where the two latch; +z faces into the stall."""
    edge = LEAF - 0.012
    y0, y1 = 0.50, 1.47
    tone = k.vary(rng, 0.03, 0.01)
    part.box((0.03, edge - 0.01), (y0 + 0.02, y1 - 0.02), (-0.012, 0.004), "Trim", 0.0, "xX", tone)
    for y in (y0, y1 - 0.045):
        part.box((0.0, edge), (y, y + 0.045), (-0.030, 0.012), "Frame", 0.006, along="x")
    for u in (0.02, edge - 0.042):
        part.box((u, u + 0.042), (y0 + 0.045, y1 - 0.045), (-0.030, 0.012), "Frame", 0.0, "yY")
    for a, b in (((0.062, y0 + 0.05), (edge - 0.045, y1 - 0.05)), ((0.062, y1 - 0.05), (edge - 0.045, y0 + 0.05))):
        part.beam((*a, -0.018), (*b, -0.018), 0.018, 0.045, "Trim", 0.0, tone=k.times(tone, 0.95), skip="x")
    part.cushion((0.055, edge - 0.04), (y0 + 0.05, y1 - 0.05), (0.004, 0.045), "Pad", (4, 4), 0.016, 0.06)
    part.box((edge - 0.14, edge + 0.02), (1.30, 1.345), (-0.052, -0.030), "Steel", 0.006, "")


def gate_stall():
    rng = k.seeded("gate_stall")
    gate = Part("GateStall")
    for sign in (1, -1):
        with gate.at((sign * HALF, 0, 0), scale=(-sign, 1, 1)):
            partition(gate, rng)
    portal(gate, *FRONT)
    portal(gate, *REAR)
    for z in ((FRONT[0] + FRONT[1]) / 2, (REAR[0] + REAR[1]) / 2):
        truss(gate, z)
        for _ in gate.both_sides():
            gate.beam((HALF, BEAM + 0.14, z), (0.0, RAIL_TOP - 0.05, z), 0.042, 0.042, "Trim")
            gate.box((HALF - 0.022, HALF), (BEAM + 0.15, RAIL_TOP - 0.06), (z - 0.022, z + 0.022), "Trim", 0, "XyY")
    # Catwalk
    for i in range(5):
        z = -0.26 - i * 0.248
        gate.box((-HALF, HALF), (2.755, 2.79), (z - 0.232, z), "Wood", 0.008, "xX", k.vary(rng, 0.10, 0.02), along="x")
    # Fascia with the number board in front, plain behind
    gate.box((-HALF, HALF), (BEAM + 0.01, BEAM + 0.33), (-0.05, 0.005), "Trim", 0.012, "xX", along="x")
    gate.box((-HALF, HALF), (BEAM + 0.33, BEAM + 0.37), (-0.06, 0.025), "Frame", 0.0, "xX")
    gate.box((-HALF, HALF), (BEAM - 0.025, BEAM + 0.01), (-0.06, 0.018), "Frame", 0.0, "xX")
    back = REAR[0]
    gate.box((-HALF, HALF), (BEAM + 0.01, BEAM + 0.27), (back - 0.05, back + 0.005), "Trim", 0.012, "xX", along="x")
    gate.box((-HALF, HALF), (BEAM + 0.27, BEAM + 0.30), (back - 0.065, back + 0.005), "Frame", 0.0, "xX")
    px, py = 0.235, (BEAM - 0.015, BEAM + 0.405)
    gate.box((-px - 0.022, px + 0.022), (py[0] - 0.022, py[1] + 0.022), (0.005, 0.036), "Frame", 0.010, "z")
    gate.face([(x, y, 0.0055) for x, y in ((px + 0.02, BEAM + 0.3), (-px - 0.02, BEAM + 0.3), (-px - 0.02, py[1] + 0.02), (px + 0.02, py[1] + 0.02))], "Frame", tone=0.9)  # its back, over the fascia
    plate = Part("Plate", (0, (py[0] + py[1]) / 2, 0.0385))
    plate.quad([(-px, py[0], 0.0385), (px, py[0], 0.0385), (px, py[1], 0.0385), (-px, py[1], 0.0385)], "Plate", uv=True)

    parts = [gate, plate]
    for name, side in (("DoorL", 1), ("DoorR", -1)):
        door = Part(name, (side * HINGE, 0, 0))
        with door.at((side * HINGE, 0, 0), scale=(-side, 1, 1)), door.at(turn=(0, -SWING, 0)):
            front_door(door)
        parts.append(door)
    for name, side in (("TailL", 1), ("TailR", -1)):
        tail = Part(name, (side * HINGE, 0, TAIL - 0.01))
        with tail.at((side * HINGE, 0, TAIL - 0.01), scale=(-side, 1, 1)), tail.at(turn=(0, SWING, 0)):
            tail_gate(tail, rng)
        parts.append(tail)
    k.shade_by_occlusion(parts, 0.85, tile=STALL, reach=1.1)
    k.write("gate_stall", parts, 2500)


def wheel(part, x, z, radius):
    """A pneumatic tyre on a painted rim, standing on the ground; its face looks to the front."""
    r = radius
    with part.at((x, r, z), (90, 0, 0)):
        part.lathe([(r * 0.58, -0.105), (r * 0.86, -0.125), (r, -0.075), (r, 0.075), (r * 0.86, 0.125), (r * 0.58, 0.105)],
                   "Rubber", 16, 50)
        part.lathe([(r * 0.58, 0.105), (r * 0.54, 0.055), (r * 0.26, 0.040), (r * 0.22, 0.110), (0, 0.118)], "Trim", 16, 30)
        part.lathe([(0, -0.09), (r * 0.58, -0.105)], "Trim", 8, 30, tone=0.7)


def gate_end():
    rng = k.seeded("gate_end")
    end = Part("GateEnd")
    partition(end, rng)  # the outer half of the last partition
    front, rear = (FRONT[0] + FRONT[1]) / 2, (REAR[0] + REAR[1]) / 2
    # Close the fascia, the chords and the arches of the last stall
    end.box((0, 0.10), (BEAM + 0.01, BEAM + 0.33), (-0.05, 0.005), "Trim", 0.012, "x")
    end.box((0, 0.115), (BEAM + 0.33, BEAM + 0.37), (-0.06, 0.025), "Frame", 0.0, "x")
    end.box((0, 0.115), (BEAM - 0.025, BEAM + 0.01), (-0.06, 0.018), "Frame", 0.0, "x")
    end.box((0, 0.10), (BEAM + 0.01, BEAM + 0.27), (REAR[0] - 0.05, REAR[0] + 0.005), "Trim", 0.012, "x")
    end.box((0, 0.115), (BEAM + 0.27, BEAM + 0.30), (REAR[0] - 0.065, REAR[0] + 0.005), "Frame", 0.0, "x")
    for z in (front, rear):
        end.box((0, 0.08), (RAIL_TOP - 0.07, RAIL_TOP), (z - 0.035, z + 0.035), "Trim", 0.012, "x")
        end.box((0, 0.045), (BEAM + 0.10, RAIL_TOP - 0.06), (z - 0.035, z + 0.035), "Trim", 0.0, "yY")
        end.box((0, 0.10), (BEAM + 0.02, BEAM + 0.16), (z - 0.06, z + 0.06), "Trim", 0.0, "x")
    # Raking legs, their uprights and ties, down to the carriage
    for z, foot, inward in ((front, -0.30, -1), (rear, -1.46, 1)):
        top, low = (0.05, RAIL_TOP - 0.10, z), (2.08, 0.79, foot)
        end.beam(top, low, 0.10, 0.12, "Trim", 0.014, "a", along="z")

        def on(t, top=top, low=low):
            return [k.lerp(a, b, t) for a, b in zip(top, low)]

        x, y, zz = on(0.47)
        end.box((x - 0.045, x + 0.045), (0.79, y), (zz - 0.045, zz + 0.045), "Trim", 0.012, "yY", along="y")
        end.beam((0.05, 1.62, z), on(0.70), 0.07, 0.07, "Trim", 0.0)
        end.beam((0.05, 1.62, z), on(0.47), 0.05, 0.05, "Trim", 0.0)
        # Carriage beams and the guard rail of the landing
        end.box((0.05, 2.36), (0.59, 0.78), (foot - 0.06, foot + 0.06), "Frame", 0.014, "x")
        end.box((0.05, 0.66), (RAIL_TOP - 0.06, RAIL_TOP - 0.01), (z - 0.022, z + 0.022), "Frame", 0.0, "xX")
        end.box((0.05, 0.66), (3.12, 3.155), (z - 0.015, z + 0.015), "Frame", 0.0, "xX")
        end.box((0.62, 0.67), (2.70, RAIL_TOP), (z - 0.025, z + 0.025), "Frame", 0.006, "y")
    end.box((0.34, 0.46), (0.61, 0.785), (-1.40, -0.36), "Frame", 0.0, "zZY")
    end.box((2.24, 2.36), (0.61, 0.785), (-1.52, -0.24), "Frame", 0.0, "")
    # Landing at the end of the catwalk, and the ladder up to it
    for i in range(5):
        z = -0.26 - i * 0.248
        end.box((0, 0.64), (2.755, 2.79), (z - 0.232, z), "Wood", 0.008, "xX", k.vary(rng, 0.10, 0.02), along="x")
        end.box((0.12, 2.24), (0.78, 0.815), (z - 0.232, z), "Wood", 0.008, "y", k.vary(rng, 0.12, 0.02))
    end.box((0.62, 0.68), (2.68, 2.80), (REAR[0] + 0.02, FRONT[1] - 0.02), "Frame", 0.012, along="z")
    for z in (-0.68, -1.10):
        end.beam((0.98, 0.81, z), (0.70, 2.74, z), 0.03, 0.06, "Frame", 0.0)
        end.beam((0.70, 2.74, z), (0.70, RAIL_TOP, z), 0.03, 0.05, "Frame", 0.0, "b")
    for i in range(7):
        t = (i + 0.7) / 7
        x, y = k.lerp(0.98, 0.70, t), k.lerp(0.81, 2.74, t)
        end.box((x - 0.018, x + 0.018), (y - 0.012, y + 0.012), (-1.09, -0.69), "Steel", 0.0, "zZ")
    # Axle, wheels and fenders: the gate is towed along its own length
    hub = 1.42
    end.tube([(hub, 0.47, -1.68), (hub, 0.47, -0.08)], 0.05, "Steel", 6)
    for z in (-0.30, -1.46):
        end.box((hub - 0.09, hub + 0.09), (0.42, 0.60), (z - 0.045, z + 0.045), "Frame", 0.0, "Y")
    for z, face in ((0.03, 0), (-1.79, 180)):
        with end.at((hub, 0, z), (0, face, 0)):
            wheel(end, 0, 0, 0.47)
        inner, outer = k.arc(hub, 0.47, 0.545, 0.545, 12, 168, 8), k.arc(hub, 0.47, 0.565, 0.565, 12, 168, 8)
        end.ribbon(inner, outer, (z - 0.17, z + 0.17), "Frame", ends="ab")
    # Drawbar with its eye, and the jack it rests on when parked
    for z in (-0.38, -1.38):
        end.beam((2.32, 0.68, z), (3.36, 0.62, -0.88 + (0.03 if z > -0.88 else -0.03)), 0.07, 0.10, "Frame", 0.010)
    end.beam((3.28, 0.622, -0.88), (3.52, 0.61, -0.88), 0.09, 0.08, "Frame", 0.010, "b")
    end.tube([(3.59 + 0.065 * math.cos(a), 0.61, -0.88 + 0.065 * math.sin(a)) for a in
              (2 * math.pi * i / 10 for i in range(10))], 0.017, "Steel", 5, closed=True)
    end.box((2.78, 2.84), (0.60, 0.70), (-1.16, -0.60), "Frame", 0.0, "zZ")
    end.tube([(2.81, 0.03, -0.88), (2.81, 0.98, -0.88)], 0.034, "Steel", 6, "b")
    end.box((2.70, 2.92), (0, 0.03), (-0.99, -0.77), "Steel", 0.0, "y")
    end.tube([(2.81, 0.92, -0.88), (2.81, 0.92, -0.70), (2.81, 1.02, -0.70)], 0.012, "Steel", 4)
    # Battery box, and the bell that rings as the doors fly open
    end.box((1.62, 2.12), (0.815, 1.42), (-1.16, -0.60), "Frame", 0.02, "y")
    end.box((1.60, 2.14), (1.42, 1.455), (-1.18, -0.58), "Trim", 0.01, "y")
    end.beam((0.04, 2.40, front), (0.26, 2.40, front), 0.03, 0.03, "Frame", 0.0, "b")
    with end.at((0.24, 2.17, front)):
        end.lathe([(0.0, 0.02), (0.070, 0.010), (0.088, 0.0), (0.076, 0.026), (0.058, 0.074), (0.048, 0.118),
                   (0.026, 0.150), (0.012, 0.215)], "Brass", 10, 50)
    k.shade_by_occlusion([end], 0.85, reach=1.1)
    k.write("gate_end", [end], 2500)


# -------------------------------------------------------------------------------------------------------- safety rail
#
# The goose-neck kind: posts stand well back from the running line and curve forward to carry the rail, and a sloping
# cover leads a fallen rider over them. x runs along the rail, the horses are on the +z side, and z = 0 is the face
# line of the rail itself, so the pieces go straight on to the rail line of the track.

def rail_bar():
    bar = Part("RailBar")
    # (away from the track, up), anticlockwise: the round nose, the cover above, the fold at its foot
    section = [(-0.030, 0.910), (0.032, 0.910), (0.050, 0.945), (0.325, 0.735), (0.340, 0.752), (0.050, 1.014),
               (0.016, 1.042), (-0.024, 1.038), (-0.052, 1.004), (-0.054, 0.948)]
    bar.sweep([(-0.5, 0, 0), (0.5, 0, 0)], section, "Rail", tone=lambda i, e: [0.80, 0.78, 0.74, 0.86, 1.0, 1.0, 1.0, 1.0, 0.98, 0.90][e])
    k.write("rail_bar", [bar], 40)


def rail_post():
    post = Part("RailPost")
    path = [(0, 0.0, -0.66), (0, 0.34, -0.66), (0, 0.50, -0.60), (0, 0.80, -0.27), (0, 0.875, -0.14), (0, 0.930, -0.040)]
    post.tube(path, 0.036, "Rail", 6, up=(1, 0, 0), spin=30)
    with post.at((0, 0, -0.66)):
        post.lathe([(0.075, 0.0), (0.075, 0.035), (0.040, 0.060)], "Rail", 8, 30)
    post.box((-0.05, 0.05), (0.880, 0.925), (-0.10, 0.02), "Rail", 0.0, "Y", 0.9)

    def lower_is_darker(p, n, tone, mat):
        reach = k.smooth(p.y / 0.35)
        under = 0.80 if p.y > 0.86 else 1.0
        return k.times(tone, (0.74 + 0.26 * reach) * under)

    post.paint(lower_is_darker)
    k.write("rail_post", [post], 150)


def rail_pipe():
    """The outer rail, where people lean and watch: two plain pipes. It runs along x like the other one."""
    bar = Part("RailPipe")
    for y, r in ((1.0, 0.043), (0.55, 0.030)):
        bar.tube([(-0.5, y, 0), (0.5, y, 0)], r, "Rail", 8, up=(0, 1, 0), spin=22.5)
    k.write("rail_pipe", [bar], 60)


def rail_stake():
    post = Part("RailStake")
    post.tube([(0, 0.0, 0), (0, 0.55, 0), (0, 0.985, 0)], 0.034, "Rail", 6, up=(1, 0, 0), spin=30)
    post.lathe([(0.075, 0.0), (0.075, 0.035), (0.040, 0.060)], "Rail", 8, 30)
    post.paint(lambda p, n, tone, mat: k.times(tone, 0.74 + 0.26 * k.smooth(p.y / 0.35)))
    k.write("rail_stake", [post], 90)


# ------------------------------------------------------------------------------------------------- poles and the wire

def pole():
    """Distance pole: painted bands, a white cap and a ball. The game gives StripeA its colour by distance."""
    post = Part("Pole")
    bands, foot, head = 9, 0.05, 2.93
    for i in range(bands):
        y0, y1 = k.lerp(foot, head, i / bands), k.lerp(foot, head, (i + 1) / bands)
        r0, r1 = k.lerp(0.092, 0.074, i / bands), k.lerp(0.092, 0.074, (i + 1) / bands)
        shade = 0.78 if i == 0 else 1.0
        post.lathe([(r0, y0), (r1, y1)], "StripeB" if i % 2 else "StripeA", 8, span=(22.5, 382.5),
                   tone=lambda y, a, low=y0, s=shade: s if y == low else 1.0)
    post.lathe([(0.125, 0.0), (0.118, 0.045), (0.080, 0.075)], "StripeB", 8, 30, (22.5, 382.5), tone=0.88)
    post.lathe([(0.074, head), (0.108, head + 0.018), (0.108, head + 0.045), (0.030, head + 0.075)], "StripeB", 8, 30, (22.5, 382.5))
    post.ball((0, 3.10, 0), 0.10, "Brass", 8, 5)
    k.write("pole", [post], 300)


def finish_post():
    """The winning post: stands on the infield side of the line, with its round sign and the photo-finish mirror
    turned to the stand (+z). The line itself is x = 0."""
    post = Part("FinishPost")
    post.lathe([(0.30, 0.0), (0.30, 0.26), (0.27, 0.30), (0.20, 0.34), (0.115, 0.372)], "Stone", 8, 25, (22.5, 382.5))
    bands = 6
    for i in range(bands):
        y0, y1 = 0.36 + 1.92 * i / bands, 0.36 + 1.92 * (i + 1) / bands
        post.lathe([(k.lerp(0.128, 0.116, i / bands), y0), (k.lerp(0.128, 0.116, (i + 1) / bands), y1)],
                   "StripeB" if i % 2 else "StripeA", 12)
    post.lathe([(0.116, 2.28), (0.140, 2.30), (0.140, 2.34), (0.112, 2.37), (0.098, 5.38), (0.135, 5.40), (0.135, 5.45),
                (0.060, 5.50), (0.042, 5.56)], "StripeB", 12, 30)
    post.lathe([(0.042, 5.56), (0.070, 5.60), (0.042, 5.64), (0.095, 5.73), (0.110, 5.80), (0.095, 5.87), (0.040, 5.94),
                (0.022, 6.02), (0.0, 6.24)], "Brass", 10, 40)
    # Round sign: a banded ring round a blank disc, seen from both sides
    centre, radius = 4.42, 0.74
    with post.at((0, centre, 0.0), (90, 0, 0)):
        for r0, r1, mat in ((radius - 0.13, radius, "StripeA"),):
            post.lathe([(r0, -0.085), (r1 - 0.02, -0.085), (r1, -0.065), (r1, 0.165), (r1 - 0.02, 0.185), (r0, 0.185),
                        (r0 - 0.012, 0.165)], mat, 28, 30)
        post.lathe([(0.0, -0.066), (r0, -0.066)], "Trim", 28, 30)
    plate = Part("Plate", (0, centre, 0.166))
    ring = k.arc(0, 0, r0, r0, 0, 360, 28)[:-1]
    plate.face([(x, centre + y, 0.166) for x, y in ring], "Plate",
               uvs=[(0.5 + x / r0 / 2, 0.5 + y / r0 / 2) for x, y in ring])
    # Mirror, in a frame hung from the post
    lo, hi, half, z = 0.98, 3.42, 0.20, 0.20
    mirror = Part("Mirror", (0, (lo + hi) / 2, z))
    mirror.quad([(-half, lo, z), (half, lo, z), (half, hi, z), (-half, hi, z)], "Mirror", uv=True)
    f = 0.055
    post.box((-half - f, half + f), (lo - f, hi + f), (z - 0.05, z - 0.012), "Frame", 0.0, "")
    for x0, x1, y0, y1, a in ((-half - f, -half, lo - f, hi + f, "y"), (half, half + f, lo - f, hi + f, "y"),
                              (-half, half, lo - f, lo, "x"), (-half, half, hi, hi + f, "x")):
        post.box((x0, x1), (y0, y1), (z - 0.03, z + 0.022), "Frame", 0.010, "z" if a == "y" else "zxX", along=a)
    for y in (1.45, 2.95):
        post.box((-0.16, 0.16), (y - 0.03, y + 0.03), (0.05, z - 0.045), "Steel", 0.0, "Z")
    k.shade_by_occlusion([post], 0.8, reach=0.8)
    k.write("finish_post", [post, plate, mirror], 1200)


# ------------------------------------------------------------------------------- results board and winner's circle

BURGUNDY, CREAM, BLUSH, GOLD = "#8E2A3A", "#F6EBD0", "#E2A9A0", "#E9C46A"


def pennant(part, foot, length, height, rng, wave=0.10):
    """A swallow-tailed flag flying towards +x from the top of a pole at `foot`."""
    x0, y0, z0 = foot

    def spot(u, v, lift=0.0):
        droop = -0.16 * length * u * u
        narrow = 1 - 0.55 * u
        return (x0 + u * length, y0 + droop + (v - 0.5) * height * narrow - height / 2,
                z0 + wave * math.sin(u * 5.2) * (0.3 + u) + lift)

    def tone(u, v):
        band = k.rgb(BURGUNDY) if not 0.3 < v < 0.7 else k.rgb(CREAM)
        return k.times(band, 0.86 + 0.14 * math.cos(u * 5.2))

    part.grid(spot, 6, 3, "Bunting", tone=tone, sheet=part.new_sheet())
    part.grid(lambda u, v: spot(u, v, -0.004), 6, 3, "Bunting", tone=tone, flip=True, sheet=part.new_sheet())


def tote():
    """Infield results board, facing the stand. `Panel` is blank and 2 : 1."""
    rng = k.seeded("tote")
    board = Part("Tote")
    half, y0, y1, w = 4.0, 1.65, 5.65, 0.17
    panel = Part("Panel", (0, (y0 + y1) / 2, 0.10))
    panel.quad([(-half, y0, 0.10), (half, y0, 0.10), (half, y1, 0.10), (-half, y1, 0.10)], "Panel", uv=True)
    board.box((-half - w, half + w), (y0 - w, y1 + w), (-0.34, 0.06), "Frame", 0.0, "Z")
    for x, y, along in (((-half - w, -half), (y0 - w, y1 + w), "y"), ((half, half + w), (y0 - w, y1 + w), "y"),
                        ((-half, half), (y0 - w, y0), "x"), ((-half, half), (y1, y1 + w), "x")):
        board.box(x, y, (0.0, 0.21), "Trim", 0.030, "z" if along == "y" else "zxX", along=along)
    # Skirt of upright boards
    for i in range(16):
        x = -half - 0.10 + i * (2 * half + 0.20) / 16
        board.box((x + 0.008, x + (2 * half + 0.20) / 16 - 0.008), (0.16, y0 - w), (-0.10, 0.03), "Frame", 0.012, "yYz",
                  k.vary(rng, 0.10, 0.01), along="y")
    board.box((-half - 0.15, half + 0.15), (0, 0.17), (-0.12, 0.10), "Trim", 0.02, "xXy", 0.95, along="x")
    # Pylons with little hipped caps
    for _ in board.both_sides():
        a, b, za, zb = 4.20, 4.76, -0.36, 0.26
        board.box((a - 0.06, b + 0.06), (0, 0.34), (za - 0.06, zb + 0.06), "Stone", 0.03, "y")
        board.box((a, b), (0.34, 6.05), (za, zb), "Frame", 0.03, "yY", along="y")
        for x0, x1, ya, yb in ((a + 0.12, a + 0.15, 0.75, 5.75), (b - 0.15, b - 0.12, 0.75, 5.75),
                               (a + 0.15, b - 0.15, 0.75, 0.78), (a + 0.15, b - 0.15, 5.72, 5.75)):
            board.box((x0, x1), (ya, yb), (zb, zb + 0.015), "Trim", 0.0, "z")
        board.box((a - 0.08, b + 0.08), (6.05, 6.22), (za - 0.08, zb + 0.08), "Trim", 0.035)
        x, z, r, d = (a + b) / 2, (za + zb) / 2, (b - a) / 2 + 0.05, (zb - za) / 2 + 0.05
        ring = [(x - r, 6.22, z + d), (x + r, 6.22, z + d), (x + r, 6.22, z - d), (x - r, 6.22, z - d)]
        for i in range(4):
            board.face([ring[i], ring[(i + 1) % 4], (x, 6.78, z)], "Roof")
        with board.at((x, 6.70, z)):
            board.lathe([(0.05, 0), (0.075, 0.05), (0.05, 0.10), (0.095, 0.19), (0.10, 0.25), (0.05, 0.34), (0.0, 0.46)],
                        "Brass", 8, 60)
    # Arched head with a blank medallion
    steps = 12
    arch = [(4.05 * math.cos(math.pi * i / steps), y1 + w - 0.02 + 1.02 * math.sin(math.pi * i / steps) ** 0.85) for i in range(steps + 1)]
    lower = [(x * 0.962, max(y1 + w - 0.02, y - 0.15)) for x, y in arch]
    board.plate(lower, (-0.20, 0.06), "Frame", edge=False)
    board.ribbon(lower, arch, (-0.24, 0.17), "Trim")
    with board.at((0, y1 + w + 0.40, 0.06), (90, 0, 0)):
        board.lathe([(0.40, 0.0), (0.40, 0.09), (0.35, 0.11), (0.31, 0.06)], "Brass", 20, 30)
        board.lathe([(0.31, 0.06), (0.0, 0.06)], "Trim", 20, 30)
    # Raking struts behind
    for _ in board.both_sides():
        for x in (1.3, 3.4):
            board.beam((x, 4.7, -0.30), (x, 0.0, -2.1), 0.14, 0.14, "Frame", 0.0)
            board.beam((x, 0.5, -0.30), (x, 0.5, -1.92), 0.10, 0.10, "Frame", 0.0)
    k.shade_by_occlusion([board, panel], 0.85, reach=1.3)
    for f in panel.faces:
        f.tones = [(1, 1, 1)] * 4
    k.write("tote", [board, panel], 1500)


def urn(part, rng, x, z, colours, count=23):
    """A stone urn on a plinth, full of flowers."""
    with part.at((x, 0, z)):
        part.box((-0.27, 0.27), (0, 0.10), (-0.27, 0.27), "Stone", 0.02, "y")
        part.box((-0.20, 0.20), (0.10, 0.52), (-0.20, 0.20), "Stone", 0.0, "yY")
        part.box((-0.25, 0.25), (0.52, 0.60), (-0.25, 0.25), "Stone", 0.0, "")
        part.lathe([(0.15, 0.60), (0.075, 0.69), (0.085, 0.76), (0.20, 0.86), (0.270, 1.02), (0.330, 1.13), (0.330, 1.17),
                    (0.27, 1.17)], "Stone", 10, 40)
        foliage.posy(part, rng, (0, 1.17, 0), 0.37, 0.40, count, colours, 0.098)


def winners_circle():
    """Where the winner is led in: a paved ring inside a low clipped hedge, open to the front."""
    rng = k.seeded("winners_circle")
    ring = Part("WinnersCircle")
    sectors, y = 28, 0.03

    def at(r, i, h=y):
        s, c = math.sin(2 * math.pi * i / sectors), math.cos(2 * math.pi * i / sectors)
        return (r * s, h, r * c)

    brick = (0.84, 0.66, 0.58)
    for i in range(sectors):
        ring.face([at(0, 0), at(1.5, i), at(1.5, i + 1)], "Stone", tone=0.96)
        for r0, r1, base, spread in ((1.5, 1.8, brick, 0.10), (1.8, 5.45, 1.0, 0.0), (5.45, 5.72, brick, 0.10)):
            ring.face([at(r0, i), at(r1, i), at(r1, i + 1), at(r0, i + 1)], "Stone", tone=k.vary(rng, spread, 0.0, base))
        ring.face([at(5.72, i, 0), at(5.72, i + 1, 0), at(5.72, i + 1), at(5.72, i)], "Stone", tone=0.8)
    # Hedge: from one side of the opening round the back to the other
    opening, middle, cells = 40.0, 5.15, 96
    path = []
    for i in range(cells + 1):
        a = math.radians(k.lerp(360 - opening, opening, i / cells))
        path.append((middle * math.sin(a), 0.0, middle * math.cos(a)))
    foliage.clipped(ring, rng, path, 0.62, 0.68, 0.24)
    # A flower border at the foot of the hedge, with room for the two urns at the back
    urns = (3.22, 4.55), (-3.22, 4.55), (2.15, -4.15), (-2.15, -4.15)
    for a0, a1 in ((80, 147), (158, 202), (213, 280)):
        def border(t, r=4.62):
            a = math.radians(k.lerp(a0, a1, t))
            return Vector((r * math.sin(a), y, r * math.cos(a)))

        n = round((a1 - a0) / 2.9)
        foliage.clipped(ring, rng, [border(i / n) for i in range(n + 1)], 0.42, 0.24, 0.17, rough=0.055, mat="Leaf")
        flowers = round((a1 - a0) * 0.51)
        for i in range(flowers):
            out = rng.uniform(-0.20, 0.11)
            spot = border((i + 0.5 + rng.uniform(-0.3, 0.3)) / flowers, 4.62 + out)
            facing = Vector((0, 1, 0)) + Vector((spot.x, 0, spot.z)).normalized() * (out * 4 - 0.2)
            colours = ((BURGUNDY, "#A5404A"), (CREAM, BLUSH))[i // 5 % 2]
            foliage.bloom(ring, rng, spot + Vector((0, 0.25 - 2.4 * out * out, 0)), facing, 0.088, colours[i % 2], 5)
    for x, z in urns:
        urn(ring, rng, x, z, (BURGUNDY, CREAM, BLUSH))
    # The sign behind, over the hedge
    z = -5.62
    for _ in ring.both_sides():
        ring.box((1.72, 1.86), (0, 2.45), (z - 0.07, z + 0.07), "Frame", 0.015, "yY", along="y")
        ring.box((1.69, 1.89), (2.45, 2.50), (z - 0.10, z + 0.10), "Trim", 0.012)
        ring.ball((1.79, 2.58, z), 0.085, "Brass", 7, 4)
    top = [(1.72 - 3.44 * i / 10, 2.32 + 0.26 * math.sin(math.pi * i / 10)) for i in range(11)]
    ring.plate([(-1.72, 1.32), (1.72, 1.32)] + top, (z - 0.03, z + 0.03), "Frame")
    under = [(x * 0.965, yy - 0.065) for x, yy in top]
    ring.ribbon(under, top, (z - 0.045, z + 0.055), "Trim")
    ring.box((-1.72, 1.72), (1.30, 1.375), (z - 0.045, z + 0.055), "Trim", 0.0, "xX")
    lo, hi, half = 1.46, 2.20, 1.55
    plate = Part("Plate", (0, (lo + hi) / 2, z + 0.034))
    plate.quad([(-half, lo, z + 0.034), (half, lo, z + 0.034), (half, hi, z + 0.034), (-half, hi, z + 0.034)], "Plate", uv=True)
    k.shade_by_occlusion([ring, plate], 0.7, reach=0.9)
    k.write("winners_circle", [ring, plate], 7000)


MODELS = {"gate_stall": gate_stall, "gate_end": gate_end, "rail_post": rail_post, "rail_bar": rail_bar, "rail_pipe": rail_pipe, "rail_stake": rail_stake, "pole": pole,
          "finish_post": finish_post,
          "tote": tote, "winners_circle": winners_circle}

if __name__ == "__main__":
    k.run(MODELS)
