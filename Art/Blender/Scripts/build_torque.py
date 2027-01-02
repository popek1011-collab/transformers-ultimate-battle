"""Build Torque (robot + muscle interceptor car) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_torque.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402  (loads bpy before bmesh)
from mech_toolkit import Part, Vector, curve, mirror  # noqa: E402
from mathutils import Matrix  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402
import bmesh  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). Read off the concept sheet palette; Rubber and Worn_Metal are extra
    "Cobalt": ((0.07, 0.25, 0.72), 0),
    "White": ((0.90, 0.90, 0.88), 0),
    "Gunmetal": ((0.24, 0.26, 0.30), 0),
    "Amber_Emissive": ((1.00, 0.52, 0.05), 1.0),
    "Rubber": ((0.075, 0.08, 0.095), 0),
    "Worn_Metal": ((0.50, 0.53, 0.58), 0),
}
B, W, G, A, T, X = range(6)

ROBOT_HEIGHT = 4.80  # matches the hero's height in the game; sole to antenna tip

# Robot joints for the left (+X) side, before scaling to ROBOT_HEIGHT
HIP = (0.175, 0.0, 1.24)
KNEE = (0.245, -0.015, 0.74)
ANKLE = (0.285, 0.025, 0.165)
SHOULDER = (0.455, 0.01, 1.97)
ELBOW = (0.590, 0.01, 1.50)
WRIST = (0.640, -0.015, 1.12)
NECK = (0.0, 0.0, 2.10)
WAIST = (0.0, 0.0, 1.42)
SHOULDER_WHEEL = (0.765, 0.055, 1.985)
SHIN_WHEEL = (0.440, 0.075, 0.375)

CAR_LENGTH = 4.40
WHEEL_RADIUS = 0.385
WHEEL_WIDTH = 0.29
WHEEL_TRACK = 0.835
FRONT_AXLE = 1.00  # distance back from the nose
REAR_AXLE = 3.55
ARCH_RADIUS = 0.440
STRIPE = 0.27      # half width of the white centre stripe

ROBOT_POSE = {
    "Torso": (4, 0, 9), "Head": (0, 0, -7), "Arm_R": (-22, 10, -14), "Forearm_R": (-58, 0, 0), "Arm_L": (10, -12, 0), "Forearm_L": (-48, 0, 14),
    "Leg_L": (-14, -9, 0), "Shin_L": (18, 3, 0), "Leg_R": (8, 9, 0), "Shin_R": (6, -3, 0),
}


# ---------------------------------------------------------------- robot

def build_robot(root, materials, collection):
    pelvis = Part("Pelvis", (0, 0, 1.30), root)
    build_pelvis(pelvis)
    torso = Part("Torso", WAIST, pelvis)
    build_torso(torso)
    head = Part("Head", NECK, torso)
    build_head(head)
    stowed = Part("ScatterCannon", (0, 0.345, 1.80), torso)
    build_scatter_cannon(stowed)
    parts = [pelvis, torso, head, stowed]
    for s, tag in ((1, "L"), (-1, "R")):
        def part(name, joint, parent):
            made = Part(name + "_" + tag, (joint[0] * s, joint[1], joint[2]), parent)
            parts.append(made)
            return made
        arm = part("Arm", SHOULDER, torso)
        build_arm(arm, s)
        wheel = part("ShoulderWheel", SHOULDER_WHEEL, arm)
        kit.build_wheel(wheel, wheel.origin, s, 0.185, 0.115, 14, T, G, B, X)
        forearm = part("Forearm", ELBOW, arm)
        build_forearm(forearm, s)
        hand = part("Hand", WRIST, forearm)
        grip = kit.build_fist(hand, WRIST, s, 1.35, G, B)
        leg = part("Leg", HIP, pelvis)
        build_thigh(leg, s)
        shin = part("Shin", KNEE, leg)
        build_shin(shin, s)
        wheel = part("ShinWheel", SHIN_WHEEL, shin)
        kit.build_wheel(wheel, wheel.origin, s, 0.185, 0.115, 14, T, G, B, X)
        foot = part("Foot", ANKLE, shin)
        build_foot(foot, s)
        if s < 0:
            blaster = Part("Blaster", grip, hand)
            build_blaster(blaster, grip)
            parts.append(blaster)
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def chip(p, points, out, mat=X):
    """Small bare-metal patch for light battle wear."""
    n = len(points)
    lift = Vector(out).normalized() * 0.004
    base = [Vector(q) for q in points]
    p.add(base + [q + lift for q in base], [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)], mat)


def build_pelvis(p):
    p.loft([((0, 0.01, 1.14), 0.20, 0.18, 0.04), ((0, 0.01, 1.24), 0.27, 0.25, 0.05), ((0, 0, 1.44), 0.28, 0.22, 0.05)], G)
    p.loft([((0, 0, 1.285), 0.40, 0.26, 0.06), ((0, 0, 1.33), 0.48, 0.30, 0.07), ((0, 0, 1.40), 0.46, 0.29, 0.07), ((0, 0, 1.43), 0.38, 0.24, 0.06)], G)
    p.slab([(-0.125, -0.13, 1.415), (0.125, -0.13, 1.415), (0.105, -0.13, 1.25), (0.055, -0.115, 1.09), (-0.055, -0.115, 1.09), (-0.105, -0.13, 1.25)], (0, -1, 0), 0.075, G, 0.02)
    p.slab([(-0.065, -0.20, 1.385), (0.065, -0.20, 1.385), (0.045, -0.20, 1.275), (-0.045, -0.20, 1.275)], (0, -1, 0), 0.018, B, 0.008)
    p.slab([(-0.11, 0.13, 1.41), (0.11, 0.13, 1.41), (0.07, 0.11, 1.16), (-0.07, 0.11, 1.16)], (0, 1, 0), 0.05, G)
    for s in (1, -1):
        p.slab(mirror(s, [(0.215, -0.11, 1.415), (0.215, 0.11, 1.415), (0.235, 0.09, 1.26), (0.235, 0, 1.215), (0.235, -0.09, 1.26)]), (s, 0, 0.1), 0.045, B)
        p.tube((s * 0.08, 0, HIP[2]), (s * 0.22, 0, HIP[2]), [0.08, 0.088, 0.07], 10, G)


def build_torso(p):
    # Banded waist
    p.loft([((0, 0, 1.40), 0.27, 0.20, 0.05), ((0, 0, 1.46), 0.245, 0.18, 0.05), ((0, 0, 1.54), 0.27, 0.20, 0.05), ((0, 0, 1.64), 0.37, 0.26, 0.06)], G)
    for z in (1.455, 1.51):
        p.slab([(-0.085, -0.085, z), (0.085, -0.085, z), (0.10, -0.085, z + 0.042), (-0.10, -0.085, z + 0.042)], (0, -1, 0), 0.035, G, 0.006)
    # Chest: the car's nose and bonnet, broad and thrust forward, tapering to the waist
    p.loft([((0, 0.01, 1.575), 0.34, 0.27, 0.07), ((0, 0.0, 1.70), 0.55, 0.40, 0.10), ((0, 0.0, 1.88), 0.76, 0.44, 0.12),
            ((0, 0.015, 2.02), 0.75, 0.38, 0.11), ((0, 0.03, 2.085), 0.44, 0.27, 0.08)], B, paint={(0, k): G for k in range(8)})
    for s in (1, -1):
        # Bonnet halves with a white edge below, meeting at a centre crease
        p.slab(mirror(s, [(0.003, -0.185, 2.055), (0.16, -0.175, 2.075), (0.315, -0.165, 2.03), (0.325, -0.18, 1.925), (0.19, -0.19, 1.745), (0.003, -0.20, 1.655)]), (0, -1, 0.10), 0.115, B, 0.02)
        p.slab(mirror(s, [(0, -0.165, 1.665), (0.185, -0.155, 1.750), (0.330, -0.145, 1.945), (0.335, -0.135, 1.845), (0.215, -0.125, 1.655), (0.075, -0.125, 1.565), (0, -0.125, 1.545)]), (0, -1, -0.08), 0.125, W, 0.016)
        # Fog-light vents
        p.slab(mirror(s, [(0.175, -0.255, 1.735), (0.285, -0.245, 1.830), (0.290, -0.245, 1.780), (0.195, -0.250, 1.690)]), (0, -1, -0.05), 0.040, G, 0.006)
        p.slab(mirror(s, [(0.195, -0.285, 1.735), (0.275, -0.275, 1.805), (0.278, -0.275, 1.779), (0.205, -0.280, 1.712)]), (0, -1, -0.05), 0.018, A, 0.004)
        # Winged chest badge from the sheet: three feathers a side
        for k in range(3):
            z = 1.955 - k * 0.052
            reach = 0.135 - k * 0.036
            p.slab(mirror(s, [(0.004, -0.300, z - 0.075), (reach, -0.296, z), (reach * 0.93, -0.296, z - 0.030), (0.004, -0.300, z - 0.108)]), (0, -1, 0.10), 0.014, W, 0.003)
        # Collar and trapezius plates
        p.slab(mirror(s, [(0.09, -0.15, 2.065), (0.215, -0.12, 2.065), (0.23, 0.12, 2.065), (0.10, 0.15, 2.065)]), (s * 0.28, 0, 1), 0.065, B)
        p.slab(mirror(s, [(0.10, -0.135, 2.115), (0.135, -0.13, 2.125), (0.145, 0.12, 2.125), (0.11, 0.13, 2.115)]), (s * 0.28, 0, 1), 0.030, W, 0.008)
        p.slab(mirror(s, [(0.315, -0.09, 1.88), (0.315, 0.09, 1.88), (0.245, 0.07, 1.70), (0.245, -0.07, 1.70)]), (s, 0, -0.3), 0.035, G)
        # Back: blue plates over a white V, amber vents below
        p.slab(mirror(s, [(0.01, 0.185, 2.05), (0.29, 0.175, 2.03), (0.315, 0.185, 1.90), (0.01, 0.205, 1.745)]), (0, 1, 0), 0.06, B, 0.014)
        p.slab(mirror(s, [(0.01, 0.190, 1.742), (0.315, 0.180, 1.895), (0.310, 0.175, 1.815), (0.01, 0.175, 1.655)]), (0, 1, 0), 0.075, W, 0.012)
        p.slab(mirror(s, [(0.095, 0.150, 1.69), (0.275, 0.165, 1.785), (0.235, 0.145, 1.645), (0.115, 0.125, 1.60)]), (0, 1, 0), 0.055, G, 0.01)
        for k in range(2):
            p.slab(mirror(s, [(0.130, 0.190, 1.678 - k * 0.032), (0.215, 0.200, 1.712 - k * 0.032), (0.212, 0.197, 1.696 - k * 0.032), (0.132, 0.187, 1.661 - k * 0.032)]), (0, 1, 0), 0.020, A, 0.003)
    p.loft([((0, 0.13, 1.45), 0.08, 0.08, 0.02), ((0, 0.17, 1.62), 0.10, 0.10, 0.02), ((0, 0.235, 1.80), 0.10, 0.10, 0.02), ((0, 0.18, 2.09), 0.10, 0.10, 0.02)], G)
    p.tube((0, 0.015, 2.04), (0, 0.005, 2.17), [0.088, 0.075, 0.078], 10, G)
    # Light wear on the raised edges
    chip(p, [(0.225, -0.283, 2.045), (0.275, -0.279, 2.035), (0.262, -0.281, 2.015), (0.235, -0.284, 2.022)], (0, -1, 0.10))
    chip(p, [(-0.265, -0.283, 1.950), (-0.225, -0.286, 1.905), (-0.250, -0.284, 1.920)], (0, -1, 0.10))
    chip(p, [(-0.17, 0.243, 2.025), (-0.10, 0.243, 2.030), (-0.12, 0.243, 2.005)], (0, 1, 0))


def build_head(p):
    p.loft([((0, 0.02, 2.135), 0.155, 0.17, 0.04), ((0, 0.005, 2.20), 0.225, 0.235, 0.055), ((0, 0.0, 2.29), 0.250, 0.275, 0.075),
            ((0, 0.01, 2.37), 0.215, 0.245, 0.075), ((0, 0.02, 2.415), 0.12, 0.155, 0.045)], B, paint={(1, 0): G, (0, 0): G, (1, 1): G, (1, 7): G})
    # Raised crest along the crown
    p.loft([((0, -0.135, 2.315), 0.052, 0.060, 0.012), ((0, -0.100, 2.385), 0.062, 0.070, 0.014), ((0, 0.020, 2.420), 0.062, 0.060, 0.014), ((0, 0.130, 2.360), 0.050, 0.070, 0.012)], B, "y")
    # Visor: dark surround, glowing swept V with a short centre drop
    p.loft([((0, -0.095, 2.195), 0.20, 0.11, 0.045), ((0, -0.100, 2.290), 0.23, 0.12, 0.05)], G)
    for s in (1, -1):
        p.slab(mirror(s, [(0.0, -0.152, 2.205), (0.022, -0.152, 2.218), (0.062, -0.150, 2.232), (0.122, -0.094, 2.262), (0.126, -0.090, 2.296), (0.062, -0.150, 2.276), (0.0, -0.152, 2.252)]), (s * 0.25, -1, 0), 0.018, A, 0.004)
        p.slab(mirror(s, [(0, -0.135, 2.258), (0.066, -0.132, 2.284), (0.134, -0.075, 2.304), (0.126, -0.055, 2.352), (0.060, -0.100, 2.372), (0, -0.112, 2.372)]), (s * 0.12, -1, 0.25), 0.036, B, 0.012)
        # Cheek guards and white jaw
        p.slab(mirror(s, [(0.098, -0.120, 2.245), (0.115, 0.00, 2.265), (0.112, 0.06, 2.225), (0.092, 0.00, 2.120), (0.072, -0.115, 2.130)]), (s, -0.1, 0), 0.036, B)
        p.slab(mirror(s, [(0.004, -0.128, 2.198), (0.050, -0.124, 2.212), (0.078, -0.090, 2.205), (0.066, -0.080, 2.128), (0.004, -0.110, 2.112)]), (s * 0.2, -1, -0.1), 0.045, W, 0.012)
        # Ear pods and antennae
        p.tube((s * 0.112, 0.03, 2.265), (s * 0.172, 0.03, 2.265), [0.062, 0.062, 0.045], 12, G, stops=[0, 0.7, 1])
        p.tube((s * 0.170, 0.03, 2.265), (s * 0.180, 0.03, 2.265), [0.026, 0.020], 8, X)
        base = [(0.135, 0.000, 2.300), (0.165, 0.000, 2.300), (0.165, 0.055, 2.300), (0.135, 0.055, 2.300)]
        knee = [(0.138, 0.018, 2.420), (0.160, 0.018, 2.420), (0.160, 0.060, 2.420), (0.138, 0.060, 2.420)]
        tip = [(0.146, 0.064, 2.500), (0.154, 0.064, 2.500), (0.154, 0.076, 2.500), (0.146, 0.076, 2.500)]
        faces = [(b * 4 + i, b * 4 + (i + 1) % 4, b * 4 + 4 + (i + 1) % 4, b * 4 + 4 + i) for b in (0, 1) for i in range(4)]
        p.add(mirror(s, base + knee + tip), faces + [(0, 1, 2, 3), (8, 9, 10, 11)], G)
    p.loft([((0, 0.11, 2.17), 0.13, 0.07, 0.02), ((0, 0.135, 2.27), 0.14, 0.06, 0.02), ((0, 0.11, 2.34), 0.10, 0.07, 0.02)], G)
    chip(p, [(0.040, -0.150, 2.345), (0.085, -0.120, 2.345), (0.070, -0.135, 2.330)], (0.12, -1, 0.25))


def build_arm(p, s):
    x, _, z = SHOULDER
    p.tube((s * 0.30, 0.01, z), (s * (x + 0.08), 0.01, z), [0.075, 0.09, 0.09, 0.06], 10, G)
    # Slab-sided shoulder block, wider at the top, with a white lower cuff
    p.loft([((s * 0.370, 0.01, 2.030), 0.22, 0.26, 0.04), ((s * 0.420, 0.01, 2.035), 0.32, 0.36, 0.055), ((s * 0.600, 0.01, 2.045), 0.36, 0.38, 0.06),
            ((s * 0.700, 0.01, 2.040), 0.32, 0.32, 0.055)], B, "x")
    p.slab(mirror(s, [(0.405, -0.130, 2.205), (0.405, 0.150, 2.205), (0.660, 0.150, 2.215), (0.660, -0.130, 2.215)]), (0, 0, 1), 0.032, B, 0.014)
    p.slab(mirror(s, [(0.435, -0.165, 2.180), (0.650, -0.175, 2.180), (0.655, -0.175, 2.000), (0.440, -0.165, 1.985)]), (0, -1, 0), 0.032, B, 0.014)
    for f in (1, -1):
        y0 = 0.01 + f * 0.145
        p.slab(mirror(s, [(0.410, y0, 1.975), (0.680, y0, 1.985), (0.655, y0, 1.850), (0.440, y0, 1.845)]), (0, f, 0), 0.045, W, 0.012)
    p.slab(mirror(s, [(0.655, -0.15, 1.985), (0.655, 0.17, 1.985), (0.640, 0.14, 1.850), (0.640, -0.12, 1.850)]), (s, 0, -0.1), 0.040, W, 0.012)
    p.tube((s * 0.66, SHOULDER_WHEEL[1], SHOULDER_WHEEL[2]), (s * 0.72, SHOULDER_WHEEL[1], SHOULDER_WHEEL[2]), [0.07, 0.07], 10, G)
    # Upper arm
    p.loft([((s * 0.480, 0.01, 1.92), 0.15, 0.16, 0.04), ((s * 0.545, 0.01, 1.68), 0.13, 0.14, 0.04), ((s * 0.585, 0.01, 1.51), 0.11, 0.12, 0.03)], G)
    p.loft([((s * 0.515, 0.01, 1.825), 0.16, 0.18, 0.045), ((s * 0.528, 0.01, 1.775), 0.19, 0.21, 0.055), ((s * 0.552, 0.01, 1.655), 0.18, 0.20, 0.055), ((s * 0.565, 0.01, 1.61), 0.14, 0.16, 0.04)], W)
    chip(p, mirror(s, [(0.560, -0.207, 2.165), (0.630, -0.207, 2.168), (0.612, -0.207, 2.140), (0.580, -0.207, 2.148)]), (0, -1, 0))
    chip(p, mirror(s, [(0.450, -0.207, 2.030), (0.475, -0.207, 2.012), (0.448, -0.207, 2.002)]), (0, -1, 0))


def build_forearm(p, s):
    ex, ey, ez = ELBOW
    p.tube((s * (ex - 0.085), ey, ez), (s * (ex + 0.085), ey, ez), [0.06, 0.075, 0.075, 0.06], 12, G)
    p.loft([((s * 0.592, 0.01, 1.50), 0.10, 0.11, 0.03), ((s * 0.615, 0.00, 1.32), 0.13, 0.14, 0.03), ((s * 0.638, -0.012, 1.11), 0.10, 0.10, 0.03)], G)
    # Heavy gauntlet: blue shell, white cuff
    p.loft([((s * 0.598, 0.005, 1.455), 0.16, 0.17, 0.045), ((s * 0.604, 0.003, 1.415), 0.225, 0.245, 0.06), ((s * 0.622, -0.004, 1.265), 0.235, 0.255, 0.06),
            ((s * 0.628, -0.007, 1.215), 0.240, 0.260, 0.06), ((s * 0.636, -0.010, 1.150), 0.215, 0.230, 0.055), ((s * 0.638, -0.011, 1.125), 0.165, 0.175, 0.045)], B,
           paint={(b, k): W for b in (3, 4) for k in range(8)} | {"end": G})
    p.slab(mirror(s, [(0.712, -0.085, 1.420), (0.712, 0.085, 1.420), (0.735, 0.08, 1.275), (0.735, -0.08, 1.275)]), (s, 0, 0.1), 0.028, B, 0.012)
    # Punch piston along the outer edge
    for dy in (-0.045, 0.045):
        p.tube((s * 0.650, 0.135 + 0.0, 1.450) if dy < 0 else (s * 0.585, 0.135, 1.450), (s * 0.668, 0.125, 1.205) if dy < 0 else (s * 0.603, 0.125, 1.205),
               [0.016, 0.016, 0.027, 0.027], 8, X, stops=[0, 0.38, 0.42, 1], paint={1: G, 2: G, "end": G})
    chip(p, mirror(s, [(0.560, -0.131, 1.300), (0.600, -0.133, 1.285), (0.575, -0.133, 1.272)]), (0, -1, 0))
    chip(p, mirror(s, [(0.655, -0.130, 1.405), (0.690, -0.125, 1.390), (0.668, -0.131, 1.372)]), (0, -1, 0))


def build_thigh(p, s):
    p.loft([((s * 0.185, 0, 1.22), 0.15, 0.16, 0.04), ((s * 0.215, 0, 1.00), 0.15, 0.17, 0.04), ((s * 0.243, -0.01, 0.76), 0.13, 0.14, 0.03)], G)
    p.loft([((s * 0.190, -0.004, 1.185), 0.165, 0.190, 0.05), ((s * 0.200, -0.008, 1.125), 0.225, 0.255, 0.065), ((s * 0.215, -0.010, 1.02), 0.225, 0.260, 0.07),
            ((s * 0.232, -0.012, 0.880), 0.185, 0.215, 0.055), ((s * 0.238, -0.012, 0.835), 0.145, 0.165, 0.045)], W, paint={4: G})
    p.slab(mirror(s, [(0.305, -0.07, 1.120), (0.305, 0.07, 1.120), (0.322, 0.06, 0.97), (0.322, 0, 0.915), (0.322, -0.06, 0.97)]), (s, 0, 0.1), 0.026, G)


def build_shin(p, s):
    kx, ky, kz = KNEE
    p.tube((s * (kx - 0.105), ky, kz), (s * (kx + 0.105), ky, kz), [0.065, 0.085, 0.085, 0.065], 12, G)
    x = s * kx
    p.slab([(x - 0.098, -0.085, 0.750), (x - 0.062, -0.072, 0.850), (x + 0.062, -0.072, 0.850), (x + 0.098, -0.085, 0.750), (x + 0.068, -0.105, 0.640), (x - 0.068, -0.105, 0.640)], (0, -1, 0.12), 0.075, B, 0.022)
    p.slab([(x - 0.045, -0.155, 0.815), (x + 0.045, -0.155, 0.815), (x + 0.055, -0.165, 0.760), (x - 0.055, -0.165, 0.760)], (0, -1, 0.12), 0.016, W, 0.006)
    p.loft([((s * 0.248, -0.005, 0.74), 0.12, 0.13, 0.03), ((s * 0.265, 0.02, 0.45), 0.16, 0.18, 0.04), ((s * 0.284, 0.025, 0.14), 0.12, 0.12, 0.03)], G)
    # Big flared shin, widest above the ankle
    p.loft([((s * 0.250, -0.008, 0.690), 0.175, 0.185, 0.05), ((s * 0.255, -0.002, 0.635), 0.240, 0.270, 0.065), ((s * 0.266, 0.010, 0.480), 0.265, 0.310, 0.07),
            ((s * 0.278, 0.008, 0.300), 0.275, 0.310, 0.07), ((s * 0.284, 0.002, 0.225), 0.280, 0.315, 0.07), ((s * 0.284, 0.002, 0.190), 0.235, 0.265, 0.06)], B)
    p.slab(mirror(s, [(0.190, -0.128, 0.585), (0.325, -0.128, 0.585), (0.360, -0.132, 0.285), (0.325, -0.132, 0.245), (0.240, -0.132, 0.245), (0.200, -0.132, 0.285)]), (0, -1, 0), 0.045, B, 0.018)
    p.slab(mirror(s, [(0.215, -0.170, 0.330), (0.345, -0.170, 0.330), (0.335, -0.170, 0.270), (0.230, -0.170, 0.270)]), (0, -1, 0), 0.016, W, 0.006)
    # Calf housing with amber tail-light vents
    p.slab([(x - 0.075, 0.130, 0.610), (x + 0.085, 0.130, 0.610), (x + s * 0.03 + 0.085, 0.145, 0.330), (x + s * 0.03 - 0.085, 0.145, 0.330)], (0, 1, 0), 0.050, G, 0.014)
    for k in range(2):
        z = 0.505 - k * 0.065
        p.slab([(x + s * 0.012 - 0.055, 0.180, z), (x + s * 0.012 + 0.055, 0.180, z), (x + s * 0.012 + 0.055, 0.184, z - 0.036), (x + s * 0.012 - 0.055, 0.184, z - 0.036)], (0, 1, 0), 0.018, A, 0.004)
    p.tube((s * 0.36, SHIN_WHEEL[1], SHIN_WHEEL[2]), (s * 0.40, SHIN_WHEEL[1], SHIN_WHEEL[2]), [0.07, 0.07], 10, G)
    chip(p, mirror(s, [(0.300, -0.173, 0.565), (0.322, -0.173, 0.560), (0.328, -0.173, 0.500), (0.312, -0.173, 0.530)]), (0, -1, 0))
    chip(p, mirror(s, [(0.212, -0.173, 0.400), (0.236, -0.173, 0.385), (0.214, -0.173, 0.362)]), (0, -1, 0))


def build_foot(p, s):
    ax, ay, az = ANKLE
    p.tube((s * (ax - 0.12), ay, az), (s * (ax + 0.12), ay, az), [0.055, 0.075, 0.075, 0.055], 10, G)
    x = s * (ax + 0.006)
    p.loft([((x, 0.205, 0.042), 0.19, 0.084, 0.016), ((x, 0.150, 0.042), 0.255, 0.084, 0.016), ((x, -0.190, 0.042), 0.300, 0.084, 0.016), ((x, -0.330, 0.038), 0.240, 0.076, 0.016), ((x, -0.365, 0.032), 0.17, 0.062, 0.016)], G, "y")
    p.loft([((x, 0.175, 0.120), 0.16, 0.12, 0.03), ((x, 0.120, 0.135), 0.215, 0.16, 0.04), ((x, -0.060, 0.140), 0.240, 0.17, 0.05), ((x, -0.190, 0.108), 0.250, 0.11, 0.035), ((x, -0.225, 0.094), 0.240, 0.08, 0.025)], W, "y",
           paint={(0, k): G for k in range(8)} | {"start": G})
    p.loft([((x, -0.205, 0.100), 0.275, 0.090, 0.03), ((x, -0.295, 0.088), 0.240, 0.072, 0.026), ((x, -0.345, 0.074), 0.170, 0.044, 0.016)], B, "y")
    p.slab([(x + s * 0.112, -0.12, 0.095), (x + s * 0.112, 0.12, 0.095), (x + s * 0.098, 0.08, 0.195), (x + s * 0.098, -0.05, 0.195)], (s, 0, 0.1), 0.028, W)
    chip(p, [(x - 0.055, -0.318, 0.107), (x + 0.01, -0.318, 0.107), (x - 0.01, -0.296, 0.1115)], (0, -0.35, 1))


def build_blaster(p, grip):
    """Primary gun. Modelled aiming along -Y, then turned to follow the hanging forearm."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.012, -0.075), 0.044, 0.060, 0.012), ((0, 0.0, 0.060), 0.044, 0.065, 0.012)], G)
    z = 0.120
    p.loft([((0, 0.150, z), 0.070, 0.090, 0.02), ((0, 0.115, z), 0.105, 0.135, 0.03), ((0, -0.195, z), 0.105, 0.135, 0.03), ((0, -0.230, z), 0.080, 0.105, 0.02)], G, "y")
    for s in (1, -1):
        p.slab(mirror(s, [(0.048, 0.090, z + 0.050), (0.048, 0.090, z - 0.030), (0.048, -0.150, z - 0.045), (0.048, -0.190, z + 0.050)]), (s, 0, 0), 0.020, B, 0.007)
    p.tube((0, -0.215, z + 0.012), (0, -0.500, z + 0.012), [0.042, 0.042, 0.058, 0.058, 0.046], 10, X, stops=[0, 0.30, 0.36, 0.86, 1], paint={1: G, 2: G, 3: G, "end": T})
    p.tube((0, -0.215, z - 0.045), (0, -0.395, z - 0.045), [0.022, 0.022], 8, G)
    p.loft([((0, 0.070, z + 0.085), 0.040, 0.045, 0.010), ((0, -0.110, z + 0.085), 0.040, 0.045, 0.010)], G, "y", paint={"end": A})
    p.block((0, -0.075, z - 0.105), (0.050, 0.075, 0.105), G, 0.01)
    p.matrix = Matrix.Identity(4)


