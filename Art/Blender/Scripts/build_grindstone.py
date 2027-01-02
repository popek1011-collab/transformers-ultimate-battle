"""Build Grindstone (brawler robot + heavy wrecking rig) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_grindstone.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, mirror  # noqa: E402
import truck_frame as truck  # noqa: E402
from mech_parts import chip, fin, hazard, muzzle, preview_shots, prism, ring  # noqa: E402
from mathutils import Matrix  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). Rust red is paint, not corrosion. The last four are extra
    "Rust_Red": ((0.56, 0.17, 0.13), 0),
    "Hazard_Yellow": ((0.94, 0.66, 0.10), 0),
    "Gunmetal": ((0.31, 0.325, 0.355), 0),
    "Orange_Emissive": ((1.00, 0.42, 0.04), 1.0),
    "Black": ((0.085, 0.088, 0.098), 0),
    "Worn_Metal": ((0.58, 0.60, 0.64), 0),
    "Steel": ((0.44, 0.455, 0.49), 0),
    "Glass": ((0.10, 0.15, 0.20), 0),
    "Headlight_Emissive": ((1.00, 0.95, 0.80), 1.0),
}
R, Y, G, E, B, X, M, L, H = range(9)

ROBOT_HEIGHT = 4.80  # sole to helmet horn tip

# Robot joints for the left (+X) side, before scaling to ROBOT_HEIGHT
HIP = (0.180, 0.0, 1.28)
KNEE = (0.245, -0.015, 0.77)
ANKLE = (0.285, 0.025, 0.165)
SHOULDER = (0.480, 0.01, 1.985)
ELBOW = (0.620, 0.01, 1.520)
WRIST = (0.665, -0.015, 1.125)
NECK = (0.0, 0.0, 2.10)
WAIST = (0.0, 0.0, 1.46)
SAW_HUB = (0.845, -0.040, 0.960)
SAW_RADIUS = 0.315
STRIPE = 0.052              # width of one warning stripe on the robot

# Rig sizes in metres. Y runs from the nose (negative) to the tail
AXLE_ROWS = (-1.00, 0.92, 1.86)
WHEEL_RADIUS, WHEEL_WIDTH, WHEEL_TRACK = 0.45, 0.38, 0.98
DECK = 1.06
CRANE_PIVOT = (0.0, 0.74, 1.30)
BOOM_FOOT = (0.0, 0.72, 1.86)
ELBOW_JOINT = (0.0, 2.14, 2.14)
RIG_SAW = (0.0, 2.92, 1.13)
RIG_SAW_RADIUS = 0.46

ROBOT_POSE = {
    "Torso": (4, 0, -6), "Head": (1, 0, 7), "Arm_R": (-10, 9, 0), "Forearm_R": (-40, 0, 34), "Arm_L": (-8, -15, 0), "Forearm_L": (-26, 0, 0),
    "Leg_L": (8, -10, 0), "Shin_L": (5, 3, 0), "Leg_R": (-12, 10, 0), "Shin_R": (15, -3, 0), "SawBlade": (9, 0, 0),
}


# ---------------------------------------------------------------- robot

def build_robot(root, materials, collection):
    pelvis = Part("Pelvis", (0, 0, 1.34), root)
    build_pelvis(pelvis)
    torso = Part("Torso", WAIST, pelvis)
    build_torso(torso)
    vents = Part("HeatVents", (0, 0.280, 1.820), torso)
    build_heat_vents(vents)
    head = Part("Head", NECK, torso)
    build_head(head)
    parts = [pelvis, torso, vents, head]
    for s, tag in ((1, "L"), (-1, "R")):
        def part(name, joint, parent):
            made = Part(name + "_" + tag, (joint[0] * s, joint[1], joint[2]), parent)
            parts.append(made)
            return made
        arm = part("Arm", SHOULDER, torso)
        build_arm(arm, s)
        forearm = part("Forearm", ELBOW, arm)
        build_forearm(forearm, s)
        hand = part("Hand", WRIST, forearm)
        grip = kit.build_fist(hand, WRIST, s, 1.38, G, R)
        leg = part("Leg", HIP, pelvis)
        build_thigh(leg, s)
        shin = part("Shin", KNEE, leg)
        build_shin(shin, s)
        foot = part("Foot", ANKLE, shin)
        build_foot(foot, s)
        if s > 0:
            gauntlet = Part("SawGauntlet", (0.770, 0.010, 1.330), forearm)
            build_saw_gauntlet(gauntlet)
            saw = Part("SawBlade", SAW_HUB, gauntlet)
            build_saw(saw, SAW_RADIUS, 0.022, 20)
            parts += [gauntlet, saw]
        else:
            rifle = Part("RivetRifle", grip, hand)
            to_hand = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
            build_rifle(rifle, to_hand)
            drum = Part("DrumMagazine", to_hand @ Vector((0, -0.190, -0.050)), rifle)
            build_drum(drum, to_hand)
            parts += [rifle, drum]
    build_grapple(torso, parts)
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_pelvis(p):
    p.loft([((0, 0.01, 1.17), 0.19, 0.18, 0.04), ((0, 0.01, 1.27), 0.26, 0.25, 0.05), ((0, 0, 1.48), 0.27, 0.22, 0.05)], G)
    p.loft([((0, 0, 1.325), 0.38, 0.26, 0.05), ((0, 0, 1.365), 0.48, 0.30, 0.06), ((0, 0, 1.430), 0.47, 0.29, 0.06), ((0, 0, 1.465), 0.38, 0.24, 0.05)], G)
    p.slab([(-0.100, -0.13, 1.465), (0.100, -0.13, 1.465), (0.100, -0.13, 1.300), (0.060, -0.115, 1.140), (-0.060, -0.115, 1.140), (-0.100, -0.13, 1.300)], (0, -1, 0), 0.085, R, 0.020)
    p.slab([(-0.10, 0.13, 1.45), (0.10, 0.13, 1.45), (0.085, 0.11, 1.17), (-0.085, 0.11, 1.17)], (0, 1, 0), 0.060, R, 0.016)
    for s in (1, -1):
        p.slab(mirror(s, [(0.125, -0.135, 1.450), (0.225, -0.125, 1.450), (0.235, -0.125, 1.345), (0.125, -0.135, 1.325)]), (s * 0.1, -1, 0), 0.040, G, 0.012)
        p.slab(mirror(s, [(0.215, -0.11, 1.450), (0.215, 0.11, 1.450), (0.240, 0.095, 1.290), (0.240, -0.095, 1.290)]), (s, 0, 0.1), 0.045, G)
        p.tube((s * 0.08, 0, HIP[2]), (s * 0.23, 0, HIP[2]), [0.08, 0.088, 0.07], 10, G)


def build_torso(p):
    p.loft([((0, 0, 1.44), 0.28, 0.21, 0.05), ((0, 0, 1.50), 0.255, 0.19, 0.05), ((0, 0, 1.58), 0.28, 0.21, 0.05), ((0, 0, 1.68), 0.40, 0.27, 0.06)], G)
    for z in (1.490, 1.545, 1.600):
        p.slab([(-0.090, -0.092, z), (0.090, -0.092, z), (0.105, -0.092, z + 0.042), (-0.105, -0.092, z + 0.042)], (0, -1, 0), 0.036, G, 0.006)
    p.loft([((0, 0.01, 1.610), 0.36, 0.28, 0.07), ((0, 0.0, 1.73), 0.60, 0.40, 0.09), ((0, 0.0, 1.90), 0.80, 0.45, 0.11),
            ((0, 0.015, 2.030), 0.78, 0.40, 0.10), ((0, 0.03, 2.095), 0.48, 0.28, 0.08)], R, paint={(0, k): G for k in range(8)})
    # Slab chest like the rig's bonnet, over a narrow keel
    p.slab([(-0.300, -0.170, 2.045), (-0.150, -0.180, 2.085), (0.150, -0.180, 2.085), (0.300, -0.170, 2.045), (0.330, -0.175, 1.940), (0.170, -0.195, 1.845), (-0.170, -0.195, 1.845), (-0.330, -0.175, 1.940)], (0, -1, 0.08), 0.120, R, 0.026)
    p.slab([(-0.160, -0.180, 1.850), (0.160, -0.180, 1.850), (0.100, -0.140, 1.650), (-0.100, -0.140, 1.650)], (0, -1, -0.16), 0.095, R, 0.020)
    for s in (1, -1):
        p.slab(mirror(s, [(0.175, -0.185, 1.850), (0.370, -0.155, 1.935), (0.335, -0.140, 1.760), (0.190, -0.145, 1.670)]), (s * 0.20, -1, -0.06), 0.070, R, 0.016)
        for k in range(3):  # glowing side vents
            z = 1.865 - k * 0.045
            p.slab(mirror(s, [(0.202 - k * 0.004, -0.246, z), (0.326 - k * 0.008, -0.212, z + 0.036), (0.322 - k * 0.008, -0.212, z + 0.014), (0.200 - k * 0.004, -0.246, z - 0.022)]), (s * 0.20, -1, 0), 0.024, E if k < 2 else G, 0.004)
        p.slab(mirror(s, [(0.095, -0.15, 2.075), (0.235, -0.12, 2.075), (0.250, 0.12, 2.075), (0.105, 0.15, 2.075)]), (s * 0.28, 0, 1), 0.065, R)
        p.slab(mirror(s, [(0.330, -0.09, 1.90), (0.330, 0.09, 1.90), (0.262, 0.07, 1.72), (0.262, -0.07, 1.72)]), (s, 0, -0.3), 0.036, G)
        # Exhaust stacks either side of the head
        x = s * 0.245
        p.tube((x, 0.165, 2.040), (x, 0.165, 2.230), [0.066, 0.066, 0.056], 10, R, stops=[0, 0.8, 1])
        muzzle(p, (x, 0.165, 2.200), (x, 0.165, 2.420), 0.045, M, B, 10, radii=[1.0, 1.0, 1.12, 1.12], stops=[0, 0.50, 0.54, 1.0])
        # Back plates
        p.slab(mirror(s, [(0.135, 0.185, 2.060), (0.330, 0.170, 2.035), (0.355, 0.180, 1.900), (0.300, 0.165, 1.690), (0.135, 0.175, 1.660)]), (0, 1, 0), 0.085, R, 0.020)
        chip(p, mirror(s, [(0.225, -0.292, 2.046), (0.285, -0.291, 2.034), (0.262, -0.292, 2.012)]), (0, -1, 0.08), X)
    chip(p, [(-0.060, -0.318, 1.892), (0.030, -0.318, 1.892), (-0.010, -0.319, 1.874)], (0, -1, 0.08), X)
    p.slab([(-0.115, 0.190, 2.085), (0.115, 0.190, 2.085), (0.130, 0.215, 1.960), (0.100, 0.200, 1.640), (-0.100, 0.200, 1.640), (-0.130, 0.215, 1.960)], (0, 1, 0), 0.095, R, 0.022)
    p.slab([(-0.066, 0.300, 2.000), (0.066, 0.300, 2.000), (0.066, 0.296, 1.900), (-0.066, 0.296, 1.900)], (0, 1, 0), 0.022, G, 0.008)
    p.tube((0, 0.015, 2.05), (0, 0.005, 2.18), [0.092, 0.080, 0.084], 10, G)


def build_heat_vents(p):
    """Back heat vents. Their own part, so the glow can follow the heat meter."""
    for s in (1, -1):
        p.slab(mirror(s, [(0.165, 0.262, 1.905), (0.292, 0.262, 1.890), (0.278, 0.258, 1.690), (0.165, 0.258, 1.680)]), (0, 1, 0), 0.030, G, 0.008)
        for k in range(4):
            z = 1.872 - k * 0.048
            p.slab(mirror(s, [(0.182, 0.288, z + 0.014), (0.268 - k * 0.003, 0.288, z + 0.012), (0.268 - k * 0.003, 0.288, z - 0.014), (0.182, 0.288, z - 0.014)]), (0, 1, 0), 0.018, E, 0.004)


def build_head(p):
    """Broad welder's helmet: heavy angled brow, two narrow orange eyes, plated jaw and upright horns."""
    p.loft([((0, 0.02, 2.140), 0.150, 0.17, 0.04), ((0, 0.005, 2.205), 0.215, 0.235, 0.05), ((0, 0.0, 2.295), 0.240, 0.270, 0.065),
            ((0, 0.012, 2.370), 0.205, 0.240, 0.070), ((0, 0.024, 2.415), 0.115, 0.150, 0.045)], R, paint={(1, 0): B, (0, 0): G, (1, 1): B, (1, 7): B})
    p.loft([((0, -0.142, 2.318), 0.046, 0.050, 0.010), ((0, -0.100, 2.392), 0.056, 0.060, 0.012), ((0, 0.020, 2.422), 0.056, 0.050, 0.012), ((0, 0.128, 2.362), 0.044, 0.060, 0.010)], R, "y")
    p.loft([((0, -0.090, 2.200), 0.19, 0.11, 0.045), ((0, -0.094, 2.300), 0.215, 0.12, 0.05)], B)
    for s in (1, -1):
        p.slab(mirror(s, [(0.014, -0.146, 2.236), (0.108, -0.096, 2.276), (0.112, -0.092, 2.302), (0.018, -0.146, 2.268)]), (s * 0.30, -1, 0), 0.026, E, 0.004)
        p.slab(mirror(s, [(0, -0.136, 2.262), (0.060, -0.128, 2.296), (0.130, -0.070, 2.324), (0.120, -0.050, 2.374), (0.056, -0.096, 2.388), (0, -0.112, 2.388)]), (s * 0.12, -1, 0.25), 0.044, R, 0.012)
        p.slab(mirror(s, [(0.094, -0.115, 2.256), (0.112, 0.00, 2.286), (0.108, 0.06, 2.236), (0.090, 0.00, 2.126), (0.072, -0.112, 2.130)]), (s, -0.1, 0), 0.036, R)
        p.slab(mirror(s, [(0.003, -0.134, 2.222), (0.050, -0.124, 2.232), (0.080, -0.088, 2.228), (0.068, -0.080, 2.126), (0.003, -0.114, 2.106)]), (s * 0.25, -1, -0.1), 0.044, G, 0.012)
        for k in range(2):  # breather slots
            z = 2.196 - k * 0.026
            p.slab(mirror(s, [(0.016, -0.172, z + 0.006), (0.050, -0.164, z + 0.008), (0.050, -0.164, z - 0.006), (0.016, -0.172, z - 0.008)]), (s * 0.25, -1, 0), 0.010, B, 0.002)
        p.tube((s * 0.108, 0.03, 2.268), (s * 0.166, 0.03, 2.268), [0.060, 0.060, 0.044], 12, G, stops=[0, 0.7, 1], paint={"end": R})
        fin(p, s, ring(0.120, 0.010, 2.330, 0.040, 0.066), ring(0.130, 0.034, 2.425, 0.030, 0.046), ring(0.136, 0.072, 2.530, 0.006, 0.010), R)
    p.loft([((0, 0.105, 2.17), 0.125, 0.07, 0.02), ((0, 0.130, 2.28), 0.135, 0.06, 0.02), ((0, 0.105, 2.35), 0.095, 0.07, 0.02)], G)
    chip(p, [(0.045, -0.166, 2.350), (0.085, -0.142, 2.354), (0.070, -0.150, 2.336)], (0.12, -1, 0.25), X)


