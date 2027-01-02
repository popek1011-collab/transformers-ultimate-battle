"""Build Razorwing (sniper robot + hovering attack helicopter) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_razorwing.py

Writes the .blend, two Unity FBX files and the preview renders. See run() in mech_toolkit.py for options.
He is Kestrel's opposite number and his sheet draws the same limb armour, so those parts come from build_kestrel.py.
"""

import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mech_toolkit as kit  # noqa: E402
from mech_toolkit import Part, Vector, mirror  # noqa: E402
import build_kestrel as lean  # noqa: E402
from mech_parts import chip, fin, muzzle, preview_shots, ring  # noqa: E402
from mathutils import Matrix  # noqa: E402

# ---------------------------------------------------------------- tunables

COLORS = {  # name: (sRGB colour, glow). The first four must stay in Kestrel's order. The last four are extra
    "Navy": ((0.10, 0.17, 0.40), 0),
    "Burnt_Orange": ((0.78, 0.30, 0.13), 0),
    "Charcoal": ((0.20, 0.215, 0.255), 0),
    "Magenta_Emissive": ((0.95, 0.10, 0.70), 1.0),
    "Canopy_Glass": ((0.10, 0.30, 0.46), 0),
    "Mask_Grey": ((0.42, 0.44, 0.48), 0),
    "Rubber": ((0.075, 0.08, 0.095), 0),
    "Worn_Metal": ((0.50, 0.53, 0.58), 0),
}
N, O, S, M, L, K, T, X = range(8)

ROBOT_HEIGHT = 4.60  # sole to helmet fin tip

HAND_BLADE = 0.40    # hub to blade tip of the hand-held rotor, before scaling to ROBOT_HEIGHT
MAIN_BLADE = 2.35    # hub to blade tip of the main rotor, in metres
TAIL_BLADE = 0.62

ROTOR_HUB = (0.0, 0.10, 2.02)
TAIL_HUB = (0.15, 2.62, 1.78)

