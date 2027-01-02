"""Build Siphon (support robot + armored tow truck) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_siphon.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
He stands on Kestrel's lean skeleton. The hips and thighs come from build_kestrel.py; the rest is his own.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, mirror  # noqa: E402
import build_kestrel as lean  # noqa: E402
import truck_frame as truck  # noqa: E402
from mech_parts import chip, fin, muzzle, preview_shots, prism, ring  # noqa: E402
from mathutils import Matrix  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). The first four must stay in Kestrel's order. The last five are extra
    "Slate_Purple": ((0.335, 0.285, 0.505), 0),
    "Gunmetal": ((0.385, 0.395, 0.435), 0),
    "Charcoal": ((0.155, 0.16, 0.195), 0),
    "Cyan_Emissive": ((0.00, 0.78, 0.95), 1.0),
    "Coil_Core_Emissive": ((0.45, 0.94, 1.00), 1.0),
    "Rubber": ((0.065, 0.068, 0.080), 0),
    "Glass": ((0.10, 0.15, 0.20), 0),
    "Worn_Metal": ((0.56, 0.58, 0.63), 0),
    "Marker_Orange_Emissive": ((1.00, 0.42, 0.04), 0.8),
}
P, G, S, C, K, T, L, X, A = range(9)

ROBOT_HEIGHT = 4.40  # sole to helmet fin tip

# Robot tow boom, before scaling to ROBOT_HEIGHT. Folded behind the left shoulder: keep it all below the chin (about 2.15)
# so it stays clear of the over-the-shoulder camera
BOOM_ROOT = (0.100, 0.405, 2.035)
BOOM_KNEE = (0.440, 0.500, 2.045)
BOOM_TIP = (0.300, 0.560, 1.860)

# Truck sizes in metres. Y runs from the nose (negative) to the tail
AXLE_ROWS = (-1.58, 0.86, 1.72)
WHEEL_RADIUS, WHEEL_WIDTH, WHEEL_TRACK = 0.42, 0.34, 0.93
WINCH = (0.0, 0.34, 1.720)
TRUCK_BOOM_TIP = (0.0, 2.44, 2.290)

ROBOT_POSE = {
    "Torso": (3, 0, -6), "Head": (0, 0, 8), "Arm_R": (-8, 12, 0), "Forearm_R": (-44, 0, 36), "Arm_L": (8, -13, 0), "Forearm_L": (-30, 0, 6),
    "Leg_L": (7, -10, 0), "Shin_L": (5, 2, 0), "Leg_R": (-12, 9, 0), "Shin_R": (15, -2, 0),
}


# ---------------------------------------------------------------- shared shapes

def coil(p, a, b, radius, turns, sides, cap=S, caps=True):
    """Glowing energy cell from a to b: a stack of cyan ridges with bright edges, and end caps."""
    a, b = Vector(a), Vector(b)
    radii, stops, paint = [], [], {}
    for k in range(turns):  # each turn is one ridge: a wide cyan slope and a thin bright one
        radii += [0.84 * radius, radius]
        stops += [k / turns, (k + 0.68) / turns]
        paint[2 * k] = C
    p.tube(a, b, radii + [0.84 * radius], sides, K, stops=stops + [1.0], paint=paint)
    if caps:
        d = (b - a).normalized() * radius
        for q, out in ((a, -1), (b, 1)):
            p.tube(q - d * 0.10 * out, q + d * 0.62 * out, [1.16 * radius, 1.16 * radius, 0.84 * radius], sides, cap, stops=[0, 0.7, 1])


def tow_hook(p, top, size):
    """Curved hook in the plane across the vehicle, hanging from top. size is its overall drop."""
    x, y, z = top
    p.tube((x, y, z), (x, y, z - 0.30 * size), [0.13 * size, 0.13 * size, 0.09 * size], 8, G)
    r = 0.235 * size
    centre = Vector((x, y, z - 0.30 * size - r - 0.06 * size))
    points, steps = [], 9
    for k in range(steps):
        t = k / (steps - 1)
        a = math.radians(90 - 285 * t)  # from the shank, round the bottom, to an open point
        out = Vector((math.cos(a), 0, math.sin(a)))
        thick = size * (0.065 + 0.030 * math.sin(math.pi * min(1.0, t * 1.25)) - 0.055 * max(0.0, t - 0.75) / 0.25)
        deep = Vector((0, thick * 0.9, 0))
        q = centre + out * r
        points += [q - out * thick - deep, q + out * thick - deep, q + out * thick + deep, q - out * thick + deep]
    faces = [(4 * b + i, 4 * b + (i + 1) % 4, 4 * b + 4 + (i + 1) % 4, 4 * b + 4 + i) for b in range(steps - 1) for i in range(4)]
    last = 4 * (steps - 1)
    p.add(points, faces + [(0, 1, 2, 3), (last, last + 1, last + 2, last + 3)], X)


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
        canister = part("EnergyCanister", (0.172, 0.285, 1.900), torso)
        x, y, _ = canister.origin
        coil(canister, (x, y, 1.770), (x, y, 2.030), 0.070, 5, 10)
        arm = part("Arm", lean.SHOULDER, torso)
        build_arm(arm, s)
        forearm = part("Forearm", lean.ELBOW, arm)
        build_forearm(forearm, s)
        hand = part("Hand", lean.WRIST, forearm)
        grip = kit.build_fist(hand, lean.WRIST, s, 1.10, S, P)
        leg = part("Leg", lean.HIP, pelvis)
        lean.build_thigh(leg, s)
        shin = part("Shin", lean.KNEE, leg)
        build_shin(shin, s)
        foot = part("Foot", lean.ANKLE, shin)
        build_foot(foot, s)
        if s < 0:
            rifle = Part("LeechBeamEmitter", grip, hand)
            build_rifle(rifle, grip)
            parts.append(rifle)
        else:
            launcher = Part("StaticDisruptor", (0.628, -0.010, 1.330), forearm)
            build_disruptor(launcher)
            parts.append(launcher)
    drone = Part("RepairDrone", (0, 0.400, 1.650), torso)
    build_drone(drone)
    boom = Part("TowBoom", BOOM_ROOT, torso)
    build_robot_boom(boom)
    cell = Part("HookCoil", BOOM_TIP, boom)
    x, y, z = cell.origin
    cell.tube((x, y, z + 0.010), (x, y, z - 0.060), [0.024, 0.024], 8, G)
    coil(cell, (x, y, z - 0.105), (x, y, z - 0.295), 0.056, 4, 10)
    hook = Part("TowHook", (x, y, z - 0.325), cell)
    tow_hook(hook, hook.origin, 0.235)
    parts += [drone, boom, cell, hook]
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_torso(p):
    p.loft([((0, 0, 1.49), 0.22, 0.16, 0.05), ((0, 0, 1.55), 0.20, 0.145, 0.045), ((0, 0, 1.63), 0.22, 0.16, 0.05), ((0, 0, 1.73), 0.30, 0.20, 0.06)], S)
    for z in (1.550, 1.598, 1.646):
        p.slab([(-0.064, -0.068, z), (0.064, -0.068, z), (0.074, -0.068, z + 0.034), (-0.074, -0.068, z + 0.034)], (0, -1, 0), 0.030, S, 0.006)
    p.loft([((0, 0.005, 1.68), 0.28, 0.21, 0.06), ((0, 0, 1.79), 0.44, 0.29, 0.08), ((0, 0, 1.94), 0.55, 0.32, 0.09),
            ((0, 0.01, 2.055), 0.51, 0.28, 0.08), ((0, 0.02, 2.11), 0.32, 0.20, 0.06)], S)
    # Cab-front chest: one wide flat plate with glowing headlight slits under it
    p.slab([(-0.115, -0.130, 2.092), (0.115, -0.130, 2.092), (0.238, -0.118, 2.050), (0.262, -0.122, 1.968), (0.130, -0.140, 1.905), (-0.130, -0.140, 1.905), (-0.262, -0.122, 1.968), (-0.238, -0.118, 2.050)], (0, -1, 0.08), 0.086, P, 0.020)
    p.slab([(-0.125, -0.138, 1.906), (0.125, -0.138, 1.906), (0.095, -0.118, 1.790), (0, -0.110, 1.690), (-0.095, -0.118, 1.790)], (0, -1, -0.12), 0.092, P, 0.018)
    p.slab([(-0.100, -0.212, 2.064), (0.100, -0.212, 2.064), (0.084, -0.217, 2.010), (-0.084, -0.217, 2.010)], (0, -1, 0.08), 0.014, G, 0.005)
    for s in (1, -1):
        p.slab(mirror(s, [(0.134, -0.132, 1.902), (0.262, -0.112, 1.958), (0.226, -0.104, 1.806), (0.108, -0.114, 1.764)]), (s * 0.14, -1, 0), 0.062, P, 0.014)
        p.slab(mirror(s, [(0.144, -0.190, 1.874), (0.244, -0.168, 1.920), (0.238, -0.168, 1.888), (0.138, -0.190, 1.838)]), (s * 0.14, -1, 0), 0.018, C, 0.004)
        p.slab(mirror(s, [(0.072, -0.120, 2.090), (0.155, -0.095, 2.090), (0.160, 0.10, 2.090), (0.082, 0.12, 2.090)]), (s * 0.30, 0, 1), 0.050, P)
        # Short vent pipes on the collar
        p.tube((s * 0.165, 0.070, 2.090), (s * 0.165, 0.070, 2.190), [0.030, 0.030, 0.024], 8, S, stops=[0, 0.8, 1])
        p.slab(mirror(s, [(0.228, -0.07, 1.91), (0.228, 0.07, 1.91), (0.186, 0.055, 1.785), (0.186, -0.055, 1.785)]), (s, 0, -0.3), 0.030, S)
        # Cradles hold the two canisters against the back
        p.slab(mirror(s, [(0.105, 0.120, 2.080), (0.242, 0.110, 2.060), (0.248, 0.120, 1.760), (0.120, 0.115, 1.730)]), (0, 1, 0), 0.090, P, 0.014)
        chip(p, mirror(s, [(0.135, -0.2155, 2.040), (0.185, -0.2130, 2.046), (0.166, -0.2150, 2.022)]), (0, -1, 0.08), X)
    # Backpack spine with the drone bay below
    p.loft([((0, 0.150, 1.60), 0.17, 0.12, 0.03), ((0, 0.235, 1.68), 0.19, 0.22, 0.03), ((0, 0.235, 2.06), 0.19, 0.22, 0.03), ((0, 0.200, 2.130), 0.15, 0.14, 0.03)], P)
    p.slab([(-0.052, 0.342, 2.040), (0.052, 0.342, 2.040), (0.052, 0.342, 1.800), (-0.052, 0.342, 1.800)], (0, 1, 0), 0.020, S, 0.007)
    for z in (1.965, 1.895):
        p.slab([(-0.022, 0.358, z + 0.022), (0.022, 0.358, z + 0.022), (0.022, 0.358, z - 0.022), (-0.022, 0.358, z - 0.022)], (0, 1, 0), 0.014, C, 0.004)
    p.tube((0, 0.015, 2.08), (0, 0.005, 2.20), [0.064, 0.056, 0.058], 10, S)


def build_head(p):
    """Tall smooth helmet with a split brow, a narrow cyan V visor, a plated face and two straight fins."""
    p.loft([((0, 0.02, 2.180), 0.125, 0.145, 0.035), ((0, 0.005, 2.24), 0.190, 0.21, 0.05), ((0, 0.0, 2.325), 0.214, 0.245, 0.065),
            ((0, 0.01, 2.400), 0.180, 0.215, 0.065), ((0, 0.02, 2.450), 0.090, 0.125, 0.035)], P, paint={(1, 0): S, (0, 0): S, (1, 1): S, (1, 7): S})
    p.loft([((0, -0.134, 2.345), 0.030, 0.040, 0.008), ((0, -0.096, 2.418), 0.036, 0.050, 0.010), ((0, 0.020, 2.456), 0.036, 0.040, 0.010), ((0, 0.120, 2.395), 0.030, 0.050, 0.008)], G, "y")
    p.loft([((0, -0.085, 2.235), 0.17, 0.10, 0.04), ((0, -0.090, 2.320), 0.195, 0.11, 0.045)], S)
    for s in (1, -1):
        p.slab(mirror(s, [(0.000, -0.140, 2.238), (0.028, -0.138, 2.262), (0.106, -0.082, 2.294), (0.110, -0.078, 2.322), (0.048, -0.134, 2.300), (0.000, -0.140, 2.276)]), (s * 0.26, -1, 0), 0.018, C, 0.004)
        p.slab(mirror(s, [(0.003, -0.126, 2.288), (0.056, -0.118, 2.312), (0.118, -0.064, 2.332), (0.110, -0.046, 2.384), (0.050, -0.088, 2.406), (0.003, -0.102, 2.406)]), (s * 0.12, -1, 0.25), 0.034, P, 0.011)
        p.slab(mirror(s, [(0.086, -0.105, 2.272), (0.101, 0.00, 2.292), (0.099, 0.05, 2.250), (0.082, -0.01, 2.158), (0.062, -0.105, 2.168)]), (s, -0.1, 0), 0.032, P)
        p.slab(mirror(s, [(0.003, -0.124, 2.234), (0.040, -0.118, 2.250), (0.068, -0.080, 2.242), (0.056, -0.075, 2.166), (0.003, -0.106, 2.146)]), (s * 0.25, -1, -0.1), 0.038, G, 0.011)
        p.tube((s * 0.096, 0.03, 2.300), (s * 0.148, 0.03, 2.300), [0.052, 0.052, 0.038], 12, S, stops=[0, 0.7, 1], paint={"end": C})
        fin(p, s, ring(0.126, 0.026, 2.320, 0.026, 0.066), ring(0.132, 0.046, 2.420, 0.022, 0.050), ring(0.138, 0.080, 2.530, 0.007, 0.012), P)
    p.loft([((0, 0.09, 2.21), 0.11, 0.06, 0.018), ((0, 0.115, 2.30), 0.12, 0.055, 0.018), ((0, 0.09, 2.37), 0.08, 0.06, 0.018)], S)


def build_arm(p, s):
    x, _, z = lean.SHOULDER
    p.tube((s * 0.25, 0.01, z), (s * (x + 0.06), 0.01, z), [0.060, 0.072, 0.072, 0.05], 10, S)
    # Rounded box shoulder that hangs low over the arm
    p.loft([((s * 0.310, 0.01, 2.060), 0.17, 0.20, 0.04), ((s * 0.335, 0.01, 2.068), 0.23, 0.26, 0.055), ((s * 0.520, 0.01, 2.055), 0.25, 0.27, 0.060), ((s * 0.565, 0.01, 2.040), 0.19, 0.22, 0.05)], P, "x")
    for f in (1, -1):
        y = 0.01 + f * 0.126
        p.slab(mirror(s, [(0.345, y, 2.155), (0.530, y, 2.145), (0.540, y, 1.945), (0.500, y, 1.895), (0.390, y, 1.905), (0.345, y, 1.970)]), (0, f, 0), 0.028, P, 0.012)
    p.slab(mirror(s, [(0.548, -0.095, 2.130), (0.548, 0.115, 2.130), (0.560, 0.110, 1.950), (0.552, 0.070, 1.895), (0.552, -0.050, 1.895), (0.560, -0.090, 1.950)]), (s, 0, 0.06), 0.034, P, 0.012)
    p.slab(mirror(s, [(0.345, -0.090, 2.178), (0.345, 0.110, 2.178), (0.520, 0.110, 2.172), (0.520, -0.090, 2.172)]), (0, 0, 1), 0.020, G, 0.008)
    p.loft([((s * 0.392, 0.01, 1.97), 0.10, 0.11, 0.03), ((s * 0.442, 0.01, 1.75), 0.09, 0.10, 0.03), ((s * 0.476, 0.01, 1.59), 0.08, 0.09, 0.025)], S)
    p.loft([((s * 0.420, 0.01, 1.880), 0.110, 0.13, 0.03), ((s * 0.431, 0.01, 1.840), 0.138, 0.155, 0.035), ((s * 0.450, 0.01, 1.735), 0.134, 0.150, 0.035), ((s * 0.460, 0.01, 1.690), 0.105, 0.12, 0.03)], P)
    chip(p, mirror(s, [(0.400, -0.145, 2.134), (0.452, -0.145, 2.132), (0.428, -0.145, 2.108)]), (0, -1, 0), X)
    chip(p, mirror(s, [(0.500, -0.145, 1.990), (0.522, -0.145, 1.966), (0.498, -0.145, 1.950)]), (0, -1, 0), X)


def build_forearm(p, s):
    ex, ey, ez = lean.ELBOW
    p.tube((s * (ex - 0.066), ey, ez), (s * (ex + 0.066), ey, ez), [0.046, 0.058, 0.058, 0.046], 10, S)
    p.loft([((s * 0.482, 0.01, 1.58), 0.078, 0.085, 0.025), ((s * 0.505, 0.00, 1.40), 0.09, 0.10, 0.03), ((s * 0.524, -0.012, 1.21), 0.07, 0.075, 0.025)], S)
    # Boxy armoured sleeve
    p.loft([((s * 0.488, 0.006, 1.550), 0.120, 0.130, 0.025), ((s * 0.493, 0.003, 1.515), 0.168, 0.185, 0.032), ((s * 0.509, -0.004, 1.350), 0.176, 0.195, 0.032),
            ((s * 0.518, -0.008, 1.270), 0.165, 0.180, 0.032), ((s * 0.521, -0.010, 1.240), 0.120, 0.130, 0.025)], P)
    p.slab([(s * 0.492 - 0.060, -0.090, 1.500), (s * 0.492 + 0.060, -0.090, 1.500), (s * 0.510 + 0.060, -0.100, 1.345), (s * 0.510 - 0.060, -0.100, 1.345)], (0, -1, -0.05), 0.022, P, 0.009)
    p.slab([(s * 0.513 - 0.064, -0.098, 1.326), (s * 0.513 + 0.064, -0.098, 1.326), (s * 0.517 + 0.060, -0.092, 1.285), (s * 0.517 - 0.060, -0.092, 1.285)], (0, -1, 0), 0.016, G, 0.005)
    chip(p, mirror(s, [(0.470, -0.1135, 1.478), (0.510, -0.1135, 1.474), (0.486, -0.1142, 1.452)]), (0, -1, -0.05), X)


def build_shin(p, s):
    kx, ky, kz = lean.KNEE
    p.tube((s * (kx - 0.080), ky, kz), (s * (kx + 0.080), ky, kz), [0.048, 0.064, 0.064, 0.048], 12, S, paint={"start": G, "end": G})
    x = s * kx
    p.slab([(x - 0.068, -0.066, 0.800), (x - 0.052, -0.054, 0.910), (x + 0.052, -0.054, 0.910), (x + 0.068, -0.066, 0.800), (x + 0.056, -0.086, 0.690), (x - 0.056, -0.086, 0.690)], (0, -1, 0.12), 0.056, P, 0.016)
    p.loft([((s * 0.197, -0.005, 0.80), 0.088, 0.095, 0.025), ((s * 0.210, 0.02, 0.50), 0.11, 0.13, 0.03), ((s * 0.224, 0.025, 0.13), 0.08, 0.085, 0.025)], S)
    # Shaped calf: full at the top, cuffed at the ankle
    p.loft([((s * 0.199, -0.004, 0.760), 0.130, 0.140, 0.035), ((s * 0.204, 0.002, 0.700), 0.180, 0.210, 0.045), ((s * 0.212, 0.018, 0.560), 0.200, 0.255, 0.055),
            ((s * 0.219, 0.012, 0.370), 0.170, 0.205, 0.045), ((s * 0.222, 0.006, 0.300), 0.165, 0.190, 0.045)], P)
    p.loft([((s * 0.222, 0.004, 0.310), 0.180, 0.205, 0.045), ((s * 0.223, 0.004, 0.290), 0.205, 0.240, 0.050), ((s * 0.224, 0.006, 0.215), 0.210, 0.245, 0.050), ((s * 0.224, 0.006, 0.185), 0.165, 0.200, 0.04)], P)
    p.slab([(s * 0.207 - 0.050, -0.094, 0.670), (s * 0.207 + 0.050, -0.094, 0.670), (s * 0.220 + 0.042, -0.084, 0.345), (s * 0.220 - 0.042, -0.084, 0.345)], (0, -1, -0.03), 0.032, P, 0.013)
    p.slab([(s * 0.212 - 0.048, 0.132, 0.650), (s * 0.212 + 0.048, 0.132, 0.650), (s * 0.219 + 0.040, 0.112, 0.400), (s * 0.219 - 0.040, 0.112, 0.400)], (0, 1, 0), 0.032, S, 0.012)
    # Ankle boss with a small heel spur
    p.tube((s * 0.305, 0.02, 0.252), (s * 0.350, 0.02, 0.252), [0.066, 0.066, 0.052], 12, S, stops=[0, 0.65, 1], paint={"end": G})
    p.slab(mirror(s, [(0.316, 0.055, 0.300), (0.316, 0.140, 0.345), (0.316, 0.165, 0.320), (0.316, 0.075, 0.235)]), (s, 0, 0), 0.026, P, 0.007)
    chip(p, mirror(s, [(0.222, -0.1275, 0.600), (0.246, -0.1275, 0.590), (0.232, -0.1265, 0.545)]), (0, -1, -0.03), X)
    chip(p, mirror(s, [(0.186, -0.1215, 0.430), (0.208, -0.1215, 0.415), (0.190, -0.1205, 0.392)]), (0, -1, -0.03), X)


def build_foot(p, s):
    ax, ay, az = lean.ANKLE
    p.tube((s * (ax - 0.085), ay, az), (s * (ax + 0.085), ay, az), [0.042, 0.056, 0.056, 0.042], 10, S)
    x = s * (ax + 0.004)
    p.loft([((x, 0.165, 0.032), 0.145, 0.064, 0.012), ((x, 0.120, 0.032), 0.195, 0.064, 0.012), ((x, -0.160, 0.032), 0.226, 0.064, 0.012), ((x, -0.285, 0.029), 0.180, 0.058, 0.012), ((x, -0.312, 0.025), 0.13, 0.048, 0.012)], S, "y")
    p.loft([((x, 0.142, 0.095), 0.120, 0.09, 0.025), ((x, 0.098, 0.112), 0.162, 0.13, 0.032), ((x, -0.050, 0.114), 0.180, 0.134, 0.038), ((x, -0.150, 0.088), 0.186, 0.088, 0.025)], P, "y")
    p.loft([((x, -0.140, 0.086), 0.204, 0.082, 0.024), ((x, -0.245, 0.072), 0.176, 0.060, 0.020), ((x, -0.290, 0.060), 0.125, 0.034, 0.012)], P, "y")
    p.slab([(x + s * 0.084, -0.11, 0.072), (x + s * 0.084, 0.095, 0.072), (x + s * 0.074, 0.065, 0.152), (x + s * 0.074, -0.040, 0.152)], (s, 0, 0.1), 0.020, G, 0.007)


def build_rifle(p, grip):
    """Leech Beam Emitter: long rifle with glowing coils. Modelled aiming along -Y, then turned to follow the hanging forearm."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.018, -0.074), 0.036, 0.052, 0.010), ((0, 0.0, 0.052), 0.036, 0.057, 0.010)], S)
    z = 0.102
    p.loft([((0, 0.145, z), 0.052, 0.076, 0.014), ((0, 0.110, z), 0.080, 0.112, 0.020), ((0, -0.240, z), 0.080, 0.112, 0.020), ((0, -0.275, z), 0.062, 0.086, 0.014)], S, "y")
    p.loft([((0, 0.125, z - 0.006), 0.044, 0.058, 0.010), ((0, 0.330, z - 0.024), 0.044, 0.090, 0.010), ((0, 0.355, z - 0.026), 0.036, 0.076, 0.008)], P, "y")
    # Shroud of two rails around the beam coil
    coil(p, (0, -0.300, z + 0.004), (0, -0.600, z + 0.004), 0.034, 5, 8, caps=False)
    for dz, h in ((0.052, 0.030), (-0.048, 0.034)):
        p.loft([((0, -0.260, z + dz), 0.066, h, 0.008), ((0, -0.640, z + dz * 0.84), 0.052, h * 0.8, 0.008)], P, "y")
    p.loft([((0, -0.600, z + 0.004), 0.060, 0.096, 0.016), ((0, -0.665, z + 0.004), 0.056, 0.086, 0.016), ((0, -0.690, z + 0.004), 0.040, 0.050, 0.010)], S, "y")
    muzzle(p, (0, -0.680, z + 0.004), (0, -0.950, z + 0.004), 0.017, G, C, 10, radii=[1.0, 1.0, 1.6, 1.6], stops=[0, 0.52, 0.56, 1.0])
    p.loft([((0, 0.060, z + 0.086), 0.036, 0.050, 0.010), ((0, -0.170, z + 0.086), 0.036, 0.050, 0.010)], S, "y", paint={"end": C})
    p.block((0, -0.115, z - 0.095), (0.040, 0.095, 0.090), S, 0.008)
    for s in (1, -1):
        p.slab(mirror(s, [(0.038, 0.080, z + 0.038), (0.038, 0.080, z - 0.018), (0.038, -0.190, z - 0.030), (0.038, -0.220, z + 0.038)]), (s, 0, 0), 0.010, P, 0.004)
        p.slab(mirror(s, [(0.046, -0.030, z + 0.018), (0.046, -0.140, z + 0.018), (0.046, -0.140, z - 0.004), (0.046, -0.030, z - 0.004)]), (s, 0, 0), 0.008, C, 0.002)
    p.matrix = Matrix.Identity(4)