def build_scatter_cannon(p):
    """Heavy Scatter Cannon, stowed muzzle-down along the spine."""
    y = 0.345
    p.block((0, 0.285, 1.83), (0.09, 0.07, 0.16), G, 0.01)
    p.loft([((0, y, 2.085), 0.070, 0.070, 0.02), ((0, y, 2.040), 0.120, 0.110, 0.03), ((0, y, 1.760), 0.130, 0.120, 0.03), ((0, y, 1.715), 0.100, 0.095, 0.02)], G)
    p.slab([(-0.045, y + 0.055, 2.020), (0.045, y + 0.055, 2.020), (0.045, y + 0.055, 1.790), (-0.045, y + 0.055, 1.790)], (0, 1, 0), 0.022, B, 0.008)
    for x in (-0.034, 0.034):
        p.tube((x, y, 1.735), (x, y, 1.385), [0.030, 0.030, 0.040, 0.040], 10, X, stops=[0, 0.70, 0.76, 1], paint={1: G, 2: G, "end": T})
    p.block((0, y + 0.004, 1.560), (0.150, 0.090, 0.085), W, 0.014)


# ---------------------------------------------------------------- car

# Profiles by distance back from the nose, read off the side view
SHOULDER_Z = curve([(0, 0.695), (0.12, 0.745), (0.55, 0.825), (1.00, 0.910), (1.60, 0.890), (2.30, 0.895), (3.00, 0.945), (3.55, 1.005), (4.10, 0.995), (4.40, 0.965)])
DECK_Z = curve([(0, 0.715), (0.12, 0.770), (0.55, 0.860), (1.00, 0.925), (1.55, 0.960), (2.60, 0.985), (3.55, 1.020), (4.40, 0.985)])
HALF_WIDTH = curve([(0, 0.840), (0.25, 0.905), (1.00, 0.965), (1.65, 0.915), (2.80, 0.925), (3.55, 0.985), (4.10, 0.935), (4.40, 0.875)])
SILL_Z = curve([(0, 0.24), (0.50, 0.19), (1.50, 0.18), (3.00, 0.19), (4.00, 0.24), (4.40, 0.36)])
ROOF_Z = curve([(1.42, 0.940), (1.80, 1.150), (2.12, 1.300), (2.42, 1.355), (2.78, 1.345), (3.20, 1.245), (3.65, 1.105), (4.02, 0.975)])
ROOF_HALF = curve([(1.42, 0.68), (2.12, 0.570), (2.78, 0.565), (3.20, 0.56), (4.02, 0.58)])
CABIN_HALF = curve([(1.42, 0.74), (1.95, 0.800), (2.80, 0.810), (3.40, 0.79), (4.02, 0.72)])


