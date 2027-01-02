"""Build Shredline (speedster robot + sport motorcycle) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_shredline.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
He stands on Kestrel's lean skeleton. The hips, thighs and forearms come from build_kestrel.py; the rest is his own.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, mirror  # noqa: E402
import build_kestrel as lean  # noqa: E402
from mech_parts import chip, fin, lathe, muzzle, panel, preview_shots, ring  # noqa: E402
from mathutils import Matrix  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). The first four must stay in Kestrel's order. The last six are extra
    "Obsidian": ((0.125, 0.13, 0.155), 0),
    "Acid_Lime": ((0.62, 0.86, 0.10), 0),
    "Charcoal": ((0.265, 0.28, 0.32), 0),
    "Lime_Emissive": ((0.66, 1.00, 0.10), 1.0),
    "Gunmetal": ((0.44, 0.46, 0.50), 0),
    "Rubber": ((0.060, 0.063, 0.072), 0),
    "Worn_Metal": ((0.58, 0.60, 0.64), 0),
    "Windscreen": ((0.34, 0.40, 0.48), 0),
    "Headlight_Emissive": ((0.86, 0.95, 1.00), 1.0),
    "Tail_Red_Emissive": ((0.95, 0.08, 0.08), 0.8),
    "Fork_Gold": ((0.72, 0.52, 0.16), 0),
}
O, R, S, E, G, T, X, L, H, Q, F = range(11)

ROBOT_HEIGHT = 4.30  # sole to helmet fin tip

WHEEL_RADIUS = 0.43         # metres, both wheels. The robot's calf wheels are the same size
CALF_WHEEL = (0.385, 0.105, 0.475)
CALF_WHEEL_RADIUS = 0.253   # before scaling to ROBOT_HEIGHT

FRONT_AXLE = (-1.175, 0.43)  # (y, z) in metres
REAR_AXLE = (1.175, 0.43)
FRONT_TYRE, REAR_TYRE = 0.23, 0.29
RAKE = math.radians(33)     # lean of the steering axis away from vertical
SWING_PIVOT = (0.36, 0.68)

ROBOT_POSE = {
    "Torso": (4, 0, 8), "Head": (-2, 0, -6), "Arm_R": (-22, 20, 0), "Forearm_R": (-66, 0, 8), "Arm_L": (2, -24, 0), "Forearm_L": (-72, 0, 0),
    "Leg_L": (-14, -10, 0), "Shin_L": (18, 2, 0), "Leg_R": (9, 11, 0), "Shin_R": (6, -2, 0),
}


# ---------------------------------------------------------------- robot

def build_robot(root, materials, collection):
    pelvis = Part("Pelvis", (0, 0, 1.43), root)
    lean.build_pelvis(pelvis)
    torso = Part("Torso", lean.WAIST, pelvis)
    build_torso(torso)
    head = Part("Head", lean.NECK, torso)
    build_head(head)
    parts = [pelvis, torso, head]
    for s, tag in ((1, "L"), (-1, "R")):
        def part(name, joint, parent):
            made = Part(name + "_" + tag, (joint[0] * s, joint[1], joint[2]), parent)
            parts.append(made)
            return made
        arm = part("Arm", lean.SHOULDER, torso)
        build_arm(arm, s)
        forearm = part("Forearm", lean.ELBOW, arm)
        lean.build_forearm(forearm, s)
        # Lime slash down the front of the gauntlet
        forearm.slab(mirror(s, [(0.462, -0.082, 1.462), (0.492, -0.084, 1.472), (0.556, -0.090, 1.312), (0.530, -0.090, 1.296)]), (0, -1, 0), 0.014, R, 0.004)
        hand = part("Hand", lean.WRIST, forearm)
        grip = kit.build_fist(hand, lean.WRIST, s, 1.05, S, O)
        gun = Part("ShredderSMG_" + tag, grip, hand)
        to_hand = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
        build_smg(gun, to_hand)
        magazine = Part("Magazine_" + tag, to_hand @ Vector((0, -0.165, 0.040)), gun)
        build_magazine(magazine, to_hand)
        parts += [gun, magazine]
        leg = part("Leg", lean.HIP, pelvis)
        lean.build_thigh(leg, s)
        leg.slab(mirror(s, [(0.214, -0.092, 1.235), (0.244, -0.070, 1.220), (0.250, -0.072, 1.060), (0.230, -0.086, 0.965), (0.222, -0.090, 1.080)]), (s * 0.7, -1, 0), 0.016, R, 0.005)
        shin = part("Shin", lean.KNEE, leg)
        build_shin(shin, s)
        wheel = part("CalfWheel", CALF_WHEEL, shin)
        bike_wheel(wheel, wheel.origin, CALF_WHEEL_RADIUS, 0.135, 18, discs=(s,))
        foot = part("Foot", lean.ANKLE, shin)
        build_foot(foot, s)
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_torso(p):
    p.loft([((0, 0, 1.49), 0.21, 0.16, 0.05), ((0, 0, 1.55), 0.185, 0.14, 0.045), ((0, 0, 1.63), 0.205, 0.16, 0.05), ((0, 0, 1.73), 0.29, 0.20, 0.06)], S)
    for z in (1.550, 1.598, 1.646):
        p.slab([(-0.060, -0.066, z), (0.060, -0.066, z), (0.070, -0.066, z + 0.034), (-0.070, -0.066, z + 0.034)], (0, -1, 0), 0.030, S, 0.006)
    p.loft([((0, 0.005, 1.68), 0.26, 0.21, 0.06), ((0, 0, 1.79), 0.40, 0.29, 0.08), ((0, 0, 1.94), 0.52, 0.31, 0.09),
            ((0, 0.01, 2.055), 0.48, 0.28, 0.08), ((0, 0.02, 2.11), 0.31, 0.20, 0.06)], S)
    for s in (1, -1):
        # The bike's fairing as a chest: two blades that meet in a long point, with a lime V along the seam
        p.slab(mirror(s, [(0.003, -0.148, 2.010), (0.085, -0.140, 2.085), (0.200, -0.120, 2.080), (0.252, -0.115, 2.000), (0.235, -0.125, 1.925), (0.120, -0.135, 1.870), (0.003, -0.150, 1.800)]), (s * 0.14, -1, 0.10), 0.080, O, 0.018)
        p.slab(mirror(s, [(0.004, -0.232, 1.862), (0.004, -0.236, 1.905), (0.150, -0.214, 1.985), (0.222, -0.198, 2.038), (0.234, -0.196, 2.000), (0.165, -0.212, 1.942)]), (s * 0.14, -1, 0.08), 0.022, R, 0.005)
        p.slab(mirror(s, [(0.004, -0.222, 2.060), (0.030, -0.220, 2.076), (0.030, -0.226, 1.968), (0.004, -0.229, 1.950)]), (s * 0.14, -1, 0.10), 0.014, S, 0.004)
        # Lower rib blades and a lime-edged side intake
        p.slab(mirror(s, [(0.003, -0.140, 1.805), (0.112, -0.132, 1.868), (0.092, -0.118, 1.760), (0.003, -0.112, 1.680)]), (s * 0.14, -1, -0.10), 0.078, O, 0.016)
        p.slab(mirror(s, [(0.126, -0.128, 1.868), (0.236, -0.118, 1.918), (0.204, -0.105, 1.795), (0.104, -0.110, 1.752)]), (s * 0.14, -1, 0), 0.050, O, 0.012)
        p.slab(mirror(s, [(0.140, -0.172, 1.858), (0.220, -0.158, 1.892), (0.210, -0.158, 1.862), (0.132, -0.172, 1.830)]), (s * 0.14, -1, 0), 0.016, R, 0.004)
        # Collar wedges
        p.slab(mirror(s, [(0.070, -0.120, 2.090), (0.150, -0.095, 2.090), (0.155, 0.10, 2.090), (0.080, 0.12, 2.090)]), (s * 0.30, 0, 1), 0.050, O)
        p.slab(mirror(s, [(0.218, -0.07, 1.91), (0.218, 0.07, 1.91), (0.178, 0.055, 1.785), (0.178, -0.055, 1.785)]), (s, 0, -0.3), 0.030, S)
        # Back plates with lime rails, as on the back view
        p.slab(mirror(s, [(0.118, 0.125, 2.075), (0.225, 0.115, 2.050), (0.240, 0.125, 1.920), (0.150, 0.120, 1.775), (0.110, 0.120, 1.775)]), (s * 0.1, 1, 0), 0.050, O, 0.012)
        p.slab(mirror(s, [(0.122, 0.235, 2.065), (0.148, 0.222, 2.060), (0.156, 0.222, 1.950), (0.130, 0.235, 1.930)]), (s * 0.4, 1, 0), 0.014, R, 0.004)
        p.slab(mirror(s, [(0.170, 0.166, 1.850), (0.205, 0.162, 1.890), (0.198, 0.162, 1.855), (0.168, 0.164, 1.810)]), (s * 0.1, 1, 0), 0.016, R, 0.004)
        chip(p, mirror(s, [(0.150, -0.206, 2.058), (0.186, -0.200, 2.052), (0.170, -0.204, 2.034)]), (s * 0.14, -1, 0.10), X)
    # Spine: the bike's tail, seat hump downwards
    p.loft([((0, 0.120, 1.62), 0.10, 0.08, 0.02), ((0, 0.175, 1.74), 0.19, 0.13, 0.03), ((0, 0.190, 2.02), 0.24, 0.15, 0.035), ((0, 0.150, 2.11), 0.18, 0.10, 0.02)], S)
    p.slab([(-0.060, 0.255, 2.080), (0.060, 0.255, 2.080), (0.078, 0.262, 1.990), (0.055, 0.252, 1.850), (-0.055, 0.252, 1.850), (-0.078, 0.262, 1.990)], (0, 1, 0), 0.034, O, 0.012)
    p.slab([(-0.050, 0.235, 1.835), (0.050, 0.235, 1.835), (0.040, 0.225, 1.710), (0, 0.215, 1.660), (-0.040, 0.225, 1.710)], (0, 1, -0.10), 0.040, O, 0.012)
    p.slab([(-0.030, 0.272, 1.812), (0.030, 0.272, 1.812), (0.024, 0.270, 1.782), (-0.024, 0.270, 1.782)], (0, 1, -0.10), 0.016, E, 0.004)
    p.tube((0, 0.015, 2.08), (0, 0.005, 2.20), [0.062, 0.053, 0.055], 10, S)


def build_head(p):
    """Racing helmet: peaked brow, swept crest, lime V visor and long rear-swept fins."""
    p.loft([((0, 0.025, 2.180), 0.115, 0.14, 0.035), ((0, 0.010, 2.24), 0.178, 0.21, 0.05), ((0, 0.005, 2.325), 0.200, 0.250, 0.065),
            ((0, 0.020, 2.395), 0.168, 0.225, 0.065), ((0, 0.035, 2.436), 0.085, 0.135, 0.035)], O, paint={(1, 0): S, (0, 0): S, (1, 1): S, (1, 7): S})
    # Crest runs from a beak over the visor to a raised tail
    p.loft([((0, -0.158, 2.330), 0.020, 0.030, 0.006), ((0, -0.110, 2.398), 0.050, 0.058, 0.012), ((0, 0.010, 2.448), 0.050, 0.052, 0.012), ((0, 0.120, 2.412), 0.036, 0.046, 0.010), ((0, 0.185, 2.398), 0.014, 0.018, 0.005)], O, "y")
    p.loft([((0, -0.082, 2.230), 0.165, 0.10, 0.04), ((0, -0.088, 2.320), 0.190, 0.11, 0.045)], S)
    for s in (1, -1):
        # Deep V visor
        p.slab(mirror(s, [(0.000, -0.140, 2.232), (0.036, -0.136, 2.262), (0.104, -0.082, 2.300), (0.110, -0.076, 2.336), (0.050, -0.132, 2.308), (0.000, -0.142, 2.276)]), (s * 0.28, -1, 0), 0.018, E, 0.004)
        # Brow plates
        p.slab(mirror(s, [(0, -0.134, 2.284), (0.052, -0.124, 2.316), (0.116, -0.064, 2.342), (0.106, -0.044, 2.388), (0.048, -0.086, 2.402), (0, -0.108, 2.392)]), (s * 0.14, -1, 0.28), 0.034, O, 0.011)
        # Pointed face mask
        p.slab(mirror(s, [(0.002, -0.132, 2.236), (0.040, -0.120, 2.252), (0.072, -0.080, 2.250), (0.050, -0.074, 2.170), (0.002, -0.112, 2.140)]), (s * 0.35, -1, -0.12), 0.036, O, 0.010)
        p.slab(mirror(s, [(0.004, -0.162, 2.208), (0.030, -0.152, 2.222), (0.026, -0.148, 2.202), (0.004, -0.156, 2.184)]), (s * 0.35, -1, -0.12), 0.012, S, 0.003)
        # Jaw guards, lime edge below
        p.slab(mirror(s, [(0.084, -0.108, 2.274), (0.098, 0.00, 2.296), (0.096, 0.055, 2.250), (0.080, -0.010, 2.155), (0.058, -0.112, 2.166)]), (s, -0.1, 0), 0.032, O)
        p.slab(mirror(s, [(0.110, -0.090, 2.206), (0.116, -0.008, 2.204), (0.112, -0.012, 2.178), (0.104, -0.088, 2.184)]), (s, -0.1, 0), 0.014, R, 0.003)
        p.tube((s * 0.092, 0.03, 2.300), (s * 0.142, 0.03, 2.300), [0.050, 0.050, 0.036], 12, S, stops=[0, 0.7, 1], paint={"end": G})
        fin(p, s, ring(0.122, 0.030, 2.325, 0.024, 0.070), ring(0.128, 0.070, 2.420, 0.018, 0.048), ring(0.136, 0.135, 2.550, 0.005, 0.010), O)
    p.loft([((0, 0.09, 2.21), 0.11, 0.06, 0.018), ((0, 0.118, 2.30), 0.12, 0.055, 0.018), ((0, 0.09, 2.37), 0.08, 0.06, 0.018)], S)


def build_arm(p, s):
    x, _, z = lean.SHOULDER
    p.tube((s * 0.25, 0.01, z), (s * (x + 0.06), 0.01, z), [0.058, 0.07, 0.07, 0.05], 10, S)
    # Pointed shoulder armour: the outer top corner sweeps up and out
    p.loft([((s * 0.300, 0.01, 2.055), 0.16, 0.18, 0.03), ((s * 0.340, 0.01, 2.065), 0.22, 0.24, 0.04), ((s * 0.470, 0.01, 2.080), 0.25, 0.27, 0.045), ((s * 0.545, 0.01, 2.070), 0.20, 0.24, 0.04)], S, "x")
    face = [(0.312, 2.165), (0.470, 2.192), (0.596, 2.262), (0.588, 2.080), (0.552, 1.965), (0.500, 1.915), (0.405, 1.965), (0.322, 2.060)]
    for f in (1, -1):
        y = 0.01 + f * 0.092
        p.slab(mirror(s, [(a, y, b) for a, b in face]), (0, f, 0), 0.044, O, 0.014)
        # Lime slash across each face
        y = 0.01 + f * 0.132
        p.slab(mirror(s, [(0.352, y, 2.052), (0.398, y, 1.992), (0.552, y, 2.160), (0.566, y, 2.216), (0.512, y, 2.186)]), (0, f, 0), 0.014, R, 0.004)
    # Roof and outer plates close the wedge
    p.slab(mirror(s, [(0.318, -0.122, 2.138), (0.318, 0.142, 2.138), (0.606, 0.142, 2.237), (0.606, -0.122, 2.237)]), (-s * 0.34, 0, 1), 0.034, O, 0.010)
    p.slab(mirror(s, [(0.562, -0.122, 2.236), (0.562, 0.142, 2.236), (0.556, 0.142, 2.080), (0.524, 0.100, 1.945), (0.524, -0.080, 1.945), (0.556, -0.122, 2.080)]), (s, 0, -0.1), 0.042, O, 0.014)
    p.loft([((s * 0.392, 0.01, 1.97), 0.10, 0.11, 0.03), ((s * 0.442, 0.01, 1.75), 0.09, 0.10, 0.03), ((s * 0.476, 0.01, 1.59), 0.08, 0.09, 0.025)], S)
    p.loft([((s * 0.420, 0.01, 1.880), 0.100, 0.12, 0.03), ((s * 0.432, 0.01, 1.835), 0.124, 0.142, 0.04), ((s * 0.450, 0.01, 1.735), 0.120, 0.136, 0.04), ((s * 0.460, 0.01, 1.690), 0.095, 0.11, 0.03)], O)
    chip(p, mirror(s, [(0.420, -0.126, 2.152), (0.466, -0.126, 2.166), (0.450, -0.126, 2.138)]), (0, -1, 0), X)


def build_shin(p, s):
    kx, ky, kz = lean.KNEE
    p.tube((s * (kx - 0.075), ky, kz), (s * (kx + 0.075), ky, kz), [0.046, 0.062, 0.062, 0.046], 12, S, paint={"start": G, "end": G})
    x = s * kx
    # Tall pointed knee guard flowing into a long greave
    p.slab([(x - 0.060, -0.066, 0.800), (x - 0.034, -0.052, 0.930), (x + 0.034, -0.052, 0.930), (x + 0.060, -0.066, 0.800), (x + 0.048, -0.086, 0.680), (x - 0.048, -0.086, 0.680)], (0, -1, 0.12), 0.052, O, 0.016)
    p.loft([((s * 0.197, -0.005, 0.80), 0.085, 0.09, 0.025), ((s * 0.210, 0.02, 0.50), 0.11, 0.13, 0.03), ((s * 0.224, 0.025, 0.13), 0.08, 0.085, 0.025)], S)
    p.loft([((s * 0.199, -0.006, 0.755), 0.115, 0.130, 0.035), ((s * 0.203, -0.002, 0.700), 0.155, 0.190, 0.045), ((s * 0.209, 0.012, 0.555), 0.165, 0.230, 0.05),
            ((s * 0.217, 0.010, 0.340), 0.150, 0.195, 0.045), ((s * 0.222, 0.006, 0.225), 0.180, 0.225, 0.05), ((s * 0.224, 0.006, 0.190), 0.150, 0.185, 0.04)], O,
           paint={(b, 4): S for b in range(5)})
    p.slab([(s * 0.206 - 0.034, -0.090, 0.680), (s * 0.206 + 0.034, -0.090, 0.680), (s * 0.219 + 0.030, -0.088, 0.330), (s * 0.219, -0.088, 0.270), (s * 0.219 - 0.030, -0.088, 0.330)], (0, -1, 0), 0.032, O, 0.012)
    # Lime line down the outer front corner
    p.slab(mirror(s, [(0.248, -0.082, 0.700), (0.276, -0.060, 0.690), (0.286, -0.064, 0.480), (0.270, -0.078, 0.300), (0.258, -0.084, 0.480)]), (s * 0.8, -1, 0), 0.018, R, 0.005)
    # Calf housing and the stub axle that carries the wheel
    wx, wy, wz = CALF_WHEEL
    p.loft([((s * 0.218, 0.130, 0.690), 0.10, 0.05, 0.015), ((s * 0.222, 0.140, 0.600), 0.135, 0.10, 0.03), ((s * 0.224, 0.140, 0.370), 0.130, 0.095, 0.03), ((s * 0.224, 0.120, 0.290), 0.09, 0.05, 0.015)], S)
    p.tube((s * 0.245, wy, wz), (s * (wx - 0.030), wy, wz), [0.066, 0.056], 10, G)
    p.tube((s * 0.290, 0.02, 0.215), (s * 0.325, 0.02, 0.215), [0.050, 0.050, 0.038], 10, S, stops=[0, 0.65, 1], paint={"end": G})
    chip(p, mirror(s, [(0.226, -0.121, 0.540), (0.240, -0.121, 0.520), (0.228, -0.121, 0.470)]), (0, -1, 0), X)
    chip(p, mirror(s, [(0.190, -0.121, 0.400), (0.208, -0.121, 0.384), (0.194, -0.121, 0.360)]), (0, -1, 0), X)


def build_foot(p, s):
    ax, ay, az = lean.ANKLE
    p.tube((s * (ax - 0.080), ay, az), (s * (ax + 0.080), ay, az), [0.040, 0.054, 0.054, 0.040], 10, S)
    x = s * (ax + 0.004)
    p.loft([((x, 0.160, 0.030), 0.130, 0.060, 0.012), ((x, 0.115, 0.030), 0.175, 0.060, 0.012), ((x, -0.155, 0.030), 0.200, 0.060, 0.012), ((x, -0.285, 0.027), 0.140, 0.054, 0.012), ((x, -0.325, 0.023), 0.080, 0.046, 0.012)], S, "y")
    p.loft([((x, 0.140, 0.095), 0.110, 0.09, 0.025), ((x, 0.095, 0.112), 0.148, 0.13, 0.035), ((x, -0.050, 0.112), 0.160, 0.13, 0.04), ((x, -0.170, 0.080), 0.166, 0.078, 0.025), ((x, -0.262, 0.064), 0.126, 0.050, 0.02), ((x, -0.305, 0.054), 0.070, 0.028, 0.012)], O, "y")
    for f in (1, -1):  # lime toe flashes
        p.slab([(x + f * 0.010, -0.085, 0.156), (x + f * 0.050, -0.075, 0.150), (x + f * 0.046, -0.235, 0.088), (x + f * 0.018, -0.262, 0.080)], (0, -0.36, 1), 0.012, R, 0.004)
    p.slab([(x + s * 0.076, -0.13, 0.070), (x + s * 0.076, 0.090, 0.070), (x + s * 0.068, 0.060, 0.150), (x + s * 0.068, -0.040, 0.150)], (s, 0, 0.1), 0.022, O, 0.008)


def build_smg(p, to_hand):
    """Twin Shredder SMG, the same in each hand. Modelled aiming along -Y, then turned to follow the hanging forearm."""
    p.matrix = to_hand
    p.loft([((0, 0.026, -0.085), 0.036, 0.052, 0.010), ((0, 0.0, 0.050), 0.036, 0.058, 0.010)], S)
    z = 0.108
    p.loft([((0, 0.150, z), 0.056, 0.090, 0.014), ((0, 0.125, z), 0.078, 0.122, 0.018), ((0, -0.250, z), 0.078, 0.122, 0.018), ((0, -0.285, z - 0.006), 0.056, 0.084, 0.014)], G, "y")
    p.loft([((0, 0.105, z + 0.072), 0.036, 0.030, 0.008), ((0, -0.215, z + 0.072), 0.036, 0.030, 0.008)], S, "y")
    for y in (0.085, -0.195):  # iron sights
        p.block((0, y, z + 0.100), (0.016, 0.026, 0.036), S, 0)
    p.loft([((0, -0.105, z - 0.082), 0.050, 0.060, 0.010), ((0, -0.225, z - 0.082), 0.050, 0.060, 0.010)], S, "y")
    muzzle(p, (0, -0.270, z), (0, -0.400, z), 0.022, S, T, 10, radii=[1.0, 1.0, 1.55, 1.55], stops=[0, 0.34, 0.40, 1.0])
    for s in (1, -1):
        p.slab(mirror(s, [(0.037, 0.085, z + 0.030), (0.037, 0.040, z - 0.018), (0.037, -0.110, z - 0.018), (0.037, -0.150, z + 0.018), (0.037, -0.215, z + 0.018), (0.037, -0.230, z + 0.036)]), (s, 0, 0), 0.010, R, 0.003)
    p.matrix = Matrix.Identity(4)


def build_magazine(p, to_hand):
    p.matrix = to_hand
    p.loft([((0, -0.165, 0.030), 0.034, 0.056, 0.008), ((0, -0.160, -0.170), 0.034, 0.056, 0.008)], S)
    p.loft([((0, -0.160, -0.165), 0.044, 0.068, 0.008), ((0, -0.160, -0.192), 0.044, 0.068, 0.008)], G)
    p.matrix = Matrix.Identity(4)


# ---------------------------------------------------------------- shared wheel

def bike_wheel(p, centre, r, width, sides, discs=(1, -1)):
    """Round-profile tyre on an open rim with a lime edge, five twin spokes, and brake discs on the sides in discs."""
    h = width / 2
    profile = [(-h * 0.86, 0.74 * r), (-h, 0.85 * r), (-h * 0.66, 0.96 * r), (0, r), (h * 0.66, 0.96 * r), (h, 0.85 * r), (h * 0.86, 0.74 * r), (h * 0.74, 0.70 * r), (h * 0.50, 0.64 * r), (-h * 0.50, 0.64 * r), (-h * 0.74, 0.70 * r)]
    lathe(p, centre, 1, profile, sides, [T] * 6 + [R, S, S, S, R], closed=True)
    cx, cy, cz = centre
    for k in range(5):
        for side in (1, -1):
            a = 2 * math.pi * k / 5

            def polar(radius, angle, x):
                return Vector((cx + x, cy + radius * math.sin(a + angle), cz + radius * math.cos(a + angle)))
            inner, outer = side * 0.34, side * 0.21
            ring_points = []
            for radius, angle, wide, deep in ((0.16 * r, inner, 0.13, 0.42), (0.67 * r, outer, 0.062, 0.34)):
                ring_points += [polar(radius, angle - side * wide, -h * deep), polar(radius, angle + side * wide, -h * deep), polar(radius, angle + side * wide, h * deep), polar(radius, angle - side * wide, h * deep)]
            p.add(ring_points, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], S)
    lathe(p, centre, 1, [(-h * 1.02, 0.09 * r), (-h * 0.72, 0.20 * r), (h * 0.72, 0.20 * r), (h * 1.02, 0.09 * r)], 10, [G] * 5)
    for s in discs:
        lathe(p, centre, s, [(h * 0.50, 0.40 * r), (h * 0.60, 0.40 * r)], 14, [X, X, X])


# ---------------------------------------------------------------- sport motorcycle

def on_axis(z):
    """Point on the steering axis at height z."""
    return Vector((0, FRONT_AXLE[0] + math.tan(RAKE) * (z - FRONT_AXLE[1]), z))


def build_bike(root, materials, collection):
    body = Part("Body", (0, 0, 0), root)
    build_bike_body(body)
    bars = Part("Handlebars", on_axis(1.36), root)
    build_handlebars(bars)
    fork = Part("FrontFork", on_axis(1.20), bars)
    build_fork(fork)
    front = Part("Wheel_F", (0, *FRONT_AXLE), fork)
    bike_wheel(front, front.origin, WHEEL_RADIUS, FRONT_TYRE, 24)
    swing = Part("SwingArm", (0, *SWING_PIVOT), root)
    build_swing_arm(swing)
    rear = Part("Wheel_R", (0, *REAR_AXLE), swing)
    bike_wheel(rear, rear.origin, WHEEL_RADIUS, REAR_TYRE, 24)
    parts = [body, bars, fork, front, swing, rear]
    for s, tag in ((1, "L"), (-1, "R")):
        gun = Part("MicroBlaster_" + tag, (s * 0.235, -1.06, 1.000), root)
        x, y, z = gun.origin
        gun.loft([((x, y + 0.13, z), 0.070, 0.080, 0.018), ((x, y + 0.09, z), 0.100, 0.110, 0.022), ((x, y - 0.10, z), 0.100, 0.110, 0.022), ((x, y - 0.14, z), 0.074, 0.082, 0.018)], G, "y")
        for dz in (0.024, -0.024):
            muzzle(gun, (x, y - 0.12, z + dz), (x, y - 0.30, z + dz), 0.021, S, T, 8)
        pipe = Part("Exhaust_" + tag, (s * 0.215, 0.50, 0.760), root)
        build_exhaust(pipe, s)
        parts += [gun, pipe]
    kit.stand_on_ground(parts)
    for part in parts:
        part.finish(materials, collection)


def build_bike_body(p):
    # Nose cowl
    p.loft([((0, -1.340, 1.085), 0.07, 0.07, 0.02), ((0, -1.240, 1.110), 0.32, 0.20, 0.07), ((0, -1.060, 1.190), 0.52, 0.36, 0.11), ((0, -0.860, 1.245), 0.60, 0.42, 0.13), ((0, -0.700, 1.255), 0.55, 0.38, 0.12)], O, "y", paint={(k, 0): S for k in range(4)})
    p.slab([(-0.030, -1.315, 1.135), (0.030, -1.315, 1.135), (0.050, -1.110, 1.345), (-0.050, -1.110, 1.345)], (0, -0.7, 1), 0.030, S, 0.008)
    # Bubble windscreen in a dark rim
    rows = [[(0.235, -0.860, 1.400), (0.165, -1.020, 1.360), (0, -1.120, 1.330)], [(0.205, -0.740, 1.545), (0.140, -0.890, 1.555), (0, -0.975, 1.550)], [(0.130, -0.640, 1.665), (0.085, -0.740, 1.705), (0, -0.790, 1.715)]]
    panel(p, [row + [(-x, y, z) for x, y, z in row[-2::-1]] for row in rows], (0, 0.018, -0.016), L)
    # Tank, with a filler cap
    p.loft([((0, -0.520, 1.340), 0.26, 0.20, 0.06), ((0, -0.400, 1.370), 0.46, 0.32, 0.11), ((0, -0.150, 1.360), 0.52, 0.36, 0.13), ((0, 0.100, 1.280), 0.42, 0.30, 0.11), ((0, 0.280, 1.190), 0.24, 0.18, 0.06)], O, "y")
    p.loft([((0, -0.560, 1.090), 0.26, 0.40, 0.05), ((0, -0.100, 1.060), 0.33, 0.40, 0.06), ((0, 0.300, 0.990), 0.26, 0.30, 0.05)], S, "y")  # airbox
    p.tube((0, -0.270, 1.530), (0, -0.270, 1.556), [0.062, 0.050], 12, S)
    # Rider seat, then the tail with a pillion pad
    p.loft([((0, 0.200, 1.190), 0.20, 0.10, 0.03), ((0, 0.330, 1.170), 0.30, 0.13, 0.04), ((0, 0.640, 1.190), 0.36, 0.13, 0.04), ((0, 0.780, 1.275), 0.30, 0.10, 0.03)], T, "y")
    p.loft([((0, 0.300, 1.090), 0.18, 0.12, 0.03), ((0, 0.700, 1.170), 0.30, 0.17, 0.05), ((0, 0.950, 1.290), 0.33, 0.17, 0.06), ((0, 1.240, 1.410), 0.22, 0.12, 0.04), ((0, 1.420, 1.480), 0.10, 0.05, 0.015)], O, "y")
    p.slab([(-0.095, 0.800, 1.305), (0.095, 0.800, 1.305), (0.080, 1.140, 1.445), (-0.080, 1.140, 1.445)], (0, -0.40, 1), 0.045, T, 0.014)
    p.slab([(-0.060, 1.370, 1.470), (0.060, 1.370, 1.470), (0.075, 1.345, 1.415), (-0.075, 1.345, 1.415)], (0, 1, -0.25), 0.055, Q, 0.008)
    # Engine, radiator and belly
    p.loft([((0, -0.520, 0.720), 0.34, 0.46, 0.05), ((0, -0.420, 0.680), 0.40, 0.58, 0.06), ((0, 0.240, 0.660), 0.38, 0.56, 0.06), ((0, 0.400, 0.680), 0.26, 0.40, 0.05)], G, "y", paint={"start": T})
    p.loft([((0, -0.620, 0.330), 0.20, 0.14, 0.04), ((0, -0.480, 0.300), 0.34, 0.20, 0.05), ((0, 0.240, 0.290), 0.34, 0.18, 0.05), ((0, 0.430, 0.320), 0.22, 0.12, 0.04)], O, "y")
    for k in range(4):
        p.slab([(-0.15, -0.525, 0.580 + 0.085 * k), (0.15, -0.525, 0.580 + 0.085 * k), (0.15, -0.525, 0.615 + 0.085 * k), (-0.15, -0.525, 0.615 + 0.085 * k)], (0, -1, 0), 0.016, S, 0.004)
    for s in (1, -1):
        # Headlights under a lime brow
        p.slab(mirror(s, [(0.045, -1.275, 1.112), (0.170, -1.180, 1.178), (0.225, -1.100, 1.190), (0.205, -1.125, 1.100), (0.070, -1.275, 1.088)]), (s * 0.60, -1, 0), 0.066, H, 0.010)
        p.slab(mirror(s, [(0.045, -1.262, 1.158), (0.165, -1.150, 1.245), (0.245, -0.960, 1.330), (0.235, -0.930, 1.370), (0.110, -1.110, 1.305), (0.045, -1.225, 1.195)]), (s * 0.60, -0.8, 0.8), 0.030, R, 0.008)
        # Twin-spar frame
        p.slab(mirror(s, [(0.185, -0.560, 1.220), (0.185, -0.420, 1.250), (0.185, 0.430, 0.800), (0.185, 0.430, 0.600), (0.185, 0.270, 0.640), (0.185, 0.060, 0.880)]), (s, 0, 0), 0.045, S, 0.014)
        # Side fairing: cheek panel, lime blade, lower panel
        p.slab(mirror(s, [(0.240, -1.120, 1.130), (0.262, -0.700, 1.330), (0.240, -0.300, 1.180), (0.225, -0.160, 1.050), (0.225, -0.520, 0.940), (0.235, -0.880, 1.000)]), (s, 0, 0.05), 0.050, O, 0.018)
        p.slab(mirror(s, [(0.296, -0.960, 1.215), (0.302, -0.680, 1.285), (0.267, -0.420, 0.900), (0.234, -0.020, 0.540), (0.236, -0.190, 0.560), (0.260, -0.560, 0.820)]), (s, 0, 0.05), 0.030, R, 0.008)
        p.slab(mirror(s, [(0.225, -0.860, 0.985), (0.235, -0.600, 0.930), (0.205, -0.220, 0.545), (0.190, 0.400, 0.440), (0.155, 0.440, 0.250), (0.150, -0.500, 0.210), (0.165, -0.690, 0.400), (0.200, -0.740, 0.720)]), (s, 0, -0.12), 0.050, O, 0.018)
        p.slab(mirror(s, [(0.222, -0.350, 0.420), (0.242, 0.000, 0.430), (0.240, 0.140, 0.420), (0.216, -0.160, 0.330)]), (s, 0, -0.12), 0.020, R, 0.006)
        # Clutch cover and a smaller cover behind
        p.tube((s * 0.185, 0.030, 0.680), (s * 0.255, 0.030, 0.680), [0.135, 0.135, 0.110], 14, S, stops=[0, 0.6, 1], paint={"end": G})
        p.tube((s * 0.180, 0.265, 0.560), (s * 0.235, 0.265, 0.560), [0.085, 0.085, 0.065], 12, S, stops=[0, 0.6, 1])
        # Lime flashes on tank and tail
        p.slab(mirror(s, [(0.240, -0.330, 1.450), (0.255, -0.100, 1.420), (0.222, 0.090, 1.280), (0.240, -0.120, 1.370)]), (s, 0, 0.35), 0.020, R, 0.006)
        p.slab(mirror(s, [(0.150, 0.820, 1.260), (0.158, 0.980, 1.345), (0.105, 1.290, 1.452), (0.120, 1.220, 1.390)]), (s, 0.1, 0.1), 0.024, R, 0.006)
        # Seat rails, foot pegs and mirrors
        p.tube((s * 0.130, 0.300, 0.900), (s * 0.110, 0.860, 1.200), [0.026, 0.026], 8, S)
        p.tube((s * 0.190, 0.400, 0.600), (s * 0.380, 0.420, 0.600), [0.024, 0.024], 8, S)
        p.slab(mirror(s, [(0.185, 0.290, 0.700), (0.185, 0.460, 0.700), (0.185, 0.500, 0.540), (0.185, 0.360, 0.540)]), (s, 0, 0), 0.030, G, 0.008)
        p.tube((s * 0.215, -0.930, 1.390), (s * 0.315, -0.840, 1.540), [0.020, 0.016], 6, S)
        p.loft([((s * 0.285, -0.840, 1.545), 0.05, 0.07, 0.012), ((s * 0.330, -0.835, 1.565), 0.07, 0.10, 0.018), ((s * 0.420, -0.810, 1.585), 0.05, 0.07, 0.012)], O, "x")


def build_handlebars(p):
    x, y, z = p.origin
    p.loft([((0, y + 0.010, z - 0.050), 0.36, 0.13, 0.03), ((0, y + 0.022, z), 0.36, 0.13, 0.03)], S)
    for s in (1, -1):
        p.tube((s * 0.150, y + 0.02, z + 0.005), (s * 0.245, y - 0.005, z + 0.060), [0.028, 0.026], 8, S)
        p.tube((s * 0.235, y - 0.010, z + 0.062), (s * 0.500, y + 0.100, z + 0.030), [0.020, 0.020, 0.032, 0.032], 8, S, stops=[0, 0.36, 0.40, 1], paint={2: T, "end": R})
        p.loft([((s * 0.270, y - 0.045, z + 0.070), 0.050, 0.020, 0.006), ((s * 0.480, y + 0.020, z + 0.045), 0.024, 0.014, 0.004)], G, "x")


def build_fork(p):
    along = Vector((0, math.sin(RAKE), math.cos(RAKE)))
    axle = Vector((0, *FRONT_AXLE))
    clamp = p.origin
    p.loft([((0, clamp.y + 0.008, clamp.z - 0.030), 0.40, 0.13, 0.03), ((0, clamp.y - 0.008, clamp.z + 0.025), 0.40, 0.13, 0.03)], S)
    for s in (1, -1):
        side = Vector((s * 0.165, 0, 0))
        p.tube(axle + side - along * 0.05, axle + side + along * 1.06, [0.040, 0.046, 0.046, 0.034, 0.034], 8, S, stops=[0, 0.04, 0.40, 0.42, 1], paint={3: F})
        p.slab([axle + Vector((s * 0.128, b, c)) for b, c in ((0.05, 0.13), (0.15, 0.10), (0.17, -0.02), (0.08, -0.02))], (s, 0, 0), 0.055, F, 0.010)  # brake caliper
        p.slab([axle + Vector((s * 0.150, 0.440 * math.sin(a), 0.440 * math.cos(a))) for a in (-0.10, 0.50)] + [axle + side * 0.9 + along * 0.30], (s, 0, 0), 0.020, S, 0.005)
    p.tube(axle - Vector((0.20, 0, 0)), axle + Vector((0.20, 0, 0)), [0.030, 0.030], 8, G)
    # Mudguard hugging the tyre
    grid = []
    for angle in (-62, -36, -10, 16, 42, 66):
        a = math.radians(angle)
        row = []
        for x, r in ((0.150, 0.385), (0.135, 0.455), (0.060, 0.482), (-0.060, 0.482), (-0.135, 0.455), (-0.150, 0.385)):
            if angle in (-62, 66):
                x *= 0.72
            row.append(axle + Vector((x, r * math.sin(a), r * math.cos(a))))
        grid.append(row)
    solid_strip(p, grid, axle, 0.014, O)
    p.slab([axle + Vector((x, 0.483 * math.sin(a), 0.483 * math.cos(a))) for x, a in ((-0.040, -0.62), (0.040, -0.62), (0.026, -0.18), (-0.026, -0.18))], (0, -0.39, 0.92), 0.012, R, 0.003)


def solid_strip(p, grid, centre, thick, mat):
    """Curved sheet thickened away from the wheel centre in the wheel's plane."""
    rows, columns = len(grid), len(grid[0])
    front = [q for row in grid for q in row]
    back = []
    for q in front:
        d = q - centre
        d.x = 0
        back.append(q + d.normalized() * thick)
    base = rows * columns
    faces = []
    for i in range(rows - 1):
        for j in range(columns - 1):
            a = i * columns + j
            faces += [tuple(start + k for k in (a, a + 1, a + columns + 1, a + columns)) for start in (0, base)]
    rim = list(range(columns)) + [i * columns + columns - 1 for i in range(1, rows)]
    rim += [(rows - 1) * columns + j for j in range(columns - 2, -1, -1)] + [i * columns for i in range(rows - 2, 0, -1)]
    faces += [(a, b, b + base, a + base) for a, b in zip(rim, rim[1:] + rim[:1])]
    p.add(front + back, faces, mat)