def build_arm(p, s):
    x, _, z = SHOULDER
    p.tube((s * 0.32, 0.01, z), (s * (x + 0.08), 0.01, z), [0.078, 0.092, 0.092, 0.065], 10, G)
    # Square shoulder block, striped front, back and outside
    p.loft([((s * 0.405, 0.01, 2.045), 0.26, 0.28, 0.04), ((s * 0.430, 0.01, 2.045), 0.31, 0.33, 0.05), ((s * 0.680, 0.01, 2.035), 0.32, 0.33, 0.05), ((s * 0.705, 0.01, 2.035), 0.27, 0.28, 0.04)], R, "x")
    for f in (1, -1):
        y = 0.01 + f * 0.160
        hazard(p, mirror(s, [(0.425, y, 2.175), (0.685, y, 2.165), (0.685, y, 1.905), (0.425, y, 1.915)]), (0, f, 0), 0.030, Y, B, STRIPE, lean=-f * s)
        chip(p, mirror(s, [(0.560, 0.01 + f * 0.1915, 2.158), (0.610, 0.01 + f * 0.1915, 2.158), (0.588, 0.01 + f * 0.1915, 2.136)]), (0, f, 0), X)
    hazard(p, mirror(s, [(0.698, -0.120, 2.165), (0.698, 0.140, 2.165), (0.698, 0.140, 1.905), (0.698, -0.120, 1.905)]), (s, 0, 0), 0.030, Y, B, STRIPE)
    p.slab(mirror(s, [(0.420, -0.140, 2.192), (0.420, 0.160, 2.192), (0.690, 0.160, 2.184), (0.690, -0.140, 2.184)]), (0, 0, 1), 0.026, R, 0.012)
    p.loft([((s * 0.505, 0.01, 1.93), 0.15, 0.16, 0.04), ((s * 0.572, 0.01, 1.70), 0.14, 0.15, 0.04), ((s * 0.615, 0.01, 1.53), 0.115, 0.125, 0.03)], G)
    p.loft([((s * 0.536, 0.01, 1.865), 0.185, 0.205, 0.04), ((s * 0.548, 0.01, 1.820), 0.205, 0.225, 0.045), ((s * 0.576, 0.01, 1.690), 0.200, 0.220, 0.045), ((s * 0.588, 0.01, 1.640), 0.155, 0.175, 0.04)], R)