def car_y(u):
    return u - CAR_LENGTH / 2


def lower_edge(u):
    z = SILL_Z(u)
    for axle in (FRONT_AXLE, REAR_AXLE):
        d = abs(u - axle)
        if d < ARCH_RADIUS:
            z = max(z, WHEEL_RADIUS + math.sqrt(ARCH_RADIUS ** 2 - d * d))
    return z


def build_car(root, materials, collection):
    body = Part("Body", (0, 0, 0), root)
    build_body(body)
    surface = BVHTree.FromBMesh(body.bm)
    build_cabin(body)
    build_details(body, surface)
    parts = [body]
    for axle, end in ((FRONT_AXLE, "F"), (REAR_AXLE, "R")):
        for s, tag in ((1, "L"), (-1, "R")):
            wheel = Part("Wheel_" + end + tag, (s * WHEEL_TRACK, car_y(axle), WHEEL_RADIUS), root)
            kit.build_wheel(wheel, wheel.origin, s, WHEEL_RADIUS, WHEEL_WIDTH, 20, T, G, B, X)
            parts.append(wheel)
    for s, tag in ((1, "L"), (-1, "R")):
        gun = Part("BumperCannon_" + tag, (s * 0.30, -2.02, 0.345), root)
        x, y, z = gun.origin
        gun.tube((x, y + 0.06, z), (x, y - 0.270, z), [0.056, 0.056, 0.038, 0.038, 0.050, 0.050], 10, X, stops=[0, 0.35, 0.40, 0.72, 0.76, 1], paint={"end": T, 0: G, 1: G})
        parts.append(gun)
    for part in parts:
        part.finish(materials, collection)