def build_disruptor(p):
    """Static Disruptor: launcher tube along the outside of the left wrist, firing past the fist."""
    x, y, z = p.origin
    p.slab([(x - 0.036, y - 0.038, z + 0.070), (x - 0.036, y + 0.038, z + 0.070), (x - 0.036, y + 0.038, z - 0.060), (x - 0.036, y - 0.038, z - 0.060)], (1, 0, 0), 0.036, S, 0.006)
    x += 0.036
    p.tube((x, y, z + 0.130), (x, y, z + 0.085), [0.034, 0.048], 12, S)
    muzzle(p, (x, y, z + 0.090), (x, y, z - 0.190), 0.046, G, C, 12, radii=[1.04, 1.04, 0.88, 0.88, 1.10, 1.10], stops=[0, 0.34, 0.38, 0.62, 0.66, 1.0])
    p.tube((x, y, z - 0.028), (x, y, z - 0.074), [0.045, 0.045], 12, C)


def build_drone(p):
    """Small repair drone docked under the backpack."""
    x, y, z = p.origin
    p.tube((x, y - 0.070, z), (x, y + 0.020, z), [0.072, 0.098, 0.098, 0.070], 12, G, stops=[0, 0.35, 0.72, 1])
    p.tube((x, y + 0.015, z), (x, y + 0.036, z), [0.046, 0.046, 0.034], 10, C, stops=[0, 0.6, 1])
    for s in (1, -1):
        p.loft([((x + s * 0.080, y - 0.020, z), 0.050, 0.060, 0.010), ((x + s * 0.145, y - 0.020, z), 0.064, 0.100, 0.014), ((x + s * 0.165, y - 0.020, z), 0.046, 0.080, 0.010)], P, "x")