def build_forearm(p, s):
    ex, ey, ez = ELBOW
    p.tube((s * (ex - 0.090), ey, ez), (s * (ex + 0.090), ey, ez), [0.062, 0.080, 0.080, 0.062], 12, G)
    p.loft([((s * 0.622, 0.01, 1.52), 0.105, 0.115, 0.03), ((s * 0.642, 0.00, 1.33), 0.13, 0.14, 0.03), ((s * 0.664, -0.012, 1.115), 0.105, 0.105, 0.03)], G)
    # Long square gauntlet
    p.loft([((s * 0.628, 0.005, 1.475), 0.185, 0.195, 0.035), ((s * 0.634, 0.003, 1.440), 0.240, 0.260, 0.045), ((s * 0.652, -0.005, 1.240), 0.250, 0.270, 0.045),
            ((s * 0.658, -0.008, 1.170), 0.235, 0.250, 0.045), ((s * 0.661, -0.010, 1.140), 0.180, 0.190, 0.035)], R, paint={"end": G})
    p.slab(mirror(s, [(0.560, -0.128, 1.425), (0.710, -0.128, 1.425), (0.730, -0.138, 1.235), (0.580, -0.138, 1.235)]), (0, -1, 0.045), 0.024, R, 0.010)
    p.slab(mirror(s, [(0.585, -0.140, 1.212), (0.728, -0.140, 1.212), (0.728, -0.134, 1.178), (0.590, -0.134, 1.178)]), (0, -1, 0), 0.018, G, 0.005)
    chip(p, mirror(s, [(0.590, -0.1565, 1.395), (0.640, -0.1565, 1.390), (0.612, -0.1575, 1.368)]), (0, -1, 0.045), X)
    chip(p, mirror(s, [(0.690, -0.1605, 1.290), (0.716, -0.1605, 1.276), (0.700, -0.1610, 1.256)]), (0, -1, 0.045), X)