# Side-view lines (u, z) -> (u, z). The white flash fills the gap between the two.
FLASH_TOP = (1.43, 0.800, 3.02, 0.835)
FLASH_LOW = (1.43, 0.465, 3.02, 0.815)
SKIRT = (0.0, 0.295, 4.4, 0.330)


def build_body(p):
    """One closed quad shell. Rows follow the wheel arches so there are no boolean cuts."""
    stations = [0.0, 0.05, 0.16, 0.36]
    for axle in (FRONT_AXLE, REAR_AXLE):
        stations += [axle + ARCH_RADIUS * math.sin(math.radians(a)) for a in (-90, -72, -48, -24, 0, 24, 48, 72, 90)]
        if axle == FRONT_AXLE:
            stations += [1.75, 2.10, 2.50, 2.82]
    stations += [4.12, 4.30, 4.40]
    points = []
    for u in stations:
        low, top, wide, sill = lower_edge(u), SHOULDER_Z(u), HALF_WIDTH(u), SILL_Z(u)
        waist = min(max((u - 1.40) / 0.3, 0), 1) * min(max((3.10 - u) / 0.3, 0), 1)  # door hollow
        row = [(0.0, sill), (0.600, sill), (0.615, low), (wide - 0.035, low)]
        for t, inset in ((0.14, 0.008), (0.40, 0.040 * waist), (0.66, 0.010 + 0.010 * waist), (0.88, 0.018)):
            row.append((wide - inset, low + (top - low) * t))
        row += [(wide - 0.070, top), (wide * 0.72, top * 0.4 + DECK_Z(u) * 0.6), (STRIPE, DECK_Z(u) + 0.006), (0.035, DECK_Z(u) + 0.008), (0.0, DECK_Z(u) + 0.008)]
        front = max(0.0, 1 - u / 0.45) * 0.13
        rear = max(0.0, (u - 4.0) / 0.40) * 0.08
        points += [(x, car_y(u) + (x / 0.98) ** 2 * (front - rear), z) for x, z in row]
    half, n = 13, len(stations)
    base = len(points)
    points += [(-x, y, z) for x, y, z in points]  # mirrored half; centre verts merge in add()
    faces, mats = [], []
    for side in (0, base):
        for i in range(n - 1):
            for j in range(half - 1):
                a = side + i * half + j
                faces.append((a, a + 1, a + half + 1, a + half))
                mats.append(G if j < 3 else W if j == 10 or (j == 11 and stations[i] > 2) else B)
        for end in (0, n - 1):
            r = side + end * half
            for quad in ((0, 1, 11, 12), (1, 2, 10, 11), (2, 3, 9, 10), (3, 4, 8, 9), (4, 5, 7, 8), (5, 6, 7)):
                faces.append(tuple(r + k for k in quad))
                mats.append(B)
    shell = Part("shell")
    shell.add(points, faces, mats)
    for line in (FLASH_TOP, FLASH_LOW, SKIRT):  # crisp colour breaks: cut along the line, then paint each side
        cut_side(shell.bm, line)
    for f in shell.bm.faces:
        c = f.calc_center_median()
        u, z = c.y + CAR_LENGTH / 2, c.z
        if f.material_index != B or abs(c.x) < 0.5:
            continue
        if z < line_z(SKIRT, u):
            f.material_index = G
        elif FLASH_TOP[0] < u < FLASH_TOP[2] and line_z(FLASH_LOW, u) < z < line_z(FLASH_TOP, u):
            f.material_index = W
    p._merge(shell.bm)


