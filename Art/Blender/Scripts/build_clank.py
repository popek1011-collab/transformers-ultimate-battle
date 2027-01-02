"""Build Clank (medic robot + ambulance) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_clank.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
His sheet draws the same armour as Kestrel's on the limbs and helmet, so those parts come from build_kestrel.py.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, curve, mirror  # noqa: E402
import build_kestrel as lean  # noqa: E402
from mech_parts import chip, muzzle, plus, preview_shots, shell  # noqa: E402
from mathutils import Matrix  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). The first four must stay in Kestrel's order. The last five are extra
    "White": ((0.91, 0.91, 0.90), 0),
    "Emergency_Red": ((0.62, 0.08, 0.15), 0),
    "Charcoal": ((0.24, 0.26, 0.31), 0),
    "Cyan_Emissive": ((0.00, 0.78, 0.90), 1.0),
    "Amber_Emissive": ((1.00, 0.48, 0.04), 1.0),
    "Siren_Blue": ((0.05, 0.28, 0.95), 0.8),
    "Siren_Red": ((0.92, 0.06, 0.08), 0.8),
    "Heal_Emissive": ((0.10, 0.90, 0.62), 1.0),
    "Rubber": ((0.075, 0.08, 0.095), 0),
    "Glass": ((0.10, 0.15, 0.20), 0),
    "Worn_Metal": ((0.50, 0.53, 0.58), 0),
    "Medic_Green": ((0.05, 0.56, 0.27), 0),
}
W, R, S, C, A, U, E, H, T, L, X, M = range(12)
PLUS = M  # colour of every medic plus. Never red: a red cross on white is a legally protected emblem

ROBOT_HEIGHT = 4.40  # sole to helmet fin tip

VAN_LENGTH = 4.90
WHEEL_RADIUS = 0.385
WHEEL_WIDTH = 0.27
WHEEL_TRACK = 0.835
FRONT_AXLE = 0.95  # distance back from the nose
REAR_AXLE = 3.72
ARCH_RADIUS = 0.445
BOX_START = 1.62
CAB_HALF, BOX_HALF = 0.96, 1.01
ROOF = 2.24

ROBOT_POSE = {
    "Torso": (2, 0, 8), "Head": (0, 0, -6), "Arm_R": (-24, 13, -10), "Forearm_R": (-56, 0, 6), "Arm_L": (6, -14, 0), "Forearm_L": (-22, 0, 8),
    "Leg_L": (-10, -8, 0), "Shin_L": (13, 2, 0), "Leg_R": (7, 8, 0), "Shin_R": (4, -2, 0),
}


# ---------------------------------------------------------------- robot

def build_robot(root, materials, collection):
    pelvis = Part("Pelvis", (0, 0, 1.43), root)
    lean.build_pelvis(pelvis)
    torso = Part("Torso", lean.WAIST, pelvis)
    build_torso(torso)
    pack = Part("MedicPack", (0, 0.170, 1.92), torso)
    build_medic_pack(pack)
    head = Part("Head", lean.NECK, torso)
    lean.build_head(head)
    parts = [pelvis, torso, pack, head]
    for s, tag, light in ((1, "L", U), (-1, "R", E)):
        def part(name, joint, parent):
            made = Part(name + "_" + tag, (joint[0] * s, joint[1], joint[2]), parent)
            parts.append(made)
            return made
        siren = part("Siren", (0.150, 0.235, 2.165), pack)
        x, y, z = siren.origin
        siren.tube((x, y, z - 0.030), (x, y, z + 0.022), [0.046, 0.046, 0.038], 12, S)
        siren.tube((x, y, z + 0.015), (x, y, z + 0.105), [0.036, 0.036, 0.022], 12, light, stops=[0, 0.7, 1])
        arm = part("Arm", lean.SHOULDER, torso)
        lean.build_arm(arm, s)
        forearm = part("Forearm", lean.ELBOW, arm)
        lean.build_forearm(forearm, s)
        hand = part("Hand", lean.WRIST, forearm)
        grip = kit.build_fist(hand, lean.WRIST, s, 1.05, S, W)
        leg = part("Leg", lean.HIP, pelvis)
        lean.build_thigh(leg, s)
        shin = part("Shin", lean.KNEE, leg)
        lean.build_shin(shin, s)
        foot = part("Foot", lean.ANKLE, shin)
        lean.build_foot(foot, s)
        gun = Part("HealBeamProjector" if s < 0 else "SidearmPistol", grip, hand)
        (build_projector if s < 0 else build_pistol)(gun, grip)
        parts.append(gun)
        chip(arm, mirror(s, [(0.420, -0.137, 2.170), (0.470, -0.139, 2.168), (0.448, -0.139, 2.146)]), (0, -1, 0), X)
        chip(shin, mirror(s, [(0.225, -0.123, 0.520), (0.240, -0.123, 0.500), (0.228, -0.123, 0.455)]), (0, -1, 0), X)
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_torso(p):
    p.loft([((0, 0, 1.49), 0.21, 0.16, 0.05), ((0, 0, 1.55), 0.19, 0.145, 0.045), ((0, 0, 1.63), 0.21, 0.16, 0.05), ((0, 0, 1.73), 0.29, 0.20, 0.06)], S)
    for z in (1.550, 1.598, 1.646):
        p.slab([(-0.060, -0.068, z), (0.060, -0.068, z), (0.070, -0.068, z + 0.034), (-0.070, -0.068, z + 0.034)], (0, -1, 0), 0.030, S, 0.006)
    p.loft([((0, 0.005, 1.68), 0.27, 0.21, 0.06), ((0, 0, 1.79), 0.42, 0.29, 0.08), ((0, 0, 1.94), 0.53, 0.32, 0.09),
            ((0, 0.01, 2.055), 0.49, 0.28, 0.08), ((0, 0.02, 2.11), 0.31, 0.20, 0.06)], S)
    # One flat breastplate, so the plus reads clearly
    p.slab([(-0.105, -0.130, 2.090), (0.105, -0.130, 2.090), (0.150, -0.135, 1.985), (0.120, -0.140, 1.860), (0.0, -0.140, 1.800), (-0.120, -0.140, 1.860), (-0.150, -0.135, 1.985)], (0, -1, 0.06), 0.095, W, 0.018)
    plus(p, (0, -0.229, 1.968), (1, 0, 0), (0, -0.06, 1), 0.125, 0.042, 0.014, PLUS)
    p.slab([(-0.085, -0.115, 1.845), (0.085, -0.115, 1.845), (0.060, -0.110, 1.740), (0.0, -0.110, 1.690), (-0.060, -0.110, 1.740)], (0, -1, -0.10), 0.075, W, 0.016)
    for s in (1, -1):
        p.slab(mirror(s, [(0.112, -0.125, 2.086), (0.230, -0.115, 2.050), (0.245, -0.120, 1.930), (0.160, -0.128, 1.900), (0.156, -0.130, 1.985)]), (s * 0.12, -1, 0.10), 0.070, W, 0.016)
        p.slab(mirror(s, [(0.128, -0.125, 1.885), (0.238, -0.118, 1.915), (0.205, -0.105, 1.785), (0.105, -0.110, 1.755)]), (s * 0.10, -1, 0), 0.055, W, 0.012)
        for k in range(2):  # amber marker bars in the side vents
            z = 1.866 - k * 0.042
            p.slab(mirror(s, [(0.138 - k * 0.006, -0.178, z), (0.214 - k * 0.006, -0.172, z + 0.018), (0.208 - k * 0.006, -0.172, z - 0.006), (0.134 - k * 0.006, -0.178, z - 0.023)]), (s * 0.10, -1, 0), 0.014, A if k == 0 else S, 0.003)
        p.slab(mirror(s, [(0.070, -0.120, 2.090), (0.150, -0.095, 2.090), (0.155, 0.10, 2.090), (0.080, 0.12, 2.090)]), (s * 0.30, 0, 1), 0.050, W)
        p.slab(mirror(s, [(0.080, -0.115, 2.128), (0.108, -0.110, 2.134), (0.115, 0.09, 2.134), (0.090, 0.10, 2.128)]), (s * 0.30, 0, 1), 0.022, R, 0.006)
        p.slab(mirror(s, [(0.218, -0.07, 1.91), (0.218, 0.07, 1.91), (0.178, 0.055, 1.785), (0.178, -0.055, 1.785)]), (s, 0, -0.3), 0.030, S)
    p.loft([((0, 0.110, 1.66), 0.12, 0.08, 0.02), ((0, 0.140, 1.78), 0.24, 0.10, 0.03), ((0, 0.140, 2.02), 0.26, 0.10, 0.03), ((0, 0.120, 2.09), 0.18, 0.08, 0.02)], S)
    p.tube((0, 0.015, 2.08), (0, 0.005, 2.20), [0.062, 0.053, 0.055], 10, S)


def build_medic_pack(p):
    """Armoured backpack: two white tanks either side of a charcoal core. No wings or thrusters."""
    p.loft([((0, 0.215, 1.665), 0.13, 0.12, 0.03), ((0, 0.245, 1.720), 0.20, 0.19, 0.04), ((0, 0.250, 2.060), 0.22, 0.20, 0.04), ((0, 0.235, 2.130), 0.16, 0.14, 0.03)], S)
    p.slab([(-0.050, 0.345, 2.080), (0.050, 0.345, 2.080), (0.062, 0.348, 1.960), (0.030, 0.342, 1.780), (-0.030, 0.342, 1.780), (-0.062, 0.348, 1.960)], (0, 1, 0), 0.034, W, 0.01)
    plus(p, (0, 0.380, 1.985), (-1, 0, 0), (0, 0, 1), 0.080, 0.027, 0.012, PLUS)
    for s in (1, -1):
        x = s * 0.168
        p.loft([((x, 0.235, 1.655), 0.09, 0.12, 0.03), ((x, 0.250, 1.700), 0.155, 0.20, 0.045), ((x, 0.255, 2.075), 0.165, 0.21, 0.045), ((x, 0.240, 2.145), 0.11, 0.14, 0.035)], W)
        for z in (1.770, 1.985):
            p.loft([((x, 0.255, z - 0.020), 0.178, 0.222, 0.048), ((x, 0.255, z + 0.020), 0.178, 0.222, 0.048)], S)
        p.slab([(x - 0.040, 0.360, 1.950), (x + 0.040, 0.360, 1.950), (x + 0.040, 0.360, 1.806), (x - 0.040, 0.360, 1.806)], (0, 1, 0), 0.016, R, 0.006)


def build_projector(p, grip):
    """Heal beam projector with an amber beacon. Modelled aiming along -Y, then turned to follow the hanging forearm."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.018, -0.070), 0.036, 0.052, 0.010), ((0, 0.0, 0.055), 0.036, 0.058, 0.010)], S)
    z = 0.110
    p.loft([((0, 0.150, z), 0.070, 0.085, 0.020), ((0, 0.115, z), 0.105, 0.125, 0.028), ((0, -0.090, z), 0.105, 0.125, 0.028), ((0, -0.120, z), 0.085, 0.100, 0.022)], S, "y")
    muzzle(p, (0, -0.105, z), (0, -0.400, z), 0.078, W, S, 14, radii=[0.72, 1.0, 1.0, 0.86, 0.86], stops=[0, 0.12, 0.72, 0.80, 1.0], lip=1.05)
    p.tube((0, -0.340, z), (0, -0.408, z), [0.046, 0.052, 0.036], 14, H, stops=[0, 0.8, 1])
    for y in (-0.180, -0.245):
        p.tube((0, y + 0.014, z), (0, y - 0.014, z), [0.084, 0.084], 14, R)
    p.block((0, 0.030, z + 0.076), (0.060, 0.080, 0.040), S, 0.008)
    p.tube((0, 0.030, z + 0.090), (0, 0.030, z + 0.112), [0.034, 0.034], 12, S)
    p.tube((0, 0.030, z + 0.108), (0, 0.030, z + 0.180), [0.030, 0.030, 0.018], 12, A, stops=[0, 0.7, 1])
    p.matrix = Matrix.Identity(4)