def build_thigh(p, s):
    p.loft([((s * 0.190, 0, 1.26), 0.155, 0.165, 0.04), ((s * 0.216, 0, 1.03), 0.155, 0.175, 0.04), ((s * 0.244, -0.01, 0.79), 0.135, 0.145, 0.03)], G)
    p.loft([((s * 0.194, -0.004, 1.225), 0.175, 0.200, 0.04), ((s * 0.202, -0.008, 1.175), 0.225, 0.260, 0.050), ((s * 0.218, -0.010, 1.04), 0.225, 0.262, 0.055),
            ((s * 0.232, -0.012, 0.920), 0.200, 0.232, 0.050), ((s * 0.238, -0.012, 0.870), 0.155, 0.175, 0.04)], R, paint={4: G})
    p.slab([(s * 0.206 - 0.066, -0.136, 1.165), (s * 0.206 + 0.066, -0.136, 1.165), (s * 0.230 + 0.056, -0.126, 0.940), (s * 0.230 - 0.056, -0.126, 0.940)], (0, -1, -0.04), 0.024, R, 0.010)


def build_shin(p, s):
    kx, ky, kz = KNEE
    p.tube((s * (kx - 0.110), ky, kz), (s * (kx + 0.110), ky, kz), [0.068, 0.088, 0.088, 0.068], 12, G)
    x = s * kx
    p.slab([(x - 0.082, -0.090, 0.770), (x - 0.066, -0.076, 0.880), (x + 0.066, -0.076, 0.880), (x + 0.082, -0.090, 0.770), (x + 0.074, -0.108, 0.665), (x - 0.074, -0.108, 0.665)], (0, -1, 0.12), 0.078, R, 0.020)
    p.loft([((s * 0.248, -0.005, 0.77), 0.125, 0.135, 0.03), ((s * 0.265, 0.02, 0.46), 0.16, 0.18, 0.04), ((s * 0.284, 0.025, 0.14), 0.12, 0.12, 0.03)], G)
    p.loft([((s * 0.250, -0.008, 0.710), 0.180, 0.190, 0.04), ((s * 0.255, -0.002, 0.660), 0.245, 0.275, 0.055), ((s * 0.268, 0.010, 0.480), 0.275, 0.325, 0.06),
            ((s * 0.280, 0.006, 0.285), 0.285, 0.325, 0.06), ((s * 0.284, 0.002, 0.230), 0.275, 0.305, 0.06), ((s * 0.284, 0.002, 0.195), 0.235, 0.265, 0.05)], R)
    # Striped greave on the front, and the outside of the calf
    hazard(p, mirror(s, [(0.165, -0.136, 0.635), (0.355, -0.136, 0.635), (0.395, -0.146, 0.290), (0.175, -0.146, 0.290)]), (0, -1, 0.045), 0.040, Y, B, STRIPE, lean=s)
    hazard(p, mirror(s, [(0.392, -0.100, 0.610), (0.392, 0.100, 0.610), (0.415, 0.115, 0.390), (0.415, -0.110, 0.390)]), (s, 0, 0.10), 0.022, Y, B, STRIPE, lean=-s, inset=0.008)
    # Calf block
    p.slab([(x - 0.080, 0.136, 0.640), (x + 0.085, 0.136, 0.640), (x + s * 0.03 + 0.090, 0.156, 0.300), (x + s * 0.03 - 0.090, 0.156, 0.300)], (0, 1, 0), 0.052, R, 0.018)
    p.slab([(x + s * 0.012 - 0.045, 0.182, 0.560), (x + s * 0.012 + 0.045, 0.182, 0.560), (x + s * 0.018 + 0.045, 0.192, 0.420), (x + s * 0.018 - 0.045, 0.192, 0.420)], (0, 1, 0), 0.020, G, 0.006)
    # Ankle boss
    p.tube((s * 0.405, 0.030, 0.270), (s * 0.462, 0.030, 0.270), [0.088, 0.088, 0.070], 12, R, stops=[0, 0.65, 1], paint={"end": G})
    chip(p, mirror(s, [(0.215, -0.178, 0.612), (0.262, -0.178, 0.612), (0.238, -0.179, 0.594)]), (0, -1, 0.045), X)


def build_foot(p, s):
    ax, ay, az = ANKLE
    p.tube((s * (ax - 0.125), ay, az), (s * (ax + 0.125), ay, az), [0.058, 0.078, 0.078, 0.058], 10, G)
    x = s * (ax + 0.006)
    p.loft([((x, 0.215, 0.044), 0.21, 0.088, 0.016), ((x, 0.160, 0.044), 0.275, 0.088, 0.016), ((x, -0.200, 0.044), 0.320, 0.088, 0.016), ((x, -0.345, 0.040), 0.270, 0.080, 0.016), ((x, -0.380, 0.034), 0.20, 0.066, 0.016)], G, "y")
    p.loft([((x, 0.185, 0.125), 0.17, 0.12, 0.03), ((x, 0.130, 0.140), 0.235, 0.165, 0.04), ((x, -0.065, 0.146), 0.262, 0.178, 0.05), ((x, -0.200, 0.112), 0.272, 0.116, 0.035), ((x, -0.235, 0.098), 0.260, 0.085, 0.025)], R, "y", paint={"start": G})
    p.loft([((x, -0.212, 0.104), 0.298, 0.096, 0.03), ((x, -0.310, 0.092), 0.266, 0.076, 0.028), ((x, -0.360, 0.076), 0.190, 0.046, 0.016)], R, "y")
    p.slab([(x + s * 0.122, -0.125, 0.098), (x + s * 0.122, 0.125, 0.098), (x + s * 0.106, 0.085, 0.204), (x + s * 0.106, -0.050, 0.204)], (s, 0, 0.1), 0.028, R)
    chip(p, [(x - 0.060, -0.330, 0.1230), (x + 0.010, -0.330, 0.1230), (x - 0.015, -0.306, 0.1310)], (0, -0.33, 1), X)