def build_robot_boom(p):
    """Folded boom: runs out behind the left shoulder, then doubles back down to the coil and hook."""
    a, b, c = Vector(BOOM_ROOT), Vector(BOOM_KNEE), Vector(BOOM_TIP)
    p.tube((a.x - 0.010, a.y - 0.090, a.z), (a.x + 0.010, a.y + 0.070, a.z), [0.060, 0.072, 0.072, 0.060], 12, S)
    truck.beam(p, a, a.lerp(b, 0.56), (0.080, 0.100), (0.076, 0.090), P, 0.016)
    truck.beam(p, a.lerp(b, 0.50), b, (0.056, 0.066), (0.054, 0.062), G, 0.012)
    truck.beam(p, a.lerp(b, 0.50), a.lerp(b, 0.57), (0.096, 0.108), (0.096, 0.108), S, 0.016)
    truck.strut(p, a + Vector((0.040, 0.030, -0.110)), a.lerp(b, 0.72) + Vector((0, 0.020, -0.030)), 0.020, S, X)
    p.tube((b.x, b.y - 0.048, b.z), (b.x, b.y + 0.048, b.z), [0.046, 0.054, 0.054, 0.046], 12, S, paint={"start": G, "end": G})
    truck.beam(p, b, c, (0.050, 0.056), (0.046, 0.050), P, 0.010)
    p.tube((c.x, c.y - 0.040, c.z), (c.x, c.y + 0.040, c.z), [0.040, 0.040], 10, S, paint={"start": G, "end": G})


