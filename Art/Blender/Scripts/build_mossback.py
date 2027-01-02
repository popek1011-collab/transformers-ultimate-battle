"""Build Mossback (heavy robot + battle tank) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_mossback.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
Friendlier than Dreadnought: rounder helmet, open visor, warm trim and softer turret. The tank uses the robot's greens.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, mirror  # noqa: E402
import tank_frame as tank  # noqa: E402
from mech_parts import chip, muzzle, preview_shots  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). Keep this order, see tank_frame.py. The last three are extra
    "Forest_Green": ((0.20, 0.40, 0.26), 0),
    "Sand_Tan": ((0.76, 0.63, 0.42), 0),
    "Gunmetal": ((0.22, 0.23, 0.26), 0),
    "Cyan_Emissive": ((0.10, 0.85, 0.95), 1.0),
    "Rubber": ((0.075, 0.08, 0.09), 0),
    "Worn_Metal": ((0.62, 0.64, 0.67), 0),
    "Light_Plate": ((0.55, 0.57, 0.59), 0),
}
F, A, G, C, T, X, Q = range(7)

ROBOT_HEIGHT = 5.00    # sole to crest top
SHIELD_HALF = 0.40     # half width, before scaling to ROBOT_HEIGHT
SHIELD_TURN = 48       # degrees the shield faces outward from straight ahead
CANNON_LENGTH = 2.05   # tank main gun from the mantlet, in metres

ROBOT_POSE = {
    "Torso": (3, 0, 6), "Head": (0, 0, -6), "Arm_R": (-8, 14, 0), "Forearm_R": (-40, 0, -8), "Arm_L": (-14, -12, 0), "Forearm_L": (-34, 0, -10),
    "Leg_L": (-10, -10, 0), "Shin_L": (13, 3, 0), "Leg_R": (8, 10, 0), "Shin_R": (5, -3, 0),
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
    cannon = Part("ShoulderCannon", (0.300, 0.170, 2.290), torso)
    build_shoulder_cannon(cannon)
    head = Part("Head", tank.NECK, torso)
    build_head(head)
    parts = [pelvis, torso, launcher, cannon, head]
    made, _ = tank.build_limbs(torso, pelvis, parts.append, wheels=True)
    shield = Part("Shield", (0.850, -0.080, 1.320), made["Forearm_L"])
    build_shield(shield)
    parts.append(shield)
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_chest(p):
    # One rounded green yoke with a tan collar edge above the tubes
    p.slab([(-0.200, -0.190, 2.085), (0.200, -0.190, 2.085), (0.385, -0.170, 2.040), (0.420, -0.180, 1.960), (0.240, -0.200, 1.925), (-0.240, -0.200, 1.925), (-0.420, -0.180, 1.960), (-0.385, -0.170, 2.040)], (0, -1, 0.10), 0.080, F, 0.022)
    p.slab([(-0.170, -0.276, 2.078), (0.170, -0.276, 2.078), (0.110, -0.283, 2.030), (0, -0.287, 2.008), (-0.110, -0.283, 2.030)], (0, -1, 0.10), 0.014, A, 0.005)
    for s in (1, -1):
        p.slab(mirror(s, [(0.225, -0.205, 1.795), (0.415, -0.180, 1.850), (0.345, -0.165, 1.725), (0.190, -0.180, 1.665)]), (s * 0.12, -1, -0.05), 0.070, F, 0.018)
        for k in range(2):
            z = 1.778 - k * 0.042
            p.slab(mirror(s, [(0.246 - k * 0.018, -0.270, z), (0.350 - k * 0.022, -0.250, z + 0.028), (0.344 - k * 0.022, -0.250, z + 0.004), (0.240 - k * 0.018, -0.270, z - 0.022)]), (s * 0.12, -1, 0), 0.020, C, 0.004)
        p.slab(mirror(s, [(0.120, -0.172, 2.142), (0.165, -0.165, 2.152), (0.180, 0.140, 2.152), (0.132, 0.150, 2.142)]), (s * 0.28, 0, 1), 0.030, A, 0.008)
        chip(p, mirror(s, [(0.275, -0.273, 2.036), (0.335, -0.266, 2.030), (0.318, -0.269, 2.006), (0.290, -0.273, 2.012)]), (0, -1, 0.10), X)
    p.slab([(-0.130, -0.170, 1.720), (0.130, -0.170, 1.720), (0.095, -0.150, 1.620), (0, -0.145, 1.585), (-0.095, -0.150, 1.620)], (0, -1, -0.08), 0.080, F, 0.018)


def build_chest_launcher(p):
    """Eight recessed tubes in a gentle arc: five over three."""
    y = -0.190
    p.slab([(-0.315, y, 1.930), (0.315, y, 1.930), (0.335, y, 1.850), (0.170, y, 1.720), (-0.170, y, 1.720), (-0.335, y, 1.850)], (0, -1, 0), 0.070, G, 0.016)
    for x, z in [(-0.232, 1.888), (-0.116, 1.872), (0, 1.866), (0.116, 1.872), (0.232, 1.888), (-0.104, 1.770), (0, 1.764), (0.104, 1.770)]:
        muzzle(p, (x, y - 0.045, z), (x, y - 0.128, z), 0.050, G, T, 12, stops=[0, 0.94], radii=[1.0, 1.0])


def build_head(p):
    """Round, open-faced helmet with a tan crest and a wide visor."""
    p.loft([((0, 0.02, 2.135), 0.160, 0.18, 0.045), ((0, 0.005, 2.195), 0.235, 0.245, 0.065), ((0, 0.0, 2.275), 0.262, 0.282, 0.085),
            ((0, 0.008, 2.350), 0.240, 0.262, 0.085), ((0, 0.018, 2.405), 0.165, 0.190, 0.060), ((0, 0.022, 2.425), 0.085, 0.110, 0.035)], F, paint={(1, 0): G, (0, 0): G, (1, 1): G, (1, 7): G})
    # Arched crest: tallest just behind the brow
    profile = [(-0.165, 2.330), (-0.150, 2.400), (-0.095, 2.462), (-0.010, 2.494), (0.080, 2.476), (0.150, 2.410), (0.165, 2.330)]
    crest = [(x, y, z) for x in (-0.022, 0.022) for y, z in profile]
    n = len(profile)
    faces = [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    p.add(crest, faces + [tuple(b + k for k in face) for b in (0, n) for face in kit.strip_cap(n)], A, 0.008)
    p.loft([((0, -0.095, 2.190), 0.205, 0.12, 0.05), ((0, -0.100, 2.290), 0.235, 0.13, 0.055)], G)
    for s in (1, -1):
        # Wide, level visor: no scowl
        p.slab(mirror(s, [(0.0, -0.156, 2.222), (0.064, -0.154, 2.226), (0.126, -0.096, 2.236), (0.128, -0.094, 2.282), (0.064, -0.154, 2.284), (0.0, -0.156, 2.284)]), (s * 0.22, -1, 0), 0.020, C, 0.005)
        p.slab(mirror(s, [(0, -0.138, 2.282), (0.070, -0.134, 2.282), (0.140, -0.076, 2.282), (0.130, -0.056, 2.344), (0.062, -0.106, 2.362), (0, -0.118, 2.364)]), (s * 0.12, -1, 0.25), 0.036, F, 0.014)
        p.slab(mirror(s, [(0.104, -0.110, 2.232), (0.122, 0.00, 2.262), (0.118, 0.06, 2.222), (0.098, 0.00, 2.122), (0.080, -0.105, 2.136)]), (s, -0.1, 0), 0.036, F, 0.014)
        # Light mouth plate, softly curved
        p.slab(mirror(s, [(0.002, -0.136, 2.216), (0.056, -0.130, 2.216), (0.088, -0.092, 2.212), (0.074, -0.086, 2.146), (0.040, -0.106, 2.122), (0.002, -0.116, 2.118)]), (s * 0.22, -1, -0.1), 0.040, Q, 0.014)
        p.tube((s * 0.118, 0.03, 2.262), (s * 0.186, 0.03, 2.262), [0.066, 0.066, 0.050], 14, A, stops=[0, 0.7, 1], paint={"end": G})
        p.tube((s * 0.150, 0.075, 2.290), (s * 0.150, 0.085, 2.425), [0.011, 0.008], 6, G)
    p.loft([((0, 0.115, 2.17), 0.135, 0.07, 0.02), ((0, 0.140, 2.27), 0.145, 0.06, 0.02), ((0, 0.115, 2.34), 0.105, 0.07, 0.02)], G)


def build_shoulder_cannon(p):
    """Boxy left-shoulder launcher from the sheet, with three short barrels."""
    x, y, z = p.origin
    p.loft([((x, 0.150, 2.080), 0.13, 0.15, 0.03), ((x, 0.165, 2.250), 0.10, 0.12, 0.03)], G)
    p.tube((x - 0.080, y, z), (x + 0.080, y, z), [0.058, 0.070, 0.070, 0.058], 10, G)
    z += 0.060
    p.loft([((x, y + 0.210, z), 0.180, 0.150, 0.03), ((x, y + 0.170, z), 0.240, 0.210, 0.04), ((x, y - 0.110, z), 0.240, 0.210, 0.04), ((x, y - 0.150, z), 0.200, 0.170, 0.03)], G, "y")
    p.slab([(x - 0.085, y + 0.120, z + 0.102), (x + 0.085, y + 0.120, z + 0.102), (x + 0.085, y - 0.070, z + 0.102), (x - 0.085, y - 0.070, z + 0.102)], (0, 0, 1), 0.018, F, 0.006)
    p.slab([(x + 0.117, y + 0.110, z + 0.030), (x + 0.117, y - 0.060, z + 0.030), (x + 0.117, y - 0.060, z - 0.030), (x + 0.117, y + 0.110, z - 0.030)], (1, 0, 0), 0.014, A, 0.005)
    for dx, dz in ((-0.052, 0.038), (0.052, 0.038), (0, -0.042)):
        muzzle(p, (x + dx, y - 0.130, z + dz), (x + dx, y - 0.330, z + dz), 0.036, G, T, 10, radii=[1.0, 1.0, 1.25, 1.25], stops=[0, 0.62, 0.66, 1.0])


def build_shield(p):
    """Wide chevron shield on the left forearm, tan rim round a green face."""
    x, y, z = p.origin
    turn = math.radians(SHIELD_TURN)
    out = Vector((math.sin(turn), -math.cos(turn), 0))
    across = Vector((math.cos(turn), math.sin(turn), 0))
    centre = Vector((x, y, z - 0.03)) + out * 0.075 + across * 0.02
    w = SHIELD_HALF

    def at(a, b, lift):
        return centre + across * a + Vector((0, 0, b)) + out * lift
    outline = [(-0.55 * w, 0.485), (0, 0.520), (0.55 * w, 0.485), (0.96 * w, 0.360), (w, 0.080), (0.80 * w, -0.230), (0.42 * w, -0.455), (0, -0.580), (-0.42 * w, -0.455), (-0.80 * w, -0.230), (-w, 0.080), (-0.96 * w, 0.360)]
    p.slab([at(a, b, 0.0) for a, b in outline], out, 0.050, A, 0.018)
    p.slab([at(a * 0.86, b * 0.88, 0.046) for a, b in outline], out, 0.034, F, 0.020)
    for k in range(2):  # chevrons
        b = 0.120 - 0.135 * k
        for s in (1, -1):
            p.slab([at(s * a, h, 0.078) for a, h in ((0.003, b - 0.120), (0.185, b + 0.040), (0.185, b + 0.105), (0.003, b - 0.045))], out, 0.014, A, 0.005)
    p.slab([at(a, h, 0.078) for a, h in ((-0.030, 0.345), (0.030, 0.345), (0.030, 0.305), (-0.030, 0.305))], out, 0.014, C, 0.004)
    chip(p, [at(a, h, 0.081) for a, h in ((-0.250, 0.270), (-0.190, 0.262), (-0.225, 0.235))], out, X)
    chip(p, [at(a, h, 0.081) for a, h in ((0.170, -0.190), (0.215, -0.160), (0.205, -0.215))], out, X)
    # Arm bracket behind the plate
    back = centre - out * 0.030
    p.loft([((x - 0.075, y + 0.075, z - 0.075), 0.15, 0.13, 0.03), ((x - 0.075, y + 0.075, z + 0.075), 0.15, 0.13, 0.03)], G)
    p.tube(Vector((x - 0.070, y + 0.070, z)), back + out * 0.035, [0.050, 0.050], 10, G)


# ---------------------------------------------------------------- battle tank

def build_tank(root, materials, collection):
    body = Part("Body", (0, 0, 0.80), root)
    tank.build_hull(body, A)
    turret = Part("Turret", tank.TURRET, root)
    build_turret(turret)
    cannon = Part("MainCannon", (0, -0.86, 1.450), turret)
    tank.build_main_cannon(cannon, CANNON_LENGTH, 0.104, G)
    gun = Part("TopGun", (-0.40, 0.34, 1.735), turret)
    tank.build_top_gun(gun, F)
    parts = [body, turret, cannon, gun]
    tank.build_running_gear(root, parts.append)
    kit.stand_on_ground(parts)
    for part in parts:
        part.finish(materials, collection)


def build_turret(p):
    """Rounded, dome-topped turret with tan edging and side stowage boxes."""
    p.tube((0, 0.18, 1.06), (0, 0.18, 1.22), [0.78, 0.74], 20, G)
    p.loft([((0, -0.90, 1.440), 0.62, 0.34, 0.12), ((0, -0.72, 1.440), 1.10, 0.44, 0.16), ((0, -0.30, 1.445), 1.62, 0.52, 0.19), ((0, 0.45, 1.445), 1.72, 0.52, 0.19),
            ((0, 0.95, 1.435), 1.48, 0.46, 0.17), ((0, 1.16, 1.430), 1.16, 0.36, 0.13)], F, "y", paint={"end": G})
    p.loft([((0, -0.38, 1.690), 0.70, 0.08, 0.03), ((0, -0.18, 1.705), 0.96, 0.11, 0.04), ((0, 0.62, 1.705), 0.96, 0.11, 0.04), ((0, 0.86, 1.690), 0.74, 0.08, 0.03)], F, "y")
    for s in (1, -1):
        p.slab(mirror(s, [(0.850, -0.16, 1.540), (0.862, 0.62, 1.540), (0.862, 0.62, 1.335), (0.850, -0.16, 1.335)]), (s, 0, 0), 0.080, F, 0.022)
        for k in range(3):
            z = 1.500 - k * 0.062
            p.slab(mirror(s, [(0.930, 0.24, z + 0.016), (0.938, 0.54, z + 0.016), (0.938, 0.54, z - 0.016), (0.930, 0.24, z - 0.016)]), (s, 0, 0), 0.022, C, 0.005)
        p.slab(mirror(s, [(0.930, -0.10, 1.490), (0.934, 0.14, 1.490), (0.934, 0.14, 1.390), (0.930, -0.10, 1.390)]), (s, 0, 0), 0.018, A, 0.006)
        p.slab(mirror(s, [(0.455, -0.780, 1.490), (0.705, -0.440, 1.500), (0.705, -0.440, 1.445), (0.455, -0.780, 1.435)]), (s * 0.85, -0.53, 0), 0.045, C, 0.006)
        p.slab(mirror(s, [(0.560, -0.250, 1.700), (0.700, -0.150, 1.690), (0.700, 0.600, 1.690), (0.560, 0.660, 1.700)]), (s * 0.35, 0, 1), 0.026, A, 0.008)
    p.loft([((-0.52, 1.230, 1.420), 0.16, 0.22, 0.05), ((0.52, 1.230, 1.420), 0.16, 0.22, 0.05)], G, "x")
    for x in (-0.36, -0.12, 0.12, 0.36):
        p.block((x, 1.230, 1.420), (0.045, 0.185, 0.245), Q, 0.008)
    p.tube((0.30, 0.34, 1.745), (0.30, 0.34, 1.815), [0.200, 0.200, 0.165], 14, G, stops=[0, 0.7, 1], paint={"end": F})
    p.tube((0.60, 0.82, 1.600), (0.60, 0.82, 1.990), [0.036, 0.030, 0.014, 0.010], 8, G, stops=[0, 0.30, 0.34, 1])


if __name__ == "__main__":
    kit.run("Mossback", COLORS, build_robot, build_tank, ROBOT_POSE, preview_shots("mossback", ROBOT_HEIGHT, "tank", (0, -0.30, 0.85), 15.0, side=1, back_off=3.05), alt_offset=4.6)