def build_pistol(p, grip):
    """Small sidearm, held in the left hand."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.018, -0.070), 0.032, 0.048, 0.008), ((0, 0.0, 0.050), 0.032, 0.052, 0.008)], S)
    z = 0.082
    p.loft([((0, 0.060, z), 0.040, 0.050, 0.010), ((0, 0.040, z), 0.052, 0.070, 0.012), ((0, -0.150, z), 0.052, 0.070, 0.012), ((0, -0.170, z), 0.040, 0.054, 0.010)], S, "y")
    muzzle(p, (0, -0.160, z + 0.006), (0, -0.245, z + 0.006), 0.021, S, T, 8)
    for s in (1, -1):
        p.slab(mirror(s, [(0.024, 0.020, z + 0.022), (0.024, 0.020, z - 0.012), (0.024, -0.120, z - 0.012), (0.024, -0.135, z + 0.022)]), (s, 0, 0), 0.008, W, 0.003)
    p.matrix = Matrix.Identity(4)


# ---------------------------------------------------------------- ambulance

SILL = curve([(0, 0.34), (0.30, 0.27), (1.5, 0.26), (4.4, 0.27), (4.9, 0.34)])
CAB_TOP = curve([(0, 0.86), (0.05, 0.93), (0.20, 1.03), (0.74, 1.20), (1.38, 1.98), (1.50, 2.05), (1.70, 2.07)])


def van_y(u):
    return u - VAN_LENGTH / 2


def low_edge(u):
    z = SILL(u)
    for axle in (FRONT_AXLE, REAR_AXLE):
        d = abs(u - axle)
        if d < ARCH_RADIUS:
            z = max(z, WHEEL_RADIUS + math.sqrt(ARCH_RADIUS ** 2 - d * d))
    return z


def arch_stations(axle):
    return [axle + ARCH_RADIUS * math.sin(math.radians(a)) for a in (-90, -72, -48, -24, 0, 24, 48, 72, 90)]


def cab_row(u):
    low, top, y = low_edge(u), CAB_TOP(u), van_y(u)
    wide = CAB_HALF - 0.16 * max(0.0, 1 - u / 0.40) ** 2
    belt = min(1.16, top - 0.05)
    lean_in = wide - max(0.0, top - 1.16) * 0.15
    bow = 0.16 * max(0.0, 1 - u / 1.4)  # rounded nose and windscreen seen from above
    row = [(0, SILL(u)), (0.60, SILL(u)), (0.61, low), (wide - 0.03, low), (wide, low + 0.35 * (belt - low)), (wide, belt),
           (lean_in - 0.012, top - 0.045), (lean_in - 0.10, top), (0.40, top + 0.012), (0, top + 0.015)]
    return [(x, y + bow * (x / CAB_HALF) ** 2, z) for x, z in row]


def box_row(u):
    low, y = low_edge(u), van_y(u)
    inset = 0.03 if u > VAN_LENGTH - 0.01 or u < BOX_START + 0.01 else 0.0
    top = ROOF - inset
    wide = BOX_HALF - inset
    return [(x, y, z) for x, z in ((0, SILL(u)), (0.60, SILL(u)), (0.61, low), (wide - 0.03, low), (wide, low + 0.03), (wide, 1.20), (wide, top - 0.10), (wide - 0.09, top), (0.40, top + 0.010), (0, top + 0.014))]


def build_van(root, materials, collection):
    body = Part("Body", (0, 0, 0), root)
    build_van_body(body)
    parts = [body]
    for axle, end in ((FRONT_AXLE, "F"), (REAR_AXLE, "R")):
        for s, tag in ((1, "L"), (-1, "R")):
            wheel = Part("Wheel_" + end + tag, (s * WHEEL_TRACK, van_y(axle), WHEEL_RADIUS), root)
            kit.build_wheel(wheel, wheel.origin, s, WHEEL_RADIUS, WHEEL_WIDTH, 18, T, X, S, X)
            parts.append(wheel)
    bar = Part("LightBar", (0, van_y(1.52), 2.09), root)
    build_light_bar(bar)
    beacon = Part("Beacon", (0, van_y(4.55), ROOF), root)
    x, y, z = beacon.origin
    beacon.tube((x, y, z), (x, y, z + 0.050), [0.085, 0.085], 12, S)
    beacon.tube((x, y, z + 0.045), (x, y, z + 0.170), [0.070, 0.070, 0.042], 12, A, stops=[0, 0.7, 1])
    heal = Part("HealBeamLight", (0, van_y(-0.02), 0.735), root)
    x, y, z = heal.origin
    heal.tube((x, y + 0.09, z), (x, y - 0.030, z), [0.105, 0.105, 0.090], 14, S, stops=[0, 0.8, 1])
    heal.tube((x, y + 0.02, z), (x, y - 0.055, z), [0.074, 0.074, 0.046], 14, H, stops=[0, 0.75, 1])
    parts += [bar, beacon, heal]
    for part in parts:
        part.finish(materials, collection)


def build_van_body(p):
    cab = sorted([0.0, 0.05, 0.20, 0.48, 0.74, 1.40, 1.50, 1.70] + arch_stations(FRONT_AXLE)[1:-1])
    glass = (0.74, 1.38)

    def cab_paint(band, column):
        if band < 0:
            return W if column > 3 else S
        mid = (cab[band] + cab[band + 1]) / 2
        return S if column < 3 else L if column >= 7 and glass[0] < mid < glass[1] else W
    shell(p, cab, cab_row, cab_paint)
    box = sorted([BOX_START, BOX_START + 0.03, 2.40, VAN_LENGTH - 0.03, VAN_LENGTH] + arch_stations(REAR_AXLE))
    shell(p, box, box_row, lambda band, column: S if band >= 0 and column < 3 else W)
    nose = van_y(0)
    # Front: charcoal bumper and grille, green-lit headlights
    p.loft([((0, nose - 0.06, 0.440), 1.46, 0.16, 0.05), ((0, nose - 0.02, 0.440), 1.62, 0.25, 0.06), ((0, nose + 0.22, 0.440), 1.93, 0.25, 0.06), ((0, nose + 0.42, 0.440), 1.97, 0.22, 0.06)], S, "y")
    p.slab([(-0.43, nose + 0.05, 0.900), (0.43, nose + 0.05, 0.900), (0.36, nose + 0.03, 0.600), (-0.36, nose + 0.03, 0.600)], (0, -1, 0), 0.065, S, 0.014)
    for z in (0.655, 0.850):
        p.slab([(-0.37, nose - 0.010, z + 0.012), (0.37, nose - 0.010, z + 0.012), (0.37, nose - 0.010, z - 0.012), (-0.37, nose - 0.010, z - 0.012)], (0, -1, 0), 0.014, X, 0.003)
    p.slab([(-0.26, nose - 0.055, 0.480), (0.26, nose - 0.055, 0.480), (0.24, nose - 0.055, 0.400), (-0.24, nose - 0.055, 0.400)], (0, -1, 0), 0.018, T, 0.004)
    plus(p, (0, nose + 0.36, 1.103), (1, 0, 0), (0, 1, 0.30), 0.200, 0.066, 0.012, PLUS)
    for s in (1, -1):
        p.slab(mirror(s, [(0.470, nose + 0.050, 0.890), (0.800, nose + 0.190, 0.940), (0.815, nose + 0.190, 0.760), (0.500, nose + 0.050, 0.700)]), (s * 0.40, -1, 0), 0.050, S, 0.012)
        p.slab(mirror(s, [(0.505, nose + 0.010, 0.862), (0.770, nose + 0.120, 0.902), (0.782, nose + 0.120, 0.782), (0.528, nose + 0.010, 0.735)]), (s * 0.40, -1, 0), 0.030, H, 0.008)
        # Cab side glass and door
        p.slab(mirror(s, [(0.945, van_y(1.02), 1.200), (0.945, van_y(1.56), 1.200), (0.845, van_y(1.56), 1.880), (0.850, van_y(1.44), 1.880)]), (s, 0, 0.15), 0.022, L, 0.008)
        p.slab(mirror(s, [(0.952, van_y(1.38), 1.080), (0.952, van_y(1.52), 1.080), (0.952, van_y(1.52), 1.045), (0.952, van_y(1.38), 1.045)]), (s, 0, 0), 0.028, S, 0.005)
        # Mirrors
        p.loft([((s * 0.90, van_y(1.00), 1.260), 0.05, 0.05, 0.012), ((s * 1.05, van_y(0.98), 1.300), 0.05, 0.05, 0.012)], S, "x")
        p.loft([((s * 1.090, van_y(0.97), 1.180), 0.10, 0.09, 0.025), ((s * 1.095, van_y(0.97), 1.300), 0.13, 0.11, 0.030), ((s * 1.090, van_y(0.97), 1.460), 0.11, 0.09, 0.025)], S)
        # Red band, with the slanted breaks from the sheet
        p.slab(mirror(s, [(0.950, van_y(0.42), 1.015), (0.950, van_y(1.60), 1.015), (0.950, van_y(1.60), 0.895), (0.950, van_y(0.46), 0.895)]), (s, 0, 0), 0.018, R, 0.004)
        for u0, u1 in ((1.66, 3.78), (3.88, 3.96), (4.06, 4.14), (4.24, 4.86)):
            slant = 0.0 if u0 < 2 else 0.10
            end = 0.10 if u1 < 4.5 else 0.0
            p.slab(mirror(s, [(1.005, van_y(u0 + slant), 1.015), (1.005, van_y(u1 + end), 1.015), (1.005, van_y(u1), 0.895), (1.005, van_y(u0), 0.895)]), (s, 0, 0), 0.016, R, 0.004)
        plus(p, (s * 1.006, van_y(3.05), 1.560), (0, s, 0), (0, 0, 1), 0.520, 0.170, 0.018, PLUS)
        # Siren lamps along the roof line and a side door
        for u, light in ((1.88, E), (2.12, U), (4.38, U), (4.62, E)):
            p.slab(mirror(s, [(1.003, van_y(u - 0.10), 2.110), (1.003, van_y(u + 0.10), 2.110), (1.003, van_y(u + 0.10), 2.000), (1.003, van_y(u - 0.10), 2.000)]), (s, 0, 0), 0.022, S, 0.005)
            p.slab(mirror(s, [(1.022, van_y(u - 0.075), 2.090), (1.022, van_y(u + 0.075), 2.090), (1.022, van_y(u + 0.075), 2.020), (1.022, van_y(u - 0.075), 2.020)]), (s, 0, 0), 0.020, light, 0.005)
        for u in (1.98, 2.62):
            p.slab(mirror(s, [(1.004, van_y(u - 0.008), 1.930), (1.004, van_y(u + 0.008), 1.930), (1.004, van_y(u + 0.008), 0.480), (1.004, van_y(u - 0.008), 0.480)]), (s, 0, 0), 0.006, S, 0.001)
        p.slab(mirror(s, [(0.930, van_y(1.44), 0.250), (0.930, van_y(3.24), 0.250), (0.930, van_y(3.24), 0.400), (0.930, van_y(1.44), 0.400)]), (s, 0, 0), 0.085, S)
        # Rear doors, lamps
        back = van_y(VAN_LENGTH) - 0.004
        p.slab(mirror(s, [(0.050, back, 1.960), (0.780, back, 1.960), (0.780, back, 1.330), (0.050, back, 1.330)]), (0, 1, 0), 0.022, L, 0.010)
        p.slab(mirror(s, [(0.880, back, 1.260), (0.965, back, 1.260), (0.965, back, 0.740), (0.880, back, 0.740)]), (0, 1, 0), 0.030, E, 0.008)
        p.slab(mirror(s, [(0.860, back, 2.110), (0.965, back, 2.110), (0.965, back, 1.990), (0.860, back, 1.990)]), (0, 1, 0), 0.030, U if s > 0 else E, 0.008)
        p.slab(mirror(s, [(0.040, back, 1.120), (0.090, back, 1.120), (0.090, back, 0.940), (0.040, back, 0.940)]), (0, 1, 0), 0.036, S, 0.006)
    back = van_y(VAN_LENGTH) - 0.004
    p.slab([(-0.009, back, 2.060), (0.009, back, 2.060), (0.009, back, 0.560), (-0.009, back, 0.560)], (0, 1, 0), 0.010, S, 0.002)
    p.slab([(-0.90, back - 0.12, 0.380), (0.90, back - 0.12, 0.380), (0.90, back + 0.19, 0.380), (-0.90, back + 0.19, 0.380)], (0, 0, 1), 0.090, S, 0.012)
    plus(p, (0, van_y(3.10), ROOF + 0.010), (1, 0, 0), (0, 1, 0), 0.760, 0.250, 0.018, PLUS)


def build_light_bar(p):
    x, y, z = p.origin
    p.loft([((-0.68, y, z), 0.22, 0.05, 0.012), ((0.68, y, z), 0.22, 0.05, 0.012)], S, "x")
    for x0, x1, light in ((-0.66, -0.16, U), (-0.14, 0.14, W), (0.16, 0.66, E)):
        p.loft([((x0, y, z + 0.075), 0.17, 0.11, 0.030), ((x0 + 0.03, y, z + 0.080), 0.20, 0.13, 0.036), ((x1 - 0.03, y, z + 0.080), 0.20, 0.13, 0.036), ((x1, y, z + 0.075), 0.17, 0.11, 0.030)], light, "x")


if __name__ == "__main__":
    kit.run("Clank", COLORS, build_robot, build_van, ROBOT_POSE, preview_shots("clank", ROBOT_HEIGHT, "ambulance", (0, 0, 1.10), 13.6), alt_offset=3.6)