# ---------------------------------------------------------------- armored tow truck

def build_truck(root, materials, collection):
    body = Part("Body", (0, 0, 0), root)
    build_truck_body(body)
    parts = [body] + truck.six_wheels(root, AXLE_ROWS, WHEEL_TRACK, WHEEL_RADIUS, WHEEL_WIDTH, (T, S, G, X), sides=14)
    bar = Part("LightBar", (0, -1.780, 2.020), root)
    x, y, z = bar.origin
    bar.loft([((-0.62, y, z), 0.22, 0.05, 0.012), ((0.62, y, z), 0.22, 0.05, 0.012)], S, "x")
    for x0, x1, mat in ((-0.60, -0.24, C), (-0.22, 0.22, S), (0.24, 0.60, C)):
        bar.loft([((x0, y, z + 0.075), 0.15, 0.10, 0.03), ((x0 + 0.03, y, z + 0.080), 0.19, 0.12, 0.035), ((x1 - 0.03, y, z + 0.080), 0.19, 0.12, 0.035), ((x1, y, z + 0.075), 0.15, 0.10, 0.03)], mat, "x")
    boom = Part("WinchBoom", (0, 0.34, 1.720), root)
    build_truck_boom(boom)
    drum = Part("WinchDrum", (0, 0.150, 1.400), root)
    x, y, z = drum.origin
    drum.tube((-0.200, y, z), (0.200, y, z), [0.150, 0.150, 0.100, 0.100, 0.150, 0.150], 14, G, stops=[0, 0.10, 0.11, 0.89, 0.90, 1], paint={2: X})
    tip = Vector(TRUCK_BOOM_TIP) + Vector((0, 0.080, -0.060))
    cable = Part("WinchCable", tip, boom)
    cable.tube(tip, tip - Vector((0, 0, 0.360)), [0.018, 0.018], 6, X)
    hook = Part("WinchHook", tip - Vector((0, 0, 0.350)), cable)
    x, y, z = hook.origin
    coil(hook, (x, y, z - 0.050), (x, y, z - 0.210), 0.060, 2, 8)
    tow_hook(hook, (x, y, z - 0.245), 0.340)
    lift = Part("WheelLift", (0, 2.240, 0.430), root)
    build_wheel_lift(lift)
    parts += [bar, boom, drum, cable, hook, lift]
    for s, tag in ((1, "L"), (-1, "R")):
        tank = Part("EnergyTank_" + tag, (s * 0.900, -0.140, 0.640), root)
        x, y, z = tank.origin
        coil(tank, (x, y - 0.300, z), (x, y + 0.300, z), 0.135, 6, 10)
        gun = Part("PulseBlaster_" + tag, (s * 0.900, -0.820, 0.560), root)
        x, y, z = gun.origin
        gun.loft([((x, y + 0.120, z), 0.140, 0.150, 0.03), ((x, y + 0.080, z), 0.180, 0.190, 0.04), ((x, y - 0.080, z), 0.180, 0.190, 0.04)], S, "y")
        muzzle(gun, (x, y - 0.070, z), (x, y - 0.200, z), 0.055, G, C, 8)
        parts += [tank, gun]
    kit.stand_on_ground(parts)
    for part in parts:
        part.finish(materials, collection)