def line_z(line, u):
    u0, z0, u1, z1 = line
    return z0 + (z1 - z0) * (u - u0) / (u1 - u0)


def cut_side(bm, line):
    u0, z0, u1, z1 = line
    pool = [f for f in bm.faces if f.material_index == B and abs(f.calc_center_median().x) > 0.5
            and u0 - 0.02 <= f.calc_center_median().y + CAR_LENGTH / 2 <= u1 + 0.02]
    geom = set(pool) | {e for f in pool for e in f.edges} | {v for f in pool for v in f.verts}
    bmesh.ops.bisect_plane(bm, geom=list(geom), dist=1e-4, plane_co=(0, car_y(u0), z0), plane_no=Vector((0, z1 - z0, u0 - u1)).normalized())


def build_cabin(p):
    """Fastback greenhouse. Dark glass all round, thick blue rear pillars, white stripe over the roof."""
    stations = [1.42, 1.52, 1.80, 2.12, 2.42, 2.52, 2.78, 3.00, 3.20, 3.65, 3.78, 4.02]
    columns = 9
    points = []
    for u in stations:
        roof, rail, base = ROOF_Z(u), ROOF_HALF(u), CABIN_HALF(u)
        floor = min(SHOULDER_Z(u), DECK_Z(u)) - 0.05
        drop = min(0.065, (roof - floor) * 0.3)
        row = [(0, floor), (base, floor), (base - 0.008, floor + 0.070), (rail + 0.050, roof - drop), (rail, roof - drop * 0.35), (rail - 0.055, roof - 0.012), (STRIPE, roof - 0.002), (0.035, roof), (0, roof)]
        bow = max(0.0, 1 - (u - 1.42) / 0.8) * 0.17
        points += [(x, car_y(u) + bow * (x / 0.7) ** 2, z) for x, z in row]
    base = len(points)
    points += [(-x, y, z) for x, y, z in points]
    faces, mats = [], []
    for side in (0, base):
        for i in range(len(stations) - 1):
            mid = (stations[i] + stations[i + 1]) / 2
            for j in range(columns - 1):
                a = side + i * columns + j
                faces.append((a, a + 1, a + columns + 1, a + columns))
                screen = j >= 5 and (1.52 < mid < 2.12 or 3.20 < mid < 3.65)
                window = j == 2 and 1.80 < mid < 3.00 and not 2.42 < mid < 2.52
                mats.append(T if screen or window else W if j in (6, 7) and mid > 2.12 else B)
        for end in (0, len(stations) - 1):
            r = side + end * columns
            for quad in ((0, 1, 7, 8), (1, 2, 6, 7), (2, 3, 5, 6), (3, 4, 5)):
                faces.append(tuple(r + k for k in quad))
                mats.append(B)
    p.add(points, faces, mats)