def build_rifle(p, to_hand):
    """Heavy Rivet Rifle: twin barrels in a long red shroud. Modelled aiming along -Y, then turned to follow the hanging forearm."""
    p.matrix = to_hand
    p.loft([((0, 0.020, -0.090), 0.046, 0.064, 0.012), ((0, 0.0, 0.065), 0.046, 0.070, 0.012)], G)
    z = 0.130
    p.loft([((0, 0.240, z), 0.070, 0.105, 0.016), ((0, 0.205, z), 0.110, 0.150, 0.024), ((0, -0.270, z), 0.110, 0.150, 0.024), ((0, -0.300, z), 0.090, 0.120, 0.020)], G, "y")
    p.loft([((0, 0.220, z - 0.010), 0.060, 0.080, 0.012), ((0, 0.400, z - 0.030), 0.060, 0.130, 0.012), ((0, 0.425, z - 0.030), 0.050, 0.110, 0.010)], R, "y")
    p.loft([((0, -0.285, z + 0.006), 0.104, 0.132, 0.022), ((0, -0.590, z + 0.006), 0.092, 0.112, 0.022), ((0, -0.620, z + 0.006), 0.072, 0.086, 0.016)], R, "y")
    for x in (-0.026, 0.026):
        muzzle(p, (x, -0.600, z + 0.004), (x, -0.860, z + 0.004), 0.021, M, B, 8, radii=[1.0, 1.0, 1.25, 1.25], stops=[0, 0.58, 0.62, 1.0])
    # Receiver cover, sight and fore grip
    p.loft([((0, 0.160, z + 0.095), 0.060, 0.050, 0.012), ((0, -0.220, z + 0.095), 0.060, 0.050, 0.012)], R, "y")
    p.loft([((0, 0.060, z + 0.145), 0.044, 0.056, 0.010), ((0, -0.110, z + 0.145), 0.044, 0.056, 0.010)], G, "y", paint={"end": E})
    p.block((0, -0.420, z - 0.075), (0.050, 0.140, 0.040), G, 0.008)
    for s in (1, -1):
        p.slab(mirror(s, [(0.052, 0.170, z + 0.050), (0.052, 0.170, z - 0.030), (0.052, -0.215, z - 0.030), (0.052, -0.250, z + 0.050)]), (s, 0, 0), 0.016, R, 0.006)
        for k in range(3):  # shroud slots
            y = -0.350 - 0.078 * k
            p.slab(mirror(s, [(0.047 - 0.003 * k, y, z + 0.026), (0.047 - 0.003 * k, y - 0.048, z + 0.026), (0.047 - 0.003 * k, y - 0.048, z - 0.006), (0.047 - 0.003 * k, y, z - 0.006)]), (s, 0, 0), 0.010, B, 0.002)
    p.matrix = Matrix.Identity(4)


def build_drum(p, to_hand):
    """Cylindrical drum under the receiver."""
    p.matrix = to_hand
    y, z = -0.190, -0.050
    p.block((0, y, z + 0.100), (0.060, 0.090, 0.060), G, 0.008)
    p.tube((-0.085, y, z), (0.085, y, z), [0.092, 0.106, 0.106, 0.094, 0.106, 0.106, 0.092], 12, M, stops=[0, 0.08, 0.42, 0.50, 0.58, 0.92, 1], paint={2: G, 3: G, "start": G, "end": G})
    for s in (1, -1):
        p.tube((s * 0.080, y, z), (s * 0.100, y, z), [0.040, 0.032], 8, M)
    p.matrix = Matrix.Identity(4)


def build_saw_gauntlet(p):
    """Motor housing on the outside of the left forearm with a fork that carries the blade past the fist."""
    hx, hy, hz = SAW_HUB
    p.slab([(0.768, -0.095, 1.445), (0.768, 0.105, 1.445), (0.780, 0.100, 1.190), (0.780, -0.105, 1.190)], (1, 0, 0), 0.055, G, 0.014)
    for k in range(4):  # cooling ribs
        z = 1.415 - k * 0.058
        p.slab([(0.815, 0.020, z), (0.815, 0.112, z), (0.817, 0.112, z - 0.034), (0.817, 0.020, z - 0.034)], (1, 0, 0), 0.030, M, 0.006)
    # Two arms, one each side of the blade
    for x0, x1 in ((0.790, 0.826), (0.864, 0.900)):
        prism(p, [(hy - 0.050, 1.330), (hy + 0.050, 1.330), (hy + 0.062, hz + 0.100), (hy + 0.046, hz - 0.042), (hy, hz - 0.062), (hy - 0.046, hz - 0.042), (hy - 0.062, hz + 0.100)], x0, x1, R)
    p.loft([((0.846, hy, 1.285), 0.112, 0.110, 0.016), ((0.846, hy, 1.385), 0.112, 0.110, 0.016)], R)
    p.tube((0.782, hy, hz), (0.912, hy, hz), [0.044, 0.044], 10, G)
    p.tube((0.898, hy, hz), (0.922, hy, hz), [0.056, 0.044], 10, R, paint={"end": X})


def build_saw(p, radius, thick, teeth):
    """Circular blade in the YZ plane, centred on its pivot, with bright raked teeth."""
    cx, cy, cz = p.origin
    points, faces, mats = [], [], []
    for x in (cx - thick / 2, cx + thick / 2):
        for r, turn in ((0.86 * radius, 0.0), (radius, 0.16)):
            for i in range(teeth):
                a = 2 * math.pi * (i + turn) / teeth
                points.append((x, cy + r * math.sin(a), cz + r * math.cos(a)))
    n = teeth
    for base in (0, 2 * n):
        for face in kit.strip_cap(n):
            faces.append(tuple(base + k for k in face))
            mats.append(M)
        for i in range(n):
            faces.append((base + i, base + n + i, base + (i + 1) % n))
            mats.append(X)
    for i in range(n):
        j = (i + 1) % n
        faces += [(i, n + i, 3 * n + i, 2 * n + i), (n + i, j, 2 * n + j, 3 * n + i)]
        mats += [X, X]
    p.add(points, faces, mats)
    for s in (1, -1):
        p.tube((cx, cy, cz), (cx + s * thick * 1.1, cy, cz), [0.36 * radius, 0.32 * radius], 14, G)