def build_truck_body(p):
    truck.chassis(p, -2.35, 2.25, AXLE_ROWS, WHEEL_RADIUS, 0.84, S)

    # Flat-fronted cab with a slightly leaning top
    def cab_half(z):
        return 1.03 - 0.15 * max(0.0, z - 1.24) / 0.72
    truck.taper(p, [(-2.500, 0.560), (-2.520, 0.800), (-2.440, 1.250), (-1.020, 1.250), (-1.020, 0.560)], cab_half, P)
    truck.taper(p, [(-2.440, 1.240), (-2.200, 1.890), (-2.090, 1.970), (-1.020, 1.970), (-1.020, 1.240)], cab_half, P)
    for s in (1, -1):
        p.slab(mirror(s, [(0.018, -2.418, 1.330), (0.900, -2.418, 1.330), (0.790, -2.232, 1.830), (0.018, -2.232, 1.830)]), (0, -0.938, 0.347), 0.022, L, 0.010)
    p.slab([(-0.850, -2.235, 1.890), (0.850, -2.235, 1.890), (0.840, -2.060, 1.968), (-0.840, -2.060, 1.968)], (0, -0.7, 1), 0.045, P, 0.014)
    # Wide grille that narrows downwards, heavy bumper
    p.slab([(-0.560, -2.470, 1.200), (0.560, -2.470, 1.200), (0.400, -2.520, 0.840), (-0.400, -2.520, 0.840)], (0, -1, 0.14), 0.040, S, 0.014)
    for k in range(1, 4):
        z, w = 1.135 - 0.075 * k, 0.480 - 0.034 * k
        y = -2.514 - 0.010 * k
        p.slab([(-w, y, z + 0.016), (w, y, z + 0.016), (w - 0.010, y, z - 0.016), (-w + 0.010, y, z - 0.016)], (0, -1, 0.14), 0.020, G, 0.004)
    p.slab([(-0.130, -2.530, 1.155), (0.130, -2.530, 1.155), (0.120, -2.533, 1.125), (-0.120, -2.533, 1.125)], (0, -1, 0.14), 0.018, C, 0.004)
    p.loft([((0, -2.630, 0.560), 1.70, 0.26, 0.04), ((0, -2.580, 0.560), 1.98, 0.34, 0.05), ((0, -2.300, 0.560), 2.14, 0.34, 0.05), ((0, -2.120, 0.580), 2.14, 0.28, 0.05)], P, "y")
    p.slab([(-0.400, -2.625, 0.640), (0.400, -2.625, 0.640), (0.360, -2.625, 0.480), (-0.360, -2.625, 0.480)], (0, -1, 0), 0.026, S, 0.008)
    # Headache rack between the cab and the deck
    p.loft([((0, -0.900, 0.700), 1.90, 0.22, 0.03), ((0, -0.900, 1.700), 1.90, 0.22, 0.03)], S)
    p.slab([(-0.90, -0.980, 1.700), (0.90, -0.980, 1.700), (0.82, -0.980, 2.060), (-0.82, -0.980, 2.060)], (0, 1, 0), 0.110, P, 0.020)
    # Deck: high armoured shoulders step down to a long bed
    p.loft([((0, -0.780, 0.960), 1.50, 0.30, 0.03), ((0, 2.300, 0.960), 1.50, 0.30, 0.03)], S, "y")
    p.loft([((0, 2.290, 0.840), 1.96, 0.42, 0.04), ((0, 2.400, 0.840), 1.90, 0.36, 0.04)], P, "y")
    for s in (1, -1):
        prism(p, [(-0.780, 0.820), (-0.780, 1.560), (-0.240, 1.560), (0.080, 1.300), (0.160, 0.820)], s * 0.560, s * 1.040, P)
        prism(p, [(0.060, 0.960), (0.060, 1.300), (2.020, 1.240), (2.300, 1.060), (2.300, 0.960)], s * 0.560, s * 1.038, P)
        # Headlights and fog lights
        p.slab(mirror(s, [(0.590, -2.470, 1.060), (0.985, -2.460, 1.100), (0.985, -2.490, 0.930), (0.680, -2.500, 0.900)]), (s * 0.06, -1, 0.10), 0.050, S, 0.012)
        p.slab(mirror(s, [(0.630, -2.515, 1.040), (0.955, -2.505, 1.072), (0.955, -2.530, 0.955), (0.705, -2.540, 0.930)]), (s * 0.06, -1, 0.10), 0.024, C, 0.007)
        p.slab(mirror(s, [(0.640, -2.615, 0.625), (0.845, -2.605, 0.625), (0.845, -2.605, 0.535), (0.640, -2.615, 0.535)]), (s * 0.05, -1, 0), 0.030, C, 0.007)
        # Door glass, seam, handle, mirror and the charcoal wheel arches
        p.slab(mirror(s, [(1.012, -2.280, 1.330), (1.012, -1.420, 1.330), (0.908, -1.420, 1.830), (0.908, -2.110, 1.830)]), (s, 0, 0.21), 0.020, L, 0.008)
        p.slab(mirror(s, [(1.026, -1.560, 1.210), (1.026, -1.420, 1.210), (1.026, -1.420, 1.172), (1.026, -1.560, 1.172)]), (s, 0, 0), 0.028, C, 0.006)
        truck.mirrors(p, s, -2.280, 1.500, 1.060, S, X)
        truck.fender(p, s * 0.70, s * 1.120, truck.arch_path(AXLE_ROWS[0], AXLE_ROWS[0], 0.570, 0.930, 0.520), 0.055, S)
        truck.fender(p, s * 0.70, s * 1.120, truck.arch_path(AXLE_ROWS[1], AXLE_ROWS[2], 0.550, 0.910, 0.540), 0.055, S)
        # Deck trim: grab bar, side plates, marker lamps
        p.slab(mirror(s, [(1.038, -0.700, 1.480), (1.038, -0.300, 1.480), (1.038, -0.040, 1.270), (1.038, -0.040, 1.120), (1.038, -0.700, 1.120)]), (s, 0, 0), 0.022, P, 0.010)
        p.slab(mirror(s, [(1.058, -0.560, 1.370), (1.058, -0.480, 1.370), (1.058, -0.480, 1.200), (1.058, -0.560, 1.200)]), (s, 0, 0), 0.020, C, 0.006)
        p.slab(mirror(s, [(1.038, 2.170, 1.080), (1.038, 2.260, 1.060), (1.038, 2.260, 1.010), (1.038, 2.170, 1.010)]), (s, 0, 0), 0.026, A, 0.005)
        p.slab(mirror(s, [(0.700, 2.392, 0.920), (0.900, 2.392, 0.920), (0.900, 2.392, 0.840), (0.700, 2.392, 0.840)]), (0, 1, 0), 0.026, A, 0.006)
        # Coil cells lying on the bed either side of the boom
        coil(p, (s * 0.400, 1.120, 1.190), (s * 0.400, 1.640, 1.190), 0.085, 4, 8)
    # Turret that carries the boom
    p.loft([((0, 0.340, 1.100), 0.84, 0.90, 0.06), ((0, 0.340, 1.240), 0.78, 0.84, 0.06)], S)


