"""Build Dreadnought (heavy robot + siege tank) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_dreadnought.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
The robot follows dreadnought.jpg and the tank follows dreadnought-tank-views.jpg.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, mirror  # noqa: E402
import tank_frame as tank  # noqa: E402
from mech_parts import chip, fin, muzzle, preview_shots, ring  # noqa: E402
from mathutils import Matrix  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). Keep this order, see tank_frame.py. The last three are extra
    "Deep_Violet": ((0.29, 0.17, 0.46), 0),
    "Gunmetal": ((0.36, 0.38, 0.42), 0),
    "Black": ((0.13, 0.135, 0.15), 0),
    "Neon_Magenta_Emissive": ((1.00, 0.12, 0.78), 1.0),
    "Rubber": ((0.065, 0.07, 0.08), 0),
    "Worn_Metal": ((0.58, 0.60, 0.64), 0),
    "Dark_Plate": ((0.25, 0.265, 0.30), 0),
}
V, G, B, M, T, X, D = range(7)

ROBOT_HEIGHT = 5.00   # sole to horn tip
SCYTHE_LENGTH = 0.86  # before scaling to ROBOT_HEIGHT
SCYTHE_TURN = -50     # degrees the blade swings outward, so its curve shows from the front
CANNON_LENGTH = 2.30  # tank main gun from the mantlet, in metres

ROBOT_POSE = {
    "Torso": (4, 0, -6), "Head": (2, 0, 8), "Arm_R": (-6, 10, 0), "Forearm_R": (-26, 0, 8), "Arm_L": (-6, -16, 0), "Forearm_L": (-30, 0, 0),
    "Leg_L": (8, -10, 0), "Shin_L": (5, 3, 0), "Leg_R": (-11, 10, 0), "Shin_R": (14, -3, 0),
}


# ---------------------------------------------------------------- robot

def build_robot(root, materials, collection):
    pelvis = Part("Pelvis", (0, 0, 1.32), root)
    tank.build_pelvis(pelvis)
    torso = Part("Torso", tank.WAIST, pelvis)
    tank.build_torso_core(torso)
    build_chest(torso)
    launcher = Part("ChestLauncher", (0, -0.270, 1.850), torso)
    build_chest_launcher(launcher)
    cannon = Part("ShoulderCannon", (-0.300, 0.170, 2.290), torso)
    build_shoulder_cannon(cannon)
    head = Part("Head", tank.NECK, torso)
    build_head(head)
    parts = [pelvis, torso, launcher, cannon, head]
    made, grips = tank.build_limbs(torso, pelvis, parts.append)
    flak = Part("FlakCannon", grips["R"], made["Hand_R"])
    build_flak_cannon(flak, grips["R"])
    scythe = Part("Scythe", (0.860, 0.010, 1.330), made["Forearm_L"])
    build_scythe(scythe)
    parts += [flak, scythe]
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_chest(p):
    # Broad violet breastplates either side of the launcher block, gunmetal lower ribs
    for s in (1, -1):
        p.slab(mirror(s, [(0.020, -0.195, 2.070), (0.200, -0.190, 2.085), (0.390, -0.170, 2.035), (0.420, -0.180, 1.905), (0.225, -0.205, 1.900), (0.150, -0.210, 1.960), (0.020, -0.210, 1.965)]), (s * 0.05, -1, 0.10), 0.095, V, 0.022)
        p.slab(mirror(s, [(0.235, -0.205, 1.895), (0.418, -0.180, 1.895), (0.350, -0.165, 1.740), (0.200, -0.180, 1.690)]), (s * 0.12, -1, -0.05), 0.085, G, 0.020)
        for k in range(2):
            z = 1.850 - k * 0.055
            p.slab(mirror(s, [(0.262 - k * 0.012, -0.285, z), (0.372 - k * 0.022, -0.262, z + 0.022), (0.366 - k * 0.022, -0.262, z - 0.002), (0.256 - k * 0.012, -0.285, z - 0.026)]), (s * 0.12, -1, 0), 0.022, M, 0.004)
        p.slab(mirror(s, [(0.120, -0.172, 2.142), (0.165, -0.165, 2.152), (0.180, 0.140, 2.152), (0.132, 0.150, 2.142)]), (s * 0.28, 0, 1), 0.030, G, 0.008)
        chip(p, mirror(s, [(0.275, -0.293, 2.036), (0.335, -0.286, 2.026), (0.318, -0.289, 2.000), (0.290, -0.293, 2.010)]), (s * 0.05, -1, 0.10), X)
    p.slab([(-0.130, -0.170, 1.735), (0.130, -0.170, 1.735), (0.095, -0.150, 1.620), (0, -0.145, 1.580), (-0.095, -0.150, 1.620)], (0, -1, -0.08), 0.085, V, 0.018)


def build_chest_launcher(p):
    """Six recessed tubes in a gunmetal block, two rows of three."""
    y = -0.195
    p.slab([(-0.150, y, 1.965), (0.150, y, 1.965), (0.222, y, 1.870), (0.150, y, 1.740), (-0.150, y, 1.740), (-0.222, y, 1.870)], (0, -1, 0), 0.105, D, 0.020)
    for z in (1.905, 1.805):
        for x in (-0.098, 0, 0.098):
            muzzle(p, (x, y - 0.080, z), (x, y - 0.150, z), 0.046, B, T, 12, stops=[0, 0.94], radii=[1.0, 1.0])


def build_head(p):
    """Serious helmet: long face, glowing V visor, brow ridge and swept-back horns."""
    p.loft([((0, 0.02, 2.140), 0.150, 0.17, 0.04), ((0, 0.005, 2.205), 0.215, 0.235, 0.055), ((0, 0.0, 2.300), 0.240, 0.270, 0.072),
            ((0, 0.012, 2.375), 0.205, 0.240, 0.072), ((0, 0.024, 2.418), 0.110, 0.150, 0.042)], V, paint={(1, 0): B, (0, 0): B, (1, 1): B, (1, 7): B})
    # Low centre ridge
    p.loft([((0, -0.136, 2.325), 0.034, 0.050, 0.010), ((0, -0.098, 2.395), 0.040, 0.058, 0.012), ((0, 0.020, 2.424), 0.040, 0.046, 0.012), ((0, 0.128, 2.365), 0.034, 0.056, 0.010)], G, "y")
    p.loft([((0, -0.092, 2.200), 0.19, 0.11, 0.045), ((0, -0.096, 2.300), 0.215, 0.12, 0.05)], B)
    for s in (1, -1):
        p.slab(mirror(s, [(0.0, -0.148, 2.214), (0.030, -0.146, 2.232), (0.112, -0.090, 2.290), (0.114, -0.088, 2.316), (0.050, -0.142, 2.284), (0.0, -0.148, 2.258)]), (s * 0.28, -1, 0), 0.022, M, 0.004)
        p.slab(mirror(s, [(0, -0.130, 2.268), (0.060, -0.126, 2.302), (0.130, -0.070, 2.334), (0.120, -0.050, 2.378), (0.056, -0.096, 2.390), (0, -0.108, 2.390)]), (s * 0.12, -1, 0.25), 0.038, V, 0.012)
        p.slab(mirror(s, [(0.094, -0.115, 2.262), (0.112, 0.00, 2.292), (0.108, 0.06, 2.240), (0.088, 0.00, 2.130), (0.066, -0.112, 2.138)]), (s, -0.1, 0), 0.036, V)
        p.slab(mirror(s, [(0.003, -0.126, 2.204), (0.040, -0.120, 2.222), (0.078, -0.086, 2.224), (0.062, -0.078, 2.126), (0.003, -0.108, 2.106)]), (s * 0.25, -1, -0.1), 0.044, G, 0.012)
        p.tube((s * 0.108, 0.03, 2.275), (s * 0.160, 0.03, 2.275), [0.056, 0.056, 0.040], 12, B, stops=[0, 0.7, 1], paint={"end": G})
        fin(p, s, ring(0.138, 0.020, 2.295, 0.036, 0.064), ring(0.158, 0.055, 2.410, 0.028, 0.046), ring(0.146, 0.098, 2.530, 0.006, 0.010), G)
    p.loft([((0, 0.105, 2.17), 0.125, 0.07, 0.02), ((0, 0.130, 2.28), 0.135, 0.06, 0.02), ((0, 0.105, 2.35), 0.095, 0.07, 0.02)], B)


def build_shoulder_cannon(p):
    """Right-shoulder cannon on a swivel. Points forward over the shoulder."""
    x, y, z = p.origin
    p.loft([((x, 0.150, 2.080), 0.13, 0.15, 0.03), ((x, 0.165, 2.250), 0.10, 0.12, 0.03)], B)
    p.tube((x - 0.080, y, z), (x + 0.080, y, z), [0.058, 0.070, 0.070, 0.058], 10, B)
    z += 0.045
    p.loft([((x, y + 0.230, z), 0.130, 0.130, 0.03), ((x, y + 0.190, z), 0.185, 0.185, 0.04), ((x, y - 0.090, z), 0.185, 0.185, 0.04), ((x, y - 0.140, z), 0.140, 0.140, 0.03)], D, "y")
    p.slab([(x - 0.095, y + 0.150, z + 0.050), (x - 0.095, y - 0.060, z + 0.050), (x - 0.095, y - 0.060, z - 0.040), (x - 0.095, y + 0.150, z - 0.040)], (-1, 0, 0), 0.014, V, 0.005)
    p.slab([(x - 0.050, y + 0.225, z + 0.035), (x + 0.050, y + 0.225, z + 0.035), (x + 0.050, y + 0.225, z - 0.035), (x - 0.050, y + 0.225, z - 0.035)], (0, 1, 0), 0.016, M, 0.004)
    muzzle(p, (x, y - 0.120, z), (x, y - 0.480, z), 0.048, B, T, 12, radii=[1.30, 1.30, 1.0, 1.0, 1.42, 1.42], stops=[0, 0.24, 0.28, 0.62, 0.66, 1.0])


def build_flak_cannon(p, grip):
    """Heavy long gun in the right fist. Modelled aiming along -Y, then turned to follow the hanging forearm."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.012, -0.085), 0.048, 0.066, 0.012), ((0, 0.0, 0.065), 0.048, 0.070, 0.012)], B)
    z = 0.130
    p.loft([((0, 0.230, z), 0.075, 0.095, 0.02), ((0, 0.190, z), 0.120, 0.150, 0.03), ((0, -0.230, z), 0.120, 0.150, 0.03), ((0, -0.270, z), 0.090, 0.115, 0.02)], D, "y")
    p.loft([((0, -0.250, z + 0.004), 0.092, 0.108, 0.022), ((0, -0.500, z + 0.004), 0.082, 0.096, 0.022), ((0, -0.530, z + 0.004), 0.062, 0.070, 0.016)], B, "y")
    muzzle(p, (0, -0.510, z + 0.008), (0, -0.860, z + 0.008), 0.030, D, T, 10, radii=[1.0, 1.0, 1.55, 1.55], stops=[0, 0.62, 0.66, 1.0])
    p.loft([((0, 0.120, z + 0.098), 0.044, 0.050, 0.010), ((0, -0.150, z + 0.098), 0.044, 0.050, 0.010)], B, "y", paint={"end": M})
    p.block((0, -0.085, z - 0.120), (0.058, 0.110, 0.120), B, 0.012)
    for s in (1, -1):
        p.slab(mirror(s, [(0.056, 0.140, z + 0.050), (0.056, 0.140, z - 0.030), (0.056, -0.160, z - 0.045), (0.056, -0.205, z + 0.050)]), (s, 0, 0), 0.016, G, 0.006)
        p.slab(mirror(s, [(0.042, -0.300, z + 0.016), (0.040, -0.460, z + 0.014), (0.040, -0.460, z - 0.006), (0.042, -0.300, z - 0.006)]), (s, 0, 0), 0.010, M, 0.003)
    p.matrix = Matrix.Identity(4)