def build_grapple(torso, parts):
    """Hook launcher over the left shoulder: launcher and spool, a cable that can stretch along its length, and the hook."""
    launcher = Part("GrappleLauncher", (0.545, 0.150, 2.290), torso)
    x, y, z = launcher.origin
    launcher.loft([((0.330, 0.190, 2.000), 0.10, 0.10, 0.02), ((0.360, 0.235, 2.180), 0.10, 0.09, 0.02), ((0.440, 0.215, 2.255), 0.11, 0.09, 0.02), ((x, y + 0.03, z - 0.030), 0.11, 0.10, 0.02)], G)
    launcher.loft([((x, y + 0.120, z), 0.110, 0.110, 0.02), ((x, y + 0.090, z), 0.150, 0.150, 0.03), ((x, y - 0.110, z), 0.150, 0.150, 0.03), ((x, y - 0.140, z), 0.115, 0.115, 0.02)], G, "y")
    muzzle(launcher, (x, y - 0.120, z), (x, y - 0.220, z), 0.058, M, B, 10)
    spool = Part("CableSpool", (x, y + 0.045, z + 0.120), launcher)
    sx, sy, sz = spool.origin
    spool.tube((sx - 0.090, sy, sz), (sx + 0.090, sy, sz), [0.085, 0.085, 0.056, 0.056, 0.085, 0.085], 12, M, stops=[0, 0.16, 0.18, 0.82, 0.84, 1], paint={2: B, "start": R, "end": R})
    cable = Part("GrappleCable", (x, y - 0.150, z), launcher)
    cable.tube((x, y - 0.150, z), (x, y - 0.290, z), [0.014, 0.014], 6, B)
    hook = Part("GrappleHook", (x, y - 0.270, z), launcher)
    hy = y - 0.270
    hook.tube((x, hy + 0.010, z), (x, hy - 0.080, z), [0.034, 0.046, 0.046, 0.030], 8, M, stops=[0, 0.3, 0.8, 1])
    for k in range(3):  # three curled claws
        a = math.radians(90 + 120 * k)
        out = Vector((math.cos(a), 0, math.sin(a)))
        wide = Vector((-math.sin(a), 0, math.cos(a))) * 0.014
        centre = Vector((x, hy, z))
        spine = [(0.030, -0.040, 0.026), (0.105, -0.075, 0.024), (0.120, -0.150, 0.020), (0.055, -0.215, 0.006)]
        points = []
        for (r, along, thick), (dr, da) in zip(spine, ((0, 1), (0.7, 0.7), (1, 0), (0.8, -0.6))):
            mid, push = centre + out * r + Vector((0, along, 0)), (out * dr + Vector((0, da, 0))) * (thick / 2)
            points += [mid - push - wide, mid - push + wide, mid + push + wide, mid + push - wide]
        faces = [(4 * b + i, 4 * b + (i + 1) % 4, 4 * b + 4 + (i + 1) % 4, 4 * b + 4 + i) for b in range(3) for i in range(4)]
        hook.add(points, faces + [(0, 1, 2, 3), (12, 13, 14, 15)], X)
    parts += [launcher, spool, cable, hook]


# ---------------------------------------------------------------- heavy wrecking rig

def build_rig(root, materials, collection):
    body = Part("Body", (0, 0, 0), root)
    build_rig_body(body)
    parts = [body] + truck.six_wheels(root, AXLE_ROWS, WHEEL_TRACK, WHEEL_RADIUS, WHEEL_WIDTH, (B, R, G, M), sides=16)
    plow = Part("Plow", (0, -2.02, 0.480), root)
    build_plow(plow)
    sprayer = Part("ScrapSprayer", (-1.030, 0.020, 1.300), root)
    build_scrap_sprayer(sprayer)
    grapple = Part("WinchGrapple", (0, -2.06, 0.800), root)
    x, y, z = grapple.origin
    grapple.tube((x, y + 0.10, z), (x, y - 0.06, z), [0.085, 0.085, 0.065], 12, G, stops=[0, 0.8, 1])
    grapple.tube((x, y - 0.04, z), (x, y - 0.12, z), [0.105, 0.105, 0.080], 12, M, stops=[0, 0.7, 1], paint={"end": B})
    base = Part("CraneBase", CRANE_PIVOT, root)
    build_crane_base(base)
    boom = Part("CraneBoom", BOOM_FOOT, base)
    build_crane_boom(boom)
    arm = Part("CraneArm", ELBOW_JOINT, boom)
    build_crane_arm(arm)
    saw = Part("CraneSaw", RIG_SAW, arm)
    build_saw(saw, RIG_SAW_RADIUS, 0.040, 22)
    parts += [plow, sprayer, grapple, base, boom, arm, saw]
    kit.stand_on_ground(parts)
    for part in parts:
        part.finish(materials, collection)