def build_truck_boom(p):
    """Recovery boom: two cheek plates with big pivot drums, a tapering arm and a sheave head. Tilts about the drum axis."""
    a, b = Vector(WINCH), Vector(TRUCK_BOOM_TIP)
    along = (b - a).normalized()
    for s in (1, -1):
        prism(p, [(0.020, 1.230), (0.760, 1.230), (0.560, 1.800), (0.460, 1.900), (0.240, 1.900), (0.140, 1.800)], s * 0.215, s * 0.285, P)
        p.tube((s * 0.275, a.y, a.z), (s * 0.385, a.y, a.z), [0.230, 0.230, 0.185], 12, S, stops=[0, 0.7, 1], paint={"end": G})
        p.tube((s * 0.380, a.y, a.z), (s * 0.405, a.y, a.z), [0.085, 0.070], 10, S, paint={"end": C})
        truck.strut(p, (s * 0.170, 0.840, 1.220), (s * 0.110, 1.420, 1.930), 0.044, S, X)
    p.tube((-0.220, a.y, a.z), (0.220, a.y, a.z), [0.120, 0.120], 12, S)
    truck.beam(p, a - along * 0.20, a + along * 1.26, (0.300, 0.330), (0.250, 0.260), P, 0.035)
    truck.beam(p, a + along * 1.20, b, (0.185, 0.190), (0.165, 0.170), G, 0.025)
    for t in (1.18,):
        truck.beam(p, a + along * t, a + along * (t + 0.085), (0.335 - 0.05 * t, 0.355 - 0.05 * t), (0.335 - 0.05 * t, 0.355 - 0.05 * t), S, 0.035)
    for s in (1, -1):  # sheave head
        prism(p, [(b.y - 0.140, b.z - 0.120), (b.y - 0.140, b.z + 0.060), (b.y - 0.040, b.z + 0.130), (b.y + 0.090, b.z + 0.110), (b.y + 0.150, b.z), (b.y + 0.110, b.z - 0.110)], s * 0.055, s * 0.105, S)
    p.tube((-0.050, b.y, b.z), (0.050, b.y, b.z), [0.105, 0.080, 0.105], 12, X)
    p.tube((-0.125, b.y, b.z), (0.125, b.y, b.z), [0.046, 0.046], 10, G)


def build_wheel_lift(p):
    """Rear underlift: a telescoping arm with a crossbar."""
    x, y, z = p.origin
    truck.beam(p, (0, y - 0.100, z), (0, y + 0.360, z), (0.200, 0.180), (0.200, 0.180), S, 0.02)
    truck.beam(p, (0, y + 0.300, z), (0, y + 0.640, z), (0.140, 0.120), (0.140, 0.120), G, 0.02)
    p.loft([((-0.540, y + 0.690, z), 0.130, 0.130, 0.02), ((0.540, y + 0.690, z), 0.130, 0.130, 0.02)], S, "x")
    for s in (1, -1):
        p.loft([((s * 0.470, y + 0.690, z), 0.170, 0.170, 0.02), ((s * 0.580, y + 0.690, z), 0.170, 0.170, 0.02)], G, "x")
        p.block((s * 0.525, y + 0.740, z + 0.120), (0.070, 0.060, 0.140), S, 0)


if __name__ == "__main__":
    kit.run("Siphon", COLORS, build_robot, build_truck, ROBOT_POSE, preview_shots("siphon", ROBOT_HEIGHT, "tow-truck", (0, 0.05, 1.05), 15.6, side=1, back_off=3.05), alt_offset=4.4)