def build_scythe(p):
    """Curved blade on the outside of the left forearm, point down past the fist."""
    x, y, z = p.origin
    p.loft([((x - 0.030, y, z + 0.030), 0.11, 0.15, 0.025), ((x + 0.030, y, z + 0.030), 0.09, 0.13, 0.025)], B, "x")
    p.tube((x + 0.010, y, z + 0.030), (x + 0.066, y, z + 0.030), [0.040, 0.030], 10, G)
    p.matrix = Matrix.Translation(p.origin) @ Matrix.Rotation(math.radians(SCYTHE_TURN), 4, "Z") @ Matrix.Translation(-p.origin)
    stations = []
    for t, width in ((0.0, 0.055), (0.07, 0.165), (0.20, 0.190), (0.38, 0.180), (0.56, 0.150), (0.74, 0.108), (0.88, 0.060), (1.0, 0.010)):
        a = math.radians(-28 + 96 * t)  # position along the arc, measured on a circle in front of the arm
        radius = SCYTHE_LENGTH / 1.33
        cy, cz = y - radius * 0.88 + 0.10, z - 0.16
        outer = Vector((x + 0.030, cy + radius * math.cos(a), cz - radius * math.sin(a)))
        inner = Vector((x + 0.030, cy + (radius - width) * math.cos(a), cz - (radius - width) * math.sin(a)))
        stations.append((outer, inner, Vector((0.034 - 0.022 * t, 0, 0))))
    kit.build_wing(p, stations, [0.0, 0.30, 1.0], lambda band, row, outer: X if row == 0 else G)
    for t in (0.15, 0.30):  # notches of magenta near the mount
        a = math.radians(-28 + 96 * t)
        radius = SCYTHE_LENGTH / 1.33 - 0.110
        cy, cz = y - (SCYTHE_LENGTH / 1.33) * 0.88 + 0.10, z - 0.16
        c = Vector((x + 0.044, cy + radius * math.cos(a), cz - radius * math.sin(a)))
        u, w = Vector((0, math.cos(a), -math.sin(a))) * 0.030, Vector((0, -math.sin(a), -math.cos(a))) * 0.010
        p.slab([c - u - w, c + u - w, c + u + w, c - u + w], (1, 0, 0), 0.010, M, 0.002)
    p.matrix = Matrix.Identity(4)