def build_rig_body(p):
    truck.chassis(p, -1.95, 2.45, AXLE_ROWS, WHEEL_RADIUS, 0.86, G)
    # Bonnet, tapering to an upright grille
    p.loft([((0, -2.020, 0.890), 0.94, 0.56, 0.06), ((0, -1.960, 0.895), 1.06, 0.64, 0.08), ((0, -1.240, 0.945), 1.44, 0.76, 0.09)], R, "y")
    p.slab([(-0.400, -2.000, 1.130), (0.400, -2.000, 1.130), (0.400, -2.000, 0.700), (-0.400, -2.000, 0.700)], (0, -1, 0), 0.075, M, 0.020)
    p.slab([(-0.335, -2.060, 1.085), (0.335, -2.060, 1.085), (0.335, -2.060, 0.745), (-0.335, -2.060, 0.745)], (0, -1, 0), 0.022, B, 0.006)
    for k in range(5):
        z = 1.050 - 0.065 * k
        p.slab([(-0.315, -2.078, z + 0.014), (0.315, -2.078, z + 0.014), (0.315, -2.078, z - 0.014), (-0.315, -2.078, z - 0.014)], (0, -1, 0), 0.016, M, 0.004)
    p.slab([(-0.200, -1.930, 1.205), (0.200, -1.930, 1.205), (0.290, -1.300, 1.318), (-0.290, -1.300, 1.318)], (0, -0.18, 1), 0.040, R, 0.016)
    p.loft([((-0.94, -2.000, 0.560), 0.24, 0.22, 0.04), ((0.94, -2.000, 0.560), 0.24, 0.22, 0.04)], G, "x")

    # Cab: upright box below, leaning greenhouse above
    def cab_half(z):
        return 0.86 - 0.16 * max(0.0, z - 1.28) / 0.6
    truck.taper(p, [(-1.320, 0.560), (-1.320, 1.280), (-0.420, 1.280), (-0.420, 0.560)], cab_half, R)
    truck.taper(p, [(-1.320, 1.270), (-1.120, 1.800), (-1.040, 1.880), (-0.420, 1.880), (-0.420, 1.270)], cab_half, R)
    p.slab([(-0.700, -1.300, 1.350), (-0.030, -1.300, 1.350), (-0.030, -1.142, 1.765), (-0.625, -1.142, 1.765)], (0, -0.936, 0.353), 0.022, L, 0.008)
    p.slab([(0.700, -1.300, 1.350), (0.030, -1.300, 1.350), (0.030, -1.142, 1.765), (0.625, -1.142, 1.765)], (0, -0.936, 0.353), 0.022, L, 0.008)
    p.slab([(-0.700, -1.150, 1.840), (0.700, -1.150, 1.840), (0.690, -0.980, 1.880), (-0.690, -0.980, 1.880)], (0, -0.6, 1), 0.050, R, 0.014)
    p.loft([((-0.20, -0.820, 1.905), 0.15, 0.06, 0.012), ((0.20, -0.820, 1.905), 0.15, 0.06, 0.012)], G, "x")
    for x in (-0.130, 0.130):
        p.tube((x, -0.820, 1.925), (x, -0.820, 2.030), [0.058, 0.058, 0.036], 10, E, stops=[0, 0.7, 1])
    # Equipment box behind the cab
    p.loft([((0, 0.000, 0.980), 1.86, 0.84, 0.04), ((0, 0.000, 1.740), 1.86, 0.84, 0.04), ((0, 0.000, 1.820), 1.70, 0.72, 0.05)], R)
    # Deck, rear power unit and tail
    p.loft([((0, 0.400, 0.960), 1.70, 0.20, 0.03), ((0, 2.480, 0.960), 1.70, 0.20, 0.03)], R, "y")
    p.loft([((0, 2.470, 0.720), 1.90, 0.40, 0.04), ((0, 2.600, 0.720), 1.86, 0.34, 0.04)], R, "y")
    p.slab([(-0.62, 2.595, 0.600), (0.62, 2.595, 0.600), (0.62, 2.595, 0.740), (-0.62, 2.595, 0.740)], (0, 1, 0), 0.040, G, 0.010)
    for s in (1, -1):
        p.loft([((s * 0.56, 1.660, 1.060), 0.50, 0.96, 0.04), ((s * 0.56, 1.660, 1.280), 0.50, 0.96, 0.05), ((s * 0.56, 1.680, 1.380), 0.36, 0.72, 0.05)], R)
        for k in range(3):
            y = 1.420 + 0.170 * k
            p.slab([(s * 0.56 - 0.13, y, 1.376), (s * 0.56 + 0.13, y, 1.376), (s * 0.56 + 0.13, y + 0.085, 1.376), (s * 0.56 - 0.13, y + 0.085, 1.376)], (0, 0, 1), 0.024, B, 0.006)
        # Mudguards
        truck.fender(p, s * 0.72, s * 1.190, truck.arch_path(AXLE_ROWS[0], AXLE_ROWS[0], 0.620, 1.000, 0.600), 0.055, R)
        truck.fender(p, s * 0.74, s * 1.190, truck.arch_path(AXLE_ROWS[1], AXLE_ROWS[2], 0.600, 0.980, 0.620), 0.055, R)
        # Headlights in the front corners
        p.loft([((s * 0.790, -1.700, 0.860), 0.44, 0.34, 0.05), ((s * 0.760, -1.930, 0.850), 0.38, 0.28, 0.05)], R, "y")
        for dx in (-0.085, 0.085):
            p.slab([(s * 0.760 + dx - 0.066, -1.925, 0.935), (s * 0.760 + dx + 0.066, -1.925, 0.935), (s * 0.760 + dx + 0.066, -1.925, 0.800), (s * 0.760 + dx - 0.066, -1.925, 0.800)], (0, -1, 0), 0.030, H, 0.008)
        # Side glass, door seam, handle and mirror
        p.slab(mirror(s, [(0.845, -1.190, 1.330), (0.845, -0.560, 1.330), (0.722, -0.560, 1.780), (0.722, -1.040, 1.780)]), (s, 0, 0.27), 0.022, L, 0.008)
        p.slab(mirror(s, [(0.858, -0.680, 1.215), (0.858, -0.560, 1.215), (0.858, -0.560, 1.180), (0.858, -0.680, 1.180)]), (s, 0, 0), 0.026, G, 0.005)
        truck.mirrors(p, s, -1.200, 1.480, 0.900, G, X)
        # Warning panels: equipment box and side locker
        hazard(p, mirror(s, [(0.925, -0.345, 1.690), (0.925, 0.345, 1.690), (0.925, 0.345, 1.075), (0.925, -0.345, 1.075)]), (s, 0, 0), 0.026, Y, B, 0.095, lean=s)
        p.loft([((s * 0.870, 0.020, 0.420), 0.34, 0.74, 0.03), ((s * 0.870, 0.020, 0.990), 0.34, 0.66, 0.03)], G)
        hazard(p, mirror(s, [(1.035, -0.270, 0.790), (1.035, 0.250, 0.790), (1.035, 0.250, 0.490), (1.035, -0.270, 0.490)]), (s, 0, 0), 0.022, Y, B, 0.080, lean=s)
        # Twin stacks behind the cab, tail lights
        muzzle(p, (s * 0.700, -0.220, 1.790), (s * 0.700, -0.220, 2.200), 0.058, M, B, 10, radii=[1.25, 1.25, 1.0, 1.0], stops=[0, 0.45, 0.48, 1.0])
        p.slab(mirror(s, [(0.700, 2.598, 0.840), (0.880, 2.598, 0.840), (0.880, 2.598, 0.760), (0.700, 2.598, 0.760)]), (0, 1, 0), 0.026, E, 0.006)