ROBOT_POSE = {
    "Torso": (3, 0, -10), "Head": (2, 0, 8), "Arm_R": (-16, 24, -8), "Forearm_R": (-50, 0, -6), "Arm_L": (-8, -8, 0), "Forearm_L": (-30, 0, -8),
    "Leg_L": (7, -9, 0), "Shin_L": (4, 2, 0), "Leg_R": (-12, 9, 0), "Shin_R": (15, -2, 0),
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
        lean.build_robot_wing(part("Wing", lean.WING_ROOT, torso), s)
        lean.build_backpack_thruster(part("Thruster", (0.085, 0.235, 1.80), torso), s)
        arm = part("Arm", lean.SHOULDER, torso)
        lean.build_arm(arm, s)
        forearm = part("Forearm", lean.ELBOW, arm)
        lean.build_forearm(forearm, s)
        hand = part("Hand", lean.WRIST, forearm)
        grip = kit.build_fist(hand, lean.WRIST, s, 1.05, S, N)
        leg = part("Leg", lean.HIP, pelvis)
        lean.build_thigh(leg, s)
        shin = part("Shin", lean.KNEE, leg)
        lean.build_shin(shin, s)
        # Magenta slits on the shins, front and back
        shin.slab(mirror(s, [(0.268, -0.098, 0.500), (0.286, -0.090, 0.505), (0.286, -0.090, 0.455), (0.268, -0.098, 0.450)]), (s * 0.4, -1, 0), 0.014, M, 0.003)
        shin.slab([(s * 0.214 - 0.010, 0.152, 0.548), (s * 0.214 + 0.010, 0.152, 0.548), (s * 0.216 + 0.010, 0.152, 0.468), (s * 0.216 - 0.010, 0.152, 0.468)], (0, 1, 0), 0.010, M, 0.003)
        foot = part("Foot", lean.ANKLE, shin)
        lean.build_foot(foot, s)
        if s > 0:
            weapon = Part("SniperRifle", grip, hand)
            build_rifle(weapon, grip)
        else:
            weapon = Part("RotorBlade", grip, hand)
            build_rotor_blade(weapon, grip)
        parts.append(weapon)
        chip(arm, mirror(s, [(0.420, -0.137, 2.170), (0.470, -0.139, 2.168), (0.448, -0.139, 2.146)]), (0, -1, 0), X)
        chip(shin, mirror(s, [(0.225, -0.123, 0.560), (0.240, -0.123, 0.540), (0.228, -0.123, 0.495)]), (0, -1, 0), X)
    kit.finish_robot(parts, materials, collection, ROBOT_HEIGHT)


def build_torso(p):
    p.loft([((0, 0, 1.49), 0.21, 0.16, 0.05), ((0, 0, 1.55), 0.19, 0.145, 0.045), ((0, 0, 1.63), 0.21, 0.16, 0.05), ((0, 0, 1.73), 0.29, 0.20, 0.06)], S)
    for z in (1.550, 1.598, 1.646):
        p.slab([(-0.060, -0.068, z), (0.060, -0.068, z), (0.070, -0.068, z + 0.034), (-0.070, -0.068, z + 0.034)], (0, -1, 0), 0.030, S, 0.006)
    p.loft([((0, 0.005, 1.68), 0.27, 0.21, 0.06), ((0, 0, 1.79), 0.42, 0.29, 0.08), ((0, 0, 1.94), 0.53, 0.32, 0.09),
            ((0, 0.01, 2.055), 0.49, 0.28, 0.08), ((0, 0.02, 2.11), 0.31, 0.20, 0.06)], S)
    # Orange keel down the middle of a navy chest
    p.slab([(-0.055, -0.150, 2.080), (0.055, -0.150, 2.080), (0.085, -0.165, 1.960), (0.045, -0.150, 1.800), (0, -0.135, 1.700), (-0.045, -0.150, 1.800), (-0.085, -0.165, 1.960)], (0, -1, 0.02), 0.088, O, 0.022)
    for s in (1, -1):
        p.slab(mirror(s, [(0.062, -0.135, 2.092), (0.160, -0.128, 2.088), (0.245, -0.115, 2.045), (0.255, -0.120, 1.945), (0.165, -0.128, 1.905), (0.092, -0.140, 1.930)]), (s * 0.12, -1, 0.10), 0.088, N, 0.018)
        p.slab(mirror(s, [(0.090, -0.128, 1.918), (0.240, -0.115, 1.932), (0.205, -0.105, 1.790), (0.060, -0.115, 1.740)]), (s * 0.12, -1, -0.05), 0.066, N, 0.014)
        for k in range(2):  # orange-edged intakes
            z = 1.880 - k * 0.044
            p.slab(mirror(s, [(0.118 - k * 0.010, -0.180, z), (0.212 - k * 0.010, -0.166, z + 0.014), (0.206 - k * 0.010, -0.166, z - 0.010), (0.112 - k * 0.010, -0.180, z - 0.022)]), (s * 0.12, -1, 0), 0.016, O if k == 0 else S, 0.003)
        p.slab(mirror(s, [(0.070, -0.120, 2.090), (0.150, -0.095, 2.090), (0.155, 0.10, 2.090), (0.080, 0.12, 2.090)]), (s * 0.30, 0, 1), 0.050, N)
        p.slab(mirror(s, [(0.080, -0.115, 2.128), (0.108, -0.110, 2.134), (0.115, 0.09, 2.134), (0.090, 0.10, 2.128)]), (s * 0.30, 0, 1), 0.022, O, 0.006)
        p.slab(mirror(s, [(0.218, -0.07, 1.91), (0.218, 0.07, 1.91), (0.178, 0.055, 1.785), (0.178, -0.055, 1.785)]), (s, 0, -0.3), 0.030, S)
        p.slab(mirror(s, [(0.125, 0.125, 2.070), (0.225, 0.115, 2.045), (0.235, 0.125, 1.920), (0.135, 0.120, 1.800)]), (0, 1, 0), 0.045, N, 0.012)
        # Tall neck guards from the head study
        p.slab(mirror(s, [(0.092, -0.050, 2.110), (0.098, 0.070, 2.110), (0.112, 0.080, 2.190), (0.106, -0.020, 2.165)]), (s, 0, 0.1), 0.026, N, 0.008)
    p.loft([((0, 0.120, 1.66), 0.10, 0.08, 0.02), ((0, 0.170, 1.78), 0.23, 0.14, 0.03), ((0, 0.185, 2.02), 0.25, 0.15, 0.03), ((0, 0.150, 2.10), 0.18, 0.10, 0.02)], S)
    p.slab([(-0.045, 0.250, 2.075), (0.045, 0.250, 2.075), (0.055, 0.255, 1.960), (0.030, 0.240, 1.770), (-0.030, 0.240, 1.770), (-0.055, 0.255, 1.960)], (0, 1, 0), 0.030, N, 0.01)
    p.slab([(-0.022, 0.282, 2.050), (0.022, 0.282, 2.050), (0.026, 0.284, 1.965), (0, 0.284, 1.915), (-0.026, 0.284, 1.965)], (0, 1, 0), 0.012, O, 0.004)
    p.tube((0, 0.015, 2.08), (0, 0.005, 2.20), [0.066, 0.058, 0.060], 10, S)


def build_head(p):
    """From the head study: navy dome, orange crest, scowling brow, slit eyes, grey mouthguard, two pairs of swept fins."""
    p.loft([((0, 0.025, 2.180), 0.12, 0.14, 0.035), ((0, 0.010, 2.240), 0.185, 0.21, 0.05), ((0, 0.005, 2.325), 0.212, 0.250, 0.068),
            ((0, 0.015, 2.395), 0.180, 0.22, 0.066), ((0, 0.025, 2.438), 0.095, 0.135, 0.04)], N, paint={(1, 0): S, (0, 0): S, (1, 1): S, (1, 7): S})
    p.loft([((0, -0.132, 2.350), 0.040, 0.044, 0.010), ((0, -0.094, 2.416), 0.066, 0.058, 0.014), ((0, 0.020, 2.446), 0.062, 0.050, 0.014), ((0, 0.128, 2.390), 0.046, 0.060, 0.010)], O, "y")
    p.loft([((0, -0.082, 2.235), 0.17, 0.10, 0.04), ((0, -0.086, 2.330), 0.195, 0.11, 0.045)], T)
    for s in (1, -1):
        # Slit eye, low at the nose and rising outward
        p.slab(mirror(s, [(0.014, -0.134, 2.262), (0.098, -0.092, 2.302), (0.100, -0.090, 2.320), (0.016, -0.134, 2.284)]), (s * 0.30, -1, 0), 0.030, M, 0.004)
        # Heavy brow that dips to a point between the eyes
        p.slab(mirror(s, [(0, -0.124, 2.288), (0.058, -0.118, 2.316), (0.118, -0.066, 2.340), (0.108, -0.046, 2.386), (0.050, -0.090, 2.400), (0, -0.102, 2.402)]), (s * 0.12, -1, 0.22), 0.036, N, 0.011)
        # Grey mouthguard with side vents, navy chin
        p.slab(mirror(s, [(0.002, -0.128, 2.252), (0.046, -0.118, 2.258), (0.080, -0.080, 2.262), (0.066, -0.076, 2.176), (0.002, -0.108, 2.158)]), (s * 0.35, -1, -0.10), 0.034, K, 0.010)
        for k in range(3):
            z = 2.236 - k * 0.020
            p.slab(mirror(s, [(0.060, -0.128, z), (0.084, -0.108, z + 0.003), (0.082, -0.108, z - 0.008), (0.058, -0.128, z - 0.011)]), (s * 0.6, -1, 0), 0.010, T, 0.002)
        p.slab(mirror(s, [(0.002, -0.126, 2.192), (0.030, -0.118, 2.196), (0.024, -0.098, 2.146), (0.002, -0.106, 2.138)]), (s * 0.2, -1, -0.3), 0.036, N, 0.008)
        # Cheek guards running back to the jaw
        p.slab(mirror(s, [(0.086, -0.108, 2.270), (0.100, 0.000, 2.300), (0.098, 0.055, 2.255), (0.082, -0.010, 2.158), (0.064, -0.110, 2.172)]), (s, -0.1, 0), 0.034, N)
        # Orange side fin over a navy pod, swept back
        p.slab(mirror(s, [(0.128, -0.030, 2.336), (0.128, 0.030, 2.352), (0.124, 0.165, 2.420), (0.128, 0.050, 2.296), (0.128, 0.000, 2.266), (0.128, -0.030, 2.282)]), (s, 0, 0), 0.022, O, 0.006)
        fin(p, s, ring(0.124, 0.030, 2.325, 0.026, 0.072), ring(0.128, 0.062, 2.420, 0.020, 0.046), ring(0.136, 0.108, 2.530, 0.006, 0.010), N)
    p.loft([((0, 0.09, 2.21), 0.11, 0.06, 0.018), ((0, 0.118, 2.30), 0.12, 0.055, 0.018), ((0, 0.09, 2.37), 0.08, 0.06, 0.018)], S)


def build_rifle(p, grip):
    """Long sniper rifle. Modelled aiming along -Y, then turned to follow the hanging left forearm."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.018, -0.070), 0.034, 0.050, 0.010), ((0, 0.0, 0.050), 0.034, 0.055, 0.010)], S)
    z = 0.100
    p.loft([((0, 0.150, z), 0.050, 0.070, 0.014), ((0, 0.110, z), 0.076, 0.108, 0.020), ((0, -0.250, z), 0.076, 0.108, 0.020), ((0, -0.290, z), 0.056, 0.080, 0.014)], S, "y")
    p.loft([((0, 0.130, z - 0.005), 0.042, 0.056, 0.010), ((0, 0.350, z - 0.022), 0.042, 0.080, 0.010)], N, "y")
    p.loft([((0, 0.335, z - 0.032), 0.050, 0.135, 0.012), ((0, 0.372, z - 0.034), 0.050, 0.140, 0.012)], S, "y")
    p.loft([((0, -0.270, z), 0.064, 0.088, 0.016), ((0, -0.560, z), 0.056, 0.076, 0.016), ((0, -0.590, z), 0.042, 0.054, 0.012)], N, "y")
    muzzle(p, (0, -0.570, z + 0.006), (0, -1.080, z + 0.006), 0.020, S, T, 10, radii=[1.0, 1.0, 1.75, 1.75], stops=[0, 0.76, 0.79, 1.0])
    p.tube((0, 0.080, z + 0.108), (0, -0.200, z + 0.108), [0.028, 0.028, 0.021, 0.021, 0.037, 0.037], 10, S, stops=[0, 0.20, 0.26, 0.60, 0.70, 1], paint={"end": M, "start": M})
    for y in (0.010, -0.115):
        p.block((0, y, z + 0.070), (0.024, 0.030, 0.050), S, 0)
    p.block((0, -0.130, z - 0.100), (0.036, 0.080, 0.110), S, 0.008)
    for s in (1, -1):
        p.slab(mirror(s, [(0.036, 0.075, z + 0.036), (0.036, 0.075, z - 0.014), (0.036, -0.200, z - 0.028), (0.036, -0.228, z + 0.036)]), (s, 0, 0), 0.010, O, 0.004)
    p.matrix = Matrix.Identity(4)


def rotor_blade(p, hub, along, flat, root, tip, chord, thick, mat, edge=None, tip_mat=None, taper=0.75):
    """One flat rotor blade. flat is the direction its broad side faces. edge adds a glowing strip on one long side."""
    hub, along, flat = Vector(hub), Vector(along).normalized(), Vector(flat).normalized()
    side = flat.cross(along)

    def at(distance, across):
        return hub + along * distance + side * across - flat * thick / 2
    shoulder, end = root + (tip - root) * 0.16, tip - chord * (0.55 if edge is not None else 0.0)
    if edge is None:
        split = tip - (tip - root) * 0.10
        p.slab([at(root, -chord * 0.22), at(root, chord * 0.22), at(shoulder, chord * 0.5), at(split, chord * 0.5), at(split, -chord * 0.5), at(shoulder, -chord * 0.5)], flat, thick, mat, thick * 0.25)
        p.slab([at(split, -chord * 0.5), at(split, chord * 0.5), at(tip, chord * 0.5), at(tip, -chord * 0.5)], flat, thick, tip_mat, thick * 0.25)
        return
    p.slab([at(root, -chord * 0.22), at(root, chord * 0.22), at(shoulder, chord * 0.5), at(tip, chord * 0.5), at(end, -chord * 0.40), at(shoulder, -chord * 0.40)], flat, thick, mat, thick * 0.25)
    low = flat * thick * 0.25  # thinner glowing cutting edge wrapped round the leading side and slanted tip
    p.slab([q + low for q in (at(shoulder, -chord * 0.36), at(end, -chord * 0.36), at(end + chord * 0.06, -chord * 0.62), at(shoulder + chord * 0.2, -chord * 0.62))], flat, thick * 0.5, edge, thick * 0.12)
    p.slab([q + low for q in (at(end, -chord * 0.36), at(tip - chord * 0.05, chord * 0.5), at(tip + chord * 0.20, chord * 0.5), at(end + chord * 0.06, -chord * 0.62))], flat, thick * 0.5, edge, thick * 0.12)


def build_rotor_blade(p, grip):
    """Tail rotor on a grip, held in the right fist. The blades spin around the grip."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.tube((0, 0, -0.120), (0, 0, 0.170), [0.024, 0.030, 0.030, 0.024, 0.024, 0.034], 10, S, stops=[0, 0.05, 0.14, 0.18, 0.80, 1.0])
    hub = Vector((0, 0, 0.200))
    p.tube(hub - Vector((0, 0, 0.034)), hub + Vector((0, 0, 0.042)), [0.050, 0.066, 0.066, 0.044, 0.030], 12, S, stops=[0, 0.25, 0.65, 0.85, 1.0])
    for k in range(4):
        a = math.radians(45 + 90 * k)
        along = Vector((math.cos(a), math.sin(a), 0))
        p.tube(hub + along * 0.050, hub + along * 0.118, [0.018, 0.018], 6, S)
        rotor_blade(p, hub, along, (0, 0, 1), 0.105, HAND_BLADE, 0.074, 0.016, S, edge=M)
    p.matrix = Matrix.Identity(4)


# ---------------------------------------------------------------- attack helicopter

def build_helicopter(root, materials, collection):
    """Slim tandem-seat gunship with a four-blade main rotor. Rests on its wheels at z = 0."""
    body = Part("Body", (0, 0, 0), root)
    build_fuselage(body)
    canopy = Part("Canopy", (0, -1.20, 1.25), root)
    build_canopy(canopy)
    rotor = Part("MainRotor", ROTOR_HUB, root)
    build_main_rotor(rotor)
    tail = Part("TailRotor", TAIL_HUB, root)
    build_tail_rotor(tail)
    gun = Part("ChinGun", (0, -1.62, 0.660), root)
    build_chin_gun(gun)
    parts = [body, canopy, rotor, tail, gun]
    for s, tag in ((1, "L"), (-1, "R")):
        for name, x in (("PodInner_", 0.72), ("PodOuter_", 1.08)):
            pod = Part(name + tag, (s * x, 0.10, 0.800), root)
            build_pod(pod)
            parts.append(pod)
    kit.stand_on_ground(parts)
    for part in parts:
        part.finish(materials, collection)


def build_fuselage(p):
    belly = {k: S for k in (0,)}
    p.loft([((0, -2.12, 0.930), 0.26, 0.26, 0.07), ((0, -1.98, 0.945), 0.40, 0.42, 0.11), ((0, -1.40, 0.985), 0.58, 0.62, 0.15), ((0, -0.60, 1.080), 0.68, 0.80, 0.18),
            ((0, 0.45, 1.130), 0.68, 0.80, 0.18), ((0, 0.95, 1.170), 0.50, 0.58, 0.14), ((0, 1.30, 1.200), 0.36, 0.42, 0.10), ((0, 2.55, 1.270), 0.20, 0.24, 0.06), ((0, 2.72, 1.280), 0.14, 0.16, 0.04)],
           N, "y", paint={**belly, (5, 0): N, (6, 0): N, (7, 0): N, **{(6, k): O for k in (2, 6)}})
    # Sensor nose
    p.tube((0, -2.05, 0.915), (0, -2.33, 0.900), [0.150, 0.150, 0.110, 0.060], 12, S, stops=[0, 0.45, 0.8, 1])
    p.tube((0, -2.22, 0.904), (0, -2.350, 0.899), [0.050, 0.044], 8, M)
    # Rotor pylon and engine deck
    p.loft([((0, 0.10, 1.440), 0.50, 0.95, 0.16), ((0, 0.10, 1.640), 0.40, 0.76, 0.13), ((0, 0.10, 1.760), 0.24, 0.42, 0.08)], O)
    p.loft([((0, 0.10, 1.735), 0.20, 0.34, 0.07), ((0, 0.10, 1.850), 0.16, 0.18, 0.05)], S)
    p.tube((0, 0.10, 1.80), (0, 0.10, 1.985), [0.060, 0.050], 10, S)
    p.loft([((0, 0.45, 1.500), 0.40, 0.26, 0.07), ((0, 0.90, 1.440), 0.30, 0.18, 0.06), ((0, 1.35, 1.390), 0.16, 0.08, 0.03)], N, "y")
    for s in (1, -1):
        # Engine housings with dark intakes and orange cowl rings
        p.loft([((s * 0.415, -0.34, 1.390), 0.24, 0.26, 0.06), ((s * 0.430, -0.26, 1.395), 0.32, 0.34, 0.08), ((s * 0.430, 0.55, 1.390), 0.32, 0.34, 0.08), ((s * 0.410, 0.80, 1.375), 0.24, 0.24, 0.06)], N, "y", paint={"start": T, (0, 1): O, (0, 2): O, (0, 3): O, (0, 5): O, (0, 6): O, (0, 7): O, (0, 0): O, (0, 4): O})
        p.slab(mirror(s, [(0.588, 0.02, 1.480), (0.588, 0.34, 1.480), (0.588, 0.34, 1.320), (0.588, 0.02, 1.320)]), (s, 0, 0), 0.020, S, 0.006)
        p.slab(mirror(s, [(0.605, 0.07, 1.450), (0.605, 0.29, 1.450), (0.605, 0.29, 1.415), (0.605, 0.07, 1.415)]), (s, 0, 0), 0.014, O, 0.004)
        p.tube((s * 0.420, 0.74, 1.375), (s * 0.470, 0.96, 1.400), [0.095, 0.100, 0.076, 0.070], 10, S, stops=[0, 0.96, 1.0, 0.75], paint={2: T, "end": T})
        # Orange cheek flash along the cockpit
        p.slab(mirror(s, [(0.316, -1.18, 1.120), (0.342, -0.45, 1.300), (0.342, -0.30, 1.120), (0.342, -0.62, 0.960), (0.318, -1.20, 1.010)]), (s, 0, 0), 0.018, O, 0.006)
        # Stub wings carry the two pods a side
        kit.build_wing(p, [
            (Vector((s * 0.300, -0.18, 1.010)), Vector((s * 0.300, 0.44, 1.000)), Vector((0, 0, 0.110))),
            (Vector((s * 0.900, -0.10, 0.985)), Vector((s * 0.900, 0.36, 0.978)), Vector((0, 0, 0.085))),
            (Vector((s * 1.200, -0.05, 0.975)), Vector((s * 1.200, 0.32, 0.970)), Vector((0, 0, 0.060))),
        ], [0.0, 0.20, 0.75, 1.0], lambda band, row, outer: O if band == 1 and row > 0 else N if outer else S)
        # Main gear
        p.loft([((s * 0.300, -0.72, 0.800), 0.10, 0.12, 0.02), ((s * 0.420, -0.80, 0.420), 0.07, 0.08, 0.02)], S)
        p.tube((s * 0.400, -0.80, 0.400), (s * 0.560, -0.80, 0.400), [0.130, 0.165, 0.165, 0.130], 14, T, stops=[0, 0.2, 0.8, 1], paint={"end": X})
        # Tail plane
        kit.build_wing(p, [
            (Vector((s * 0.050, 2.18, 1.270)), Vector((s * 0.050, 2.56, 1.265)), Vector((0, 0, 0.060))),
            (Vector((s * 0.440, 2.30, 1.275)), Vector((s * 0.440, 2.58, 1.270)), Vector((0, 0, 0.044))),
            (Vector((s * 0.580, 2.36, 1.275)), Vector((s * 0.580, 2.58, 1.272)), Vector((0, 0, 0.030))),
        ], [0.0, 0.25, 1.0], lambda band, row, outer: O if band == 1 else N)
    # Swept fin, tail hub mount and tail wheel
    kit.build_wing(p, [
        (Vector((0, 2.22, 1.340)), Vector((0, 2.70, 1.300)), Vector((0.090, 0, 0))),
        (Vector((0, 2.42, 1.660)), Vector((0, 2.76, 1.640)), Vector((0.075, 0, 0))),
        (Vector((0, 2.56, 1.900)), Vector((0, 2.80, 1.890)), Vector((0.055, 0, 0))),
    ], [0.0, 0.25, 1.0], lambda band, row, outer: O if band == 1 and row == 0 else N)
    p.tube((0.0, TAIL_HUB[1], TAIL_HUB[2]), (0.120, TAIL_HUB[1], TAIL_HUB[2]), [0.050, 0.042], 10, S)
    p.loft([((0, 2.46, 1.200), 0.06, 0.12, 0.015), ((0, 2.60, 0.960), 0.05, 0.07, 0.012)], S)
    p.tube((-0.040, 2.61, 0.930), (0.040, 2.61, 0.930), [0.080, 0.100, 0.100, 0.080], 12, T, stops=[0, 0.2, 0.8, 1])
    p.slab([(-0.045, 2.714, 1.320), (0.045, 2.714, 1.320), (0.045, 2.714, 1.245), (-0.045, 2.714, 1.245)], (0, 1, 0), 0.020, M, 0.005)


def build_canopy(p):
    """Stepped front and rear seats under one framed glasshouse."""
    profile = [(-1.90, 1.125, 0.22, 0.07, 0.025), (-1.60, 1.235, 0.38, 0.24, 0.09), (-1.22, 1.300, 0.45, 0.30, 0.11), (-1.10, 1.395, 0.47, 0.32, 0.11), (-0.72, 1.455, 0.49, 0.34, 0.12), (-0.38, 1.480, 0.47, 0.28, 0.10)]
    p.loft([((0, y, z), w, h, c) for y, z, w, h, c in profile], L, "y")
    for k in (1, 2, 4, 5):
        y, z, w, h, c = profile[k]
        p.loft([((0, y - 0.022, z), w + 0.020, h + 0.020, c), ((0, y + 0.022, z), w + 0.022, h + 0.022, c)], O if k == 5 else N, "y")


def build_main_rotor(p):
    x, y, z = p.origin
    p.tube((x, y, z - 0.060), (x, y, z + 0.085), [0.085, 0.150, 0.150, 0.080, 0.050], 14, S, stops=[0, 0.25, 0.6, 0.8, 1])
    for k in range(4):
        a = math.radians(45 + 90 * k)
        along = Vector((math.cos(a), math.sin(a), 0))
        p.tube(Vector((x, y, z)) + along * 0.11, Vector((x, y, z)) + along * 0.42, [0.045, 0.030], 8, S)
        rotor_blade(p, (x, y, z), along, (0, 0, 1), 0.36, MAIN_BLADE, 0.200, 0.030, S, tip_mat=O)


def build_tail_rotor(p):
    x, y, z = p.origin
    p.tube((x - 0.045, y, z), (x + 0.060, y, z), [0.070, 0.085, 0.085, 0.045], 12, S, stops=[0, 0.25, 0.7, 1])
    for k in range(4):
        a = math.radians(45 + 90 * k)
        rotor_blade(p, (x, y, z), (0, math.cos(a), math.sin(a)), (1, 0, 0), 0.065, TAIL_BLADE, 0.105, 0.020, S, tip_mat=O)


def build_chin_gun(p):
    x, y, z = p.origin
    p.tube((x, y, z + 0.090), (x, y, z - 0.030), [0.110, 0.110, 0.085], 12, S, stops=[0, 0.7, 1])
    p.loft([((0, y + 0.12, z - 0.030), 0.10, 0.11, 0.02), ((0, y - 0.18, z - 0.030), 0.11, 0.12, 0.02), ((0, y - 0.22, z - 0.030), 0.08, 0.09, 0.02)], S, "y")
    muzzle(p, (0, y - 0.20, z - 0.030), (0, y - 0.78, z - 0.030), 0.026, S, T, 10, radii=[1.3, 1.3, 1.0, 1.0, 1.5, 1.5], stops=[0, 0.28, 0.30, 0.80, 0.83, 1.0])


def build_pod(p):
    """Under-wing gun pod with a magenta thruster at the back."""
    x, y, z = p.origin
    p.block((x, y + 0.05, z + 0.135), (0.045, 0.200, 0.100), S, 0.008)
    p.tube((x, y - 0.34, z), (x, y + 0.42, z), [0.070, 0.104, 0.112, 0.112, 0.092, 0.092, 0.110, 0.110], 12, S, stops=[0, 0.05, 0.12, 0.60, 0.66, 0.74, 0.80, 1.0], paint={2: N, 1: O})
    p.tube((x, y + 0.400, z), (x, y + 0.455, z), [0.084, 0.080, 0.050], 12, M, stops=[0, 0.6, 1])
    for dx in (-0.032, 0.032):
        muzzle(p, (x + dx, y - 0.32, z), (x + dx, y - 0.50, z), 0.020, X, T, 8)


if __name__ == "__main__":
    kit.run("Razorwing", COLORS, build_robot, build_helicopter, ROBOT_POSE, preview_shots("razorwing", ROBOT_HEIGHT, "helicopter", (0, 0.15, 1.0), 14.4, back_off=3.0), alt_offset=4.4)