def build_details(p, surface):
    def cast(origin, direction):
        hit = surface.ray_cast(Vector(origin), Vector(direction))[0]
        if hit is None:
            raise RuntimeError("detail misses the body at %s" % (origin,))
        return hit

    def front(x, z, inset=0.012):
        return cast((x, -4, z), (0, 1, 0)) + Vector((0, inset, 0))

    def back(x, z, inset=0.012):
        return cast((x, 4, z), (0, -1, 0)) - Vector((0, inset, 0))

    def top(x, u, inset=0.012):
        return cast((x, car_y(u), 3), (0, 0, -1)) - Vector((0, 0, inset))

    # Full-width dark grille with a white nose blade under it
    p.slab([front(x, z) for x, z in ((-0.80, 0.655), (0, 0.675), (0.80, 0.655), (0.78, 0.485), (0, 0.470), (-0.78, 0.485))], (0, -1, 0), 0.035, G, 0.01)
    p.slab([front(x, z) for x, z in ((-0.60, 0.450), (0, 0.440), (0.60, 0.450), (0.56, 0.270), (0, 0.270), (-0.56, 0.270))], (0, -1, 0), 0.030, T, 0.008)
    p.slab([(-0.78, -2.17, 0.170), (0.78, -2.17, 0.170), (0.93, -1.80, 0.170), (-0.93, -1.80, 0.170)], (0, 0, 1), 0.070, G)
    for s in (1, -1):
        # Two square amber lamps a side, then a fog lamp in the bumper
        for x0, x1 in ((0.38, 0.55), (0.585, 0.755)):
            p.slab([front(s * x, z, -0.018) for x, z in ((x0, 0.640), (x1, 0.632), (x1, 0.520), (x0, 0.515))], (0, -1, 0), 0.026, A, 0.008)
        p.slab([front(s * x, z, -0.010) for x, z in ((0.03, 0.640), (0.34, 0.635), (0.34, 0.610), (0.03, 0.612))], (0, -1, 0), 0.018, X, 0.004)
        p.slab([front(s * x, z, -0.010) for x, z in ((0.03, 0.560), (0.34, 0.560), (0.34, 0.535), (0.03, 0.532))], (0, -1, 0), 0.018, X, 0.004)
        p.slab([front(s * x, z) for x, z in ((0.02, 0.475), (0.46, 0.480), (0.80, 0.485), (0.79, 0.435), (0.50, 0.415), (0.02, 0.420))], (0, -1, 0), 0.065, W, 0.012)
        p.slab([front(s * x, z) for x, z in ((0.585, 0.415), (0.785, 0.430), (0.770, 0.355), (0.605, 0.345))], (0, -1, 0), 0.035, G, 0.008)
        p.slab([front(s * x, z, -0.015) for x, z in ((0.615, 0.403), (0.755, 0.413), (0.745, 0.370), (0.628, 0.363))], (0, -1, 0), 0.022, A, 0.005)
        # White corner fangs
        p.slab([front(s * x, z) for x, z in ((0.445, 0.330), (0.560, 0.335), (0.760, 0.345), (0.720, 0.255), (0.480, 0.255))], (s * 0.15, -1, 0), 0.085, W, 0.014)
        # Bonnet scoops
        p.slab([top(s * x, u) for x, u in ((0.42, 0.86), (0.56, 0.92), (0.58, 1.18), (0.44, 1.14))], (0, 0, 1), 0.030, G, 0.01)
        # Tail lamps: dark panel, three amber bars a side
        p.slab([back(s * x, z) for x, z in ((0.26, 0.905), (0.80, 0.890), (0.79, 0.715), (0.28, 0.715))], (0, 1, 0), 0.032, G, 0.008)
        for k in range(3):
            x0 = 0.33 + k * 0.155
            p.slab([back(s * x, z, -0.016) for x, z in ((x0, 0.875), (x0 + 0.115, 0.872), (x0 + 0.115, 0.745), (x0, 0.745))], (0, 1, 0), 0.022, A, 0.006)
        p.tube((s * 0.48, 2.05, 0.315), (s * 0.48, 2.265, 0.315), [0.048, 0.052, 0.052], 10, X, paint={"end": T})
        # Side markers and door handle
        for u, z in ((0.33, 0.60), (4.08, 0.72)):
            hit = cast((s * 3, car_y(u), z), (-s, 0, 0))
            p.slab([hit + Vector((-s * 0.01, dy, dz)) for dy, dz in ((-0.06, 0.02), (0.06, 0.02), (0.06, -0.02), (-0.06, -0.02))], (s, 0, 0), 0.022, A, 0.004)
        hit = cast((s * 3, car_y(2.70), 0.845), (-s, 0, 0))
        p.slab([hit + Vector((-s * 0.01, dy, dz)) for dy, dz in ((-0.07, 0.016), (0.07, 0.020), (0.07, -0.012), (-0.07, -0.016))], (s, 0, 0), 0.026, G, 0.005)
        for u0, u1 in ((1.50, 1.56), (2.86, 2.76)):  # door seams
            steps = [cast((s * 3, car_y(u0 + (u1 - u0) * k / 5), 0.86 - 0.52 * k / 5), (-s, 0, 0)) for k in range(6)]
            pts = [v + Vector((s * dx, dy, 0)) for v in steps for dx, dy in ((-0.012, 0), (0.006, 0), (0.006, 0.012), (-0.012, 0.012))]
            faces = [(4 * b + k, 4 * b + (k + 1) % 4, 4 * b + 4 + (k + 1) % 4, 4 * b + 4 + k) for b in range(5) for k in range(4)]
            p.add(pts, faces + [(0, 1, 2, 3), (20, 21, 22, 23)], T)
        p.slab([(s * 0.85, car_y(u), z) for u, z in ((1.48, 0.150), (3.08, 0.150), (3.08, 0.285), (1.48, 0.235))], (s, 0, 0), 0.085, G)
        p.loft([((s * 0.77, car_y(1.86), 0.925), 0.05, 0.03, 0.01), ((s * 0.90, car_y(1.86), 0.960), 0.05, 0.03, 0.01)], B, "x")
        p.loft([((s * 0.88, car_y(1.87), 0.985), 0.09, 0.08, 0.025), ((s * 0.94, car_y(1.86), 0.985), 0.15, 0.115, 0.035), ((s * 1.03, car_y(1.90), 0.985), 0.10, 0.09, 0.03)], B, "x")
        for axle in (FRONT_AXLE, REAR_AXLE):
            build_arch_lip(p, s, axle)
    # Lip spoiler and rear bumper
    for x, width, mat in ((0, 2 * STRIPE, W), (STRIPE + 0.29, 0.58, B), (-STRIPE - 0.29, 0.58, B)):
        p.loft([((x, car_y(3.98), 0.965), width, 0.070, 0.008), ((x, car_y(4.24), 0.975), width, 0.110, 0.008), ((x, car_y(4.44), 0.995), width, 0.120, 0.008), ((x, car_y(4.46), 1.005), width, 0.060, 0.008)], mat, "y")
    p.loft([((0, car_y(4.18), 0.500), 1.86, 0.17, 0.04), ((0, car_y(4.42), 0.500), 1.72, 0.17, 0.04), ((0, car_y(4.47), 0.500), 1.60, 0.12, 0.03)], G, "y")
    p.slab([(-0.62, 1.80, 0.23), (0.62, 1.80, 0.23), (0.62, 2.20, 0.34), (-0.62, 2.20, 0.34)], (0, 0, 1), 0.07, G)