def build_plow(p):
    """Wide V blade that curls forward at the top and bottom."""
    for s in (1, -1):
        rows = ((0.700, -2.220, 0.16), (0.560, -2.140, 0.0), (0.300, -2.200, 0.0), (0.060, -2.420, 0.0))
        points = []
        for thick in (0.0, 0.055):
            for z, y, _ in rows:
                for x, back in ((0.0, 0.0), (1.180, 0.0)):
                    sweep = -0.150 if x == 0.0 else 0.0  # the middle leads
                    points.append((s * x, y + sweep + thick, z + (0.050 if x and z > 0.6 else 0.0)))
        n = len(rows)
        faces, mats = [], []
        for base in (0, 2 * n):
            for i in range(n - 1):
                faces.append((base + 2 * i, base + 2 * i + 1, base + 2 * i + 3, base + 2 * i + 2))
                mats.append(R if i < n - 2 or base else G)
        for i in range(n - 1):
            for k in (0, 1):
                faces.append((2 * i + k, 2 * i + 2 + k, 2 * n + 2 * i + 2 + k, 2 * n + 2 * i + k))
                mats.append(R)
        for i in (0, n - 1):
            faces.append((2 * i, 2 * i + 1, 2 * n + 2 * i + 1, 2 * n + 2 * i))
            mats.append(M if i else R)
        p.add(points, faces, mats)
        # Warning stripes and a bright cutting edge
        for k in range(4):
            x = 0.170 + 0.270 * k

            def on(xx, z, y):
                return (s * xx, y - 0.150 * (1 - xx / 1.180) - 0.006, z)
            p.slab([on(x + 0.080, 0.545, -2.140), on(x + 0.190, 0.545, -2.140), on(x + 0.110, 0.305, -2.200), on(x, 0.305, -2.200)], (0, -1, 0.2), 0.012, B, 0.003)
        p.slab([(0, -2.575, 0.075), (s * 1.180, -2.425, 0.075), (s * 1.180, -2.425, 0.000), (0, -2.575, 0.000)], (s * 0.127, -1, 0), 0.030, X, 0.006)
        truck.beam(p, (s * 0.45, -1.900, 0.480), (s * 0.45, -2.160, 0.420), (0.12, 0.14), (0.12, 0.14), G)


def build_scrap_sprayer(p):
    """Four-barrel Scrap Sprayer on a swivel, right side of the equipment box. It fires forward."""
    x, y, z = p.origin
    p.tube((x + 0.110, y, z), (x - 0.020, y, z), [0.110, 0.090], 10, G)
    x -= 0.090
    p.loft([((x, y + 0.300, z), 0.150, 0.180, 0.03), ((x, y + 0.250, z), 0.210, 0.250, 0.04), ((x, y - 0.200, z), 0.210, 0.250, 0.04), ((x, y - 0.260, z), 0.170, 0.200, 0.03)], G, "y")
    for dx in (-0.045, 0.045):
        for dz in (-0.055, 0.055):
            muzzle(p, (x + dx, y - 0.240, z + dz), (x + dx, y - 0.620, z + dz), 0.034, M, B, 8)
    p.slab([(x - 0.090, y - 0.440, z + 0.100), (x + 0.090, y - 0.440, z + 0.100), (x + 0.090, y - 0.440, z - 0.100), (x - 0.090, y - 0.440, z - 0.100)], (0, -1, 0), 0.050, G, 0.010)
    p.loft([((x, y + 0.080, z + 0.115), 0.15, 0.24, 0.03), ((x, y + 0.080, z + 0.250), 0.20, 0.30, 0.03)], R)


def build_crane_base(p):
    x, y, z = p.origin
    p.tube((0, y, DECK - 0.02), (0, y, DECK + 0.090), [0.340, 0.320], 14, G)
    p.loft([((0, y, DECK + 0.070), 0.50, 0.56, 0.06), ((0, y, 1.420), 0.44, 0.50, 0.06)], R)
    for s in (1, -1):
        prism(p, [(y - 0.220, 1.360), (y + 0.220, 1.360), (y + 0.120, 1.900), (y + 0.040, 1.985), (y - 0.080, 1.985), (y - 0.150, 1.900)], s * 0.150, s * 0.215, R)
    p.tube((-0.245, BOOM_FOOT[1], BOOM_FOOT[2]), (0.245, BOOM_FOOT[1], BOOM_FOOT[2]), [0.095, 0.095], 12, G)


def build_crane_boom(p):
    a, b = Vector(BOOM_FOOT), Vector(ELBOW_JOINT)
    along = (b - a).normalized()
    truck.beam(p, a - along * 0.14, a + along * 0.34, (0.20, 0.24), (0.24, 0.30), R, 0.03)
    truck.beam(p, a + along * 0.30, b - along * 0.10, (0.21, 0.27), (0.17, 0.20), R, 0.03)
    for t in (0.34, 0.66):
        truck.beam(p, a.lerp(b, t), a.lerp(b, t) + along * 0.060, (0.25, 0.30), (0.25, 0.30), G, 0.03)
    for s in (1, -1):
        prism(p, [(b.y - 0.220, b.z - 0.120), (b.y - 0.220, b.z + 0.060), (b.y - 0.050, b.z + 0.105), (b.y + 0.080, b.z + 0.060), (b.y + 0.080, b.z - 0.070), (b.y - 0.040, b.z - 0.120)], s * 0.085, s * 0.125, R)
        truck.strut(p, (s * 0.170, 1.000, 1.500), (s * 0.170, 1.560, 1.930), 0.042, G, X)
    p.tube((-0.150, b.y, b.z), (0.150, b.y, b.z), [0.070, 0.070], 10, G)


def build_crane_arm(p):
    a, b = Vector(ELBOW_JOINT), Vector(RIG_SAW)
    along = (b - a).normalized()
    truck.beam(p, a - along * 0.06, a + along * 0.68, (0.150, 0.20), (0.150, 0.20), R, 0.03)
    truck.beam(p, a + along * 0.30, a + along * 0.36, (0.18, 0.24), (0.18, 0.24), G, 0.03)
    truck.beam(p, a + along * 0.64, a + along * 0.76, (0.24, 0.20), (0.24, 0.20), G, 0.03)
    for s in (1, -1):
        side = Vector((s * 0.085, 0, 0))
        truck.beam(p, a + along * 0.70 + side, b + along * 0.08 + side, (0.050, 0.150), (0.050, 0.120), R, 0.012)
    p.tube((-0.135, b.y, b.z), (0.135, b.y, b.z), [0.060, 0.060], 10, G, paint={"start": X, "end": X})
    truck.strut(p, (0, 1.500, 2.180), a + along * 0.42 + Vector((0, 0.100, 0.080)), 0.036, G, X)


if __name__ == "__main__":
    kit.run("Grindstone", COLORS, build_robot, build_rig, ROBOT_POSE, preview_shots("grindstone", ROBOT_HEIGHT, "wrecking-rig", (0, 0.25, 1.00), 16.2, side=1, back_off=3.1), alt_offset=4.6)