# ---------------------------------------------------------------- siege tank

def build_tank(root, materials, collection):
    body = Part("Body", (0, 0, 0.80), root)
    tank.build_hull(body, G)
    turret = Part("Turret", tank.TURRET, root)
    build_turret(turret)
    cannon = Part("MainCannon", (0, -0.94, 1.440), turret)
    tank.build_main_cannon(cannon, CANNON_LENGTH, 0.098, D)
    gun = Part("TopGun", (0.44, 0.30, 1.680), turret)
    tank.build_top_gun(gun, D)
    parts = [body, turret, cannon, gun]
    tank.build_running_gear(root, parts.append)
    kit.stand_on_ground(parts)
    for part in parts:
        part.finish(materials, collection)


def build_turret(p):
    """Low, wedge-shaped turret with a wide rear bustle."""
    p.tube((0, 0.18, 1.06), (0, 0.18, 1.22), [0.78, 0.74], 20, B)
    outline = [(-0.36, -0.98), (0.36, -0.98), (0.92, -0.30), (0.96, 0.62), (0.72, 1.12), (-0.72, 1.12), (-0.96, 0.62), (-0.92, -0.30)]
    p.slab([(x, y, 1.190) for x, y in outline], (0, 0, 1), 0.300, V, 0.035)
    p.slab([(x * 0.90, 0.08 + (y - 0.08) * 0.90, 1.488) for x, y in outline], (0, 0, 1), 0.180, V, 0.110)
    for s in (1, -1):
        # Gunmetal cheek plates with magenta slashes
        p.slab(mirror(s, [(0.395, -0.915, 1.445), (0.865, -0.345, 1.445), (0.865, -0.345, 1.235), (0.395, -0.915, 1.235)]), (s * 0.77, -0.63, 0), 0.045, V, 0.014)
        p.slab(mirror(s, [(0.515, -0.790, 1.395), (0.752, -0.500, 1.395), (0.752, -0.500, 1.355), (0.515, -0.790, 1.330)]), (s * 0.77, -0.63, 0), 0.062, M, 0.006)
        p.slab(mirror(s, [(0.950, -0.18, 1.440), (0.965, 0.52, 1.440), (0.965, 0.52, 1.240), (0.950, -0.18, 1.240)]), (s, 0, 0), 0.040, V, 0.012)
        for k in range(3):
            z = 1.405 - k * 0.062
            p.slab(mirror(s, [(0.990, 0.14, z + 0.016), (0.996, 0.44, z + 0.016), (0.996, 0.44, z - 0.016), (0.990, 0.14, z - 0.016)]), (s, 0, 0), 0.024, M, 0.005)
        p.slab(mirror(s, [(0.940, 0.72, 1.420), (0.760, 1.075, 1.420), (0.760, 1.075, 1.250), (0.940, 0.72, 1.250)]), (s * 0.88, 0.47, 0), 0.040, D, 0.010)
    # Bustle rack across the back, roof hatch and aerial
    p.loft([((-0.60, 1.180, 1.350), 0.17, 0.22, 0.04), ((0.60, 1.180, 1.350), 0.17, 0.22, 0.04)], D, "x")
    for x in (-0.42, -0.14, 0.14, 0.42):
        p.block((x, 1.180, 1.350), (0.050, 0.200, 0.250), B, 0.008)
    p.tube((-0.36, 0.34, 1.650), (-0.36, 0.34, 1.715), [0.210, 0.210, 0.170], 14, D, stops=[0, 0.7, 1], paint={"end": V})
    p.slab([(-0.440, -0.06, 1.655), (-0.280, -0.06, 1.655), (-0.280, 0.06, 1.655), (-0.440, 0.06, 1.655)], (0, 0, 1), 0.070, B, 0.012)
    p.tube((-0.62, 0.78, 1.600), (-0.62, 0.78, 1.980), [0.036, 0.030, 0.014, 0.010], 8, B, stops=[0, 0.30, 0.34, 1])


if __name__ == "__main__":
    kit.run("Dreadnought", COLORS, build_robot, build_tank, ROBOT_POSE, preview_shots("dreadnought", ROBOT_HEIGHT, "tank", (0, -0.35, 0.85), 15.2, side=1, back_off=2.95), alt_offset=4.6)