def build_arch_lip(p, s, axle):
    """White flare that follows the wheel arch."""
    steps, inner, outer = 10, ARCH_RADIUS - 0.012, ARCH_RADIUS + 0.048
    points, faces = [], []
    for k in range(steps + 1):
        a = math.radians(-100 + 200 * k / steps)
        for radius, x in ((inner, -0.05), (inner, 0.016), (outer, 0.010), (outer, -0.05)):
            u, z = axle + radius * math.sin(a), WHEEL_RADIUS + radius * math.cos(a)
            points.append((s * (HALF_WIDTH(axle) + x), car_y(u), z))
    for k in range(steps):
        for i in range(4):
            faces.append((4 * k + i, 4 * k + (i + 1) % 4, 4 * k + 4 + (i + 1) % 4, 4 * k + 4 + i))
    p.add(points, faces + [(0, 1, 2, 3), (4 * steps, 4 * steps + 1, 4 * steps + 2, 4 * steps + 3)], W)


if __name__ == "__main__":
    kit.run("Torque", COLORS, build_robot, build_car, ROBOT_POSE, [
        ("torque-robot.png", "robot", (-0.60, -1, 0.14), (0, 0, 0.49 * ROBOT_HEIGHT), 2.85 * ROBOT_HEIGHT, (1200, 1500), 80),
        ("torque-robot-back.png", "robot", (0.65, 1, 0.20), (0, 0, 0.49 * ROBOT_HEIGHT), 2.85 * ROBOT_HEIGHT, (1200, 1500), 80),
        ("torque-car.png", "alt", (-0.95, -1, 0.42), (0, 0, 0.60), 10.2, (1600, 1000), 75),
        ("torque-car-back.png", "alt", (0.95, 1, 0.50), (0, 0, 0.60), 10.2, (1600, 1000), 75),
    ], alt_offset=3.4)