def build_swing_arm(p):
    y, z = SWING_PIVOT
    ry, rz = REAR_AXLE
    p.tube((-0.235, y, z), (0.235, y, z), [0.060, 0.060], 10, G)
    p.loft([((0, y + 0.03, z), 0.44, 0.13, 0.03), ((0, y + 0.18, z - 0.02), 0.44, 0.13, 0.03)], S, "y")
    for s in (1, -1):
        p.slab(mirror(s, [(0.178, y + 0.06, z + 0.075), (0.178, y + 0.42, z + 0.010), (0.178, ry + 0.09, rz + 0.050), (0.178, ry + 0.09, rz - 0.050), (0.178, ry - 0.12, rz - 0.055), (0.178, y + 0.06, z - 0.085)]), (s, 0, 0), 0.050, S, 0.014)
        p.tube((s * 0.215, ry, rz), (s * 0.248, ry, rz), [0.050, 0.040], 10, G)
    p.tube((-0.22, ry, rz), (0.22, ry, rz), [0.030, 0.030], 8, G)
    p.tube((0.06, y + 0.02, z + 0.06), (0.06, y + 0.12, z + 0.40), [0.045, 0.045, 0.026, 0.026], 8, F, stops=[0, 0.62, 0.64, 1], paint={2: G, "end": G})
    # Rear hugger
    centre = Vector((0, ry, rz))
    grid = []
    for angle in (-74, -50, -26):
        a = math.radians(angle)
        grid.append([centre + Vector((x, r * math.sin(a), r * math.cos(a))) for x, r in ((0.160, 0.420), (0.080, 0.465), (-0.080, 0.465), (-0.160, 0.420))])
    solid_strip(p, grid, centre, 0.014, O)


def build_exhaust(p, s):
    """Upswept silencer with a glowing lime tip."""
    a = p.origin
    p.tube((s * 0.160, 0.260, 0.470), a, [0.036, 0.040], 8, G)
    b = Vector((s * 0.265, 1.330, 1.110))
    p.tube(a - (b - a) * 0.03, b, [0.044, 0.066, 0.082, 0.082, 0.072, 0.056, 0.052], 12, G, stops=[0, 0.10, 0.24, 0.84, 1.0, 1.0, 0.94], paint={3: S, 4: S, 5: E, "end": E})
    p.tube(a.lerp(b, 0.30), a.lerp(b, 0.34), [0.088, 0.088], 12, S)


if __name__ == "__main__":
    kit.run("Shredline", COLORS, build_robot, build_bike, ROBOT_POSE, preview_shots("shredline", ROBOT_HEIGHT, "motorcycle", (0, 0, 0.80), 9.4), alt_offset=3.0)
