"""Heavy robot frame and tank hull shared by build_dreadnought.py and build_mossback.py. Not run on its own.

Both sheets draw the same heavyweight build, so the limbs, hull, tracks and wheels live here. Heads, chests, weapons,
turrets and trim belong to each character's own script.

Materials go by position, so both scripts must list theirs in this order:
main colour, trim, joints, light, black rubber, bare metal, plates.
"""

import math

import mech_toolkit as kit
from mech_toolkit import Part, Vector, mirror
from mech_parts import chip, muzzle, prism

P, A, G, E, D, X, Q = range(7)

# Robot joints for the left (+X) side, before scaling to the robot's height
HIP = (0.200, 0.0, 1.26)
KNEE = (0.268, -0.015, 0.755)
ANKLE = (0.305, 0.025, 0.165)
SHOULDER = (0.505, 0.01, 1.975)
ELBOW = (0.660, 0.01, 1.505)
WRIST = (0.705, -0.015, 1.115)
NECK = (0.0, 0.0, 2.10)
WAIST = (0.0, 0.0, 1.44)
SHOULDER_WHEEL = (0.820, 0.030, 1.985)
SHIN_WHEEL = (0.455, 0.075, 0.400)

# Tank sizes in metres
HULL_LENGTH = 4.70
TRACK_X = 1.10       # centre of each track
TRACK_WIDTH = 0.46
WHEEL_RADIUS = 0.255
ROAD_WHEELS = [-1.38 + 0.46 * k for k in range(7)]
TURRET = (0.0, 0.18, 1.20)


# ---------------------------------------------------------------- robot

def build_limbs(torso, pelvis, collect, wheels=False):
    """Arms and legs for both sides. collect(part) registers each one. Returns the parts by name and the two grips."""
    made, grips = {}, {}
    for s, tag in ((1, "L"), (-1, "R")):
        def part(name, joint, parent):
            made[name + "_" + tag] = new = Part(name + "_" + tag, (joint[0] * s, joint[1], joint[2]), parent)
            collect(new)
            return new
        arm = part("Arm", SHOULDER, torso)
        build_arm(arm, s, wheels)
        forearm = part("Forearm", ELBOW, arm)
        build_forearm(forearm, s)
        hand = part("Hand", WRIST, forearm)
        grips[tag] = kit.build_fist(hand, WRIST, s, 1.45, G, P)
        leg = part("Leg", HIP, pelvis)
        build_thigh(leg, s)
        shin = part("Shin", KNEE, leg)
        build_shin(shin, s, wheels)
        if wheels:
            for name, spot, parent, r in (("ShoulderWheel", SHOULDER_WHEEL, arm, 0.150), ("ShinWheel", SHIN_WHEEL, shin, 0.180)):
                wheel = part(name, spot, parent)
                road_wheel(wheel, wheel.origin, s, r, 0.090, 14, E)
        foot = part("Foot", ANKLE, shin)
        build_foot(foot, s)
    return made, grips


def build_pelvis(p):
    p.loft([((0, 0.01, 1.15), 0.20, 0.19, 0.04), ((0, 0.01, 1.25), 0.29, 0.27, 0.05), ((0, 0, 1.46), 0.30, 0.24, 0.05)], G)
    p.loft([((0, 0, 1.300), 0.44, 0.28, 0.06), ((0, 0, 1.345), 0.54, 0.33, 0.07), ((0, 0, 1.415), 0.52, 0.32, 0.07), ((0, 0, 1.450), 0.42, 0.26, 0.06)], G)
    p.slab([(-0.135, -0.135, 1.435), (0.135, -0.135, 1.435), (0.115, -0.135, 1.260), (0.060, -0.120, 1.100), (-0.060, -0.120, 1.100), (-0.115, -0.135, 1.260)], (0, -1, 0), 0.080, P, 0.022)
    p.slab([(-0.12, 0.13, 1.43), (0.12, 0.13, 1.43), (0.08, 0.11, 1.17), (-0.08, 0.11, 1.17)], (0, 1, 0), 0.055, G)
    for s in (1, -1):
        p.slab(mirror(s, [(0.250, -0.12, 1.435), (0.250, 0.12, 1.435), (0.275, 0.10, 1.270), (0.275, 0, 1.220), (0.275, -0.10, 1.270)]), (s, 0, 0.1), 0.048, P)
        p.slab(mirror(s, [(0.150, -0.145, 1.430), (0.235, -0.135, 1.430), (0.255, -0.140, 1.300), (0.150, -0.145, 1.260)]), (s * 0.1, -1, 0), 0.045, A, 0.012)
        p.tube((s * 0.09, 0, HIP[2]), (s * 0.25, 0, HIP[2]), [0.09, 0.098, 0.08], 10, G)


def build_torso_core(p):
    """Waist, rib cage and back. The chest plates are added by each character."""
    p.loft([((0, 0, 1.42), 0.31, 0.23, 0.06), ((0, 0, 1.48), 0.285, 0.21, 0.055), ((0, 0, 1.56), 0.31, 0.23, 0.06), ((0, 0, 1.66), 0.43, 0.30, 0.07)], G)
    for z in (1.475, 1.530):
        p.slab([(-0.10, -0.10, z), (0.10, -0.10, z), (0.115, -0.10, z + 0.044), (-0.115, -0.10, z + 0.044)], (0, -1, 0), 0.038, G, 0.006)
    p.loft([((0, 0.01, 1.595), 0.40, 0.31, 0.08), ((0, 0.0, 1.72), 0.66, 0.44, 0.11), ((0, 0.0, 1.90), 0.88, 0.49, 0.13),
            ((0, 0.015, 2.035), 0.86, 0.43, 0.12), ((0, 0.03, 2.100), 0.52, 0.31, 0.09)], P, paint={(0, k): G for k in range(8)})
    # Back: central armour spine between two vented shoulder blocks
    p.loft([((0, 0.150, 1.56), 0.18, 0.12, 0.03), ((0, 0.225, 1.70), 0.27, 0.16, 0.04), ((0, 0.245, 2.02), 0.29, 0.17, 0.04), ((0, 0.190, 2.120), 0.20, 0.12, 0.03)], P)
    p.slab([(-0.075, 0.322, 1.990), (0.075, 0.322, 1.990), (0.075, 0.312, 1.760), (-0.075, 0.312, 1.760)], (0, 1, 0), 0.022, Q, 0.008)
    for s in (1, -1):
        p.slab(mirror(s, [(0.170, 0.200, 2.045), (0.375, 0.180, 2.020), (0.390, 0.190, 1.830), (0.240, 0.185, 1.690), (0.170, 0.195, 1.690)]), (0, 1, 0), 0.075, P, 0.018)
        for k in range(3):
            z = 1.930 - k * 0.062
            p.slab(mirror(s, [(0.205, 0.272, z + 0.018), (0.335, 0.262, z + 0.030), (0.335, 0.262, z + 0.002), (0.205, 0.272, z - 0.014)]), (0, 1, 0), 0.016, E, 0.004)
        # Collar plates
        p.slab(mirror(s, [(0.105, -0.17, 2.080), (0.260, -0.14, 2.080), (0.275, 0.14, 2.080), (0.115, 0.17, 2.080)]), (s * 0.28, 0, 1), 0.070, P)
        p.slab(mirror(s, [(0.365, -0.10, 1.90), (0.365, 0.10, 1.90), (0.290, 0.08, 1.72), (0.290, -0.08, 1.72)]), (s, 0, -0.3), 0.040, G)
    p.tube((0, 0.015, 2.05), (0, 0.005, 2.18), [0.100, 0.086, 0.090], 10, G)


def build_arm(p, s, wheels):
    x, _, z = SHOULDER
    p.tube((s * 0.34, 0.01, z), (s * (x + 0.10), 0.01, z), [0.085, 0.10, 0.10, 0.07], 10, G)
    # Thick, slightly drooping shoulder block with a plate on each face
    p.loft([((s * 0.415, 0.01, 2.035), 0.25, 0.28, 0.05), ((s * 0.470, 0.01, 2.045), 0.36, 0.39, 0.065), ((s * 0.670, 0.01, 2.030), 0.40, 0.41, 0.07),
            ((s * 0.755, 0.01, 2.015), 0.35, 0.35, 0.06)], P, "x")
    p.slab(mirror(s, [(0.465, -0.140, 2.222), (0.465, 0.160, 2.222), (0.720, 0.160, 2.205), (0.720, -0.140, 2.205)]), (s * 0.06, 0, 1), 0.034, P, 0.016)
    for f in (1, -1):
        y0 = 0.01 + f * 0.196
        p.slab(mirror(s, [(0.490, y0, 2.165), (0.700, y0, 2.160), (0.705, y0, 1.945), (0.500, y0, 1.930)]), (0, f, 0), 0.030, P, 0.014)
        y1 = 0.01 + f * 0.165
        p.slab(mirror(s, [(0.465, y1, 1.915), (0.735, y1, 1.915), (0.715, y1, 1.835), (0.490, y1, 1.830)]), (0, f, 0), 0.046, A, 0.012)
    p.slab(mirror(s, [(0.735, -0.16, 1.920), (0.735, 0.18, 1.920), (0.720, 0.15, 1.835), (0.720, -0.13, 1.835)]), (s, 0, -0.1), 0.044, A, 0.012)
    if wheels:
        p.tube((s * 0.72, SHOULDER_WHEEL[1], SHOULDER_WHEEL[2]), (s * 0.795, SHOULDER_WHEEL[1], SHOULDER_WHEEL[2]), [0.07, 0.07], 10, G)
    else:
        p.slab(mirror(s, [(0.750, -0.110, 2.135), (0.750, 0.130, 2.135), (0.755, 0.115, 1.955), (0.755, -0.095, 1.955)]), (s, 0, 0), 0.034, P, 0.014)
    p.loft([((s * 0.535, 0.01, 1.92), 0.17, 0.18, 0.045), ((s * 0.610, 0.01, 1.69), 0.15, 0.16, 0.045), ((s * 0.655, 0.01, 1.515), 0.12, 0.13, 0.035)], G)
    p.loft([((s * 0.572, 0.01, 1.835), 0.18, 0.20, 0.05), ((s * 0.588, 0.01, 1.780), 0.215, 0.235, 0.06), ((s * 0.618, 0.01, 1.660), 0.205, 0.225, 0.06), ((s * 0.632, 0.01, 1.615), 0.16, 0.18, 0.045)], Q)
    chip(p, mirror(s, [(0.620, -0.217, 2.150), (0.685, -0.217, 2.148), (0.665, -0.217, 2.120), (0.638, -0.217, 2.128)]), (0, -1, 0), X)
    chip(p, mirror(s, [(0.505, -0.217, 1.985), (0.535, -0.217, 1.965), (0.505, -0.217, 1.952)]), (0, -1, 0), X)


def build_forearm(p, s):
    ex, ey, ez = ELBOW
    p.tube((s * (ex - 0.095), ey, ez), (s * (ex + 0.095), ey, ez), [0.066, 0.084, 0.084, 0.066], 12, G)
    p.loft([((s * 0.662, 0.01, 1.505), 0.11, 0.12, 0.03), ((s * 0.684, 0.00, 1.32), 0.14, 0.15, 0.03), ((s * 0.704, -0.012, 1.105), 0.11, 0.11, 0.03)], G)
    # Barrel gauntlet with a trim cuff
    p.loft([((s * 0.668, 0.005, 1.460), 0.18, 0.19, 0.05), ((s * 0.674, 0.003, 1.415), 0.255, 0.275, 0.07), ((s * 0.690, -0.004, 1.265), 0.270, 0.290, 0.07),
            ((s * 0.696, -0.007, 1.205), 0.275, 0.295, 0.07), ((s * 0.701, -0.010, 1.150), 0.245, 0.262, 0.06), ((s * 0.703, -0.011, 1.120), 0.185, 0.195, 0.05)], P,
           paint={(3, k): A for k in range(8)} | {(4, k): A for k in range(8)} | {"end": G})
    p.slab(mirror(s, [(0.798, -0.095, 1.420), (0.798, 0.095, 1.420), (0.822, 0.088, 1.270), (0.822, -0.088, 1.270)]), (s, 0, 0.1), 0.030, P, 0.012)
    chip(p, mirror(s, [(0.625, -0.150, 1.300), (0.668, -0.152, 1.284), (0.640, -0.151, 1.270)]), (0, -1, 0), X)


def build_thigh(p, s):
    p.loft([((s * 0.210, 0, 1.24), 0.17, 0.18, 0.045), ((s * 0.238, 0, 1.01), 0.17, 0.19, 0.045), ((s * 0.266, -0.01, 0.775), 0.145, 0.155, 0.035)], G)
    p.loft([((s * 0.214, -0.004, 1.205), 0.185, 0.210, 0.055), ((s * 0.224, -0.008, 1.140), 0.255, 0.285, 0.07), ((s * 0.240, -0.010, 1.03), 0.258, 0.295, 0.075),
            ((s * 0.256, -0.012, 0.895), 0.215, 0.245, 0.06), ((s * 0.262, -0.012, 0.848), 0.165, 0.190, 0.05)], Q, paint={4: G})
    p.slab([(s * 0.232 - 0.075, -0.150, 1.125), (s * 0.232 + 0.075, -0.150, 1.125), (s * 0.252 + 0.060, -0.140, 0.930), (s * 0.252 - 0.060, -0.140, 0.930)], (0, -1, 0), 0.028, P, 0.012)
    p.slab(mirror(s, [(0.342, -0.08, 1.135), (0.342, 0.08, 1.135), (0.360, 0.065, 0.98), (0.360, 0, 0.925), (0.360, -0.065, 0.98)]), (s, 0, 0.1), 0.028, G)


def build_shin(p, s, wheels):
    kx, ky, kz = KNEE
    p.tube((s * (kx - 0.118), ky, kz), (s * (kx + 0.118), ky, kz), [0.072, 0.095, 0.095, 0.072], 12, G)
    x = s * kx
    p.slab([(x - 0.110, -0.095, 0.765), (x - 0.072, -0.082, 0.875), (x + 0.072, -0.082, 0.875), (x + 0.110, -0.095, 0.765), (x + 0.078, -0.115, 0.645), (x - 0.078, -0.115, 0.645)], (0, -1, 0.12), 0.080, A, 0.024)
    p.loft([((s * 0.270, -0.005, 0.755), 0.135, 0.145, 0.035), ((s * 0.287, 0.02, 0.46), 0.18, 0.20, 0.045), ((s * 0.304, 0.025, 0.14), 0.13, 0.13, 0.035)], G)
    p.loft([((s * 0.272, -0.008, 0.700), 0.195, 0.205, 0.055), ((s * 0.277, -0.002, 0.640), 0.270, 0.300, 0.075), ((s * 0.288, 0.010, 0.480), 0.300, 0.345, 0.08),
            ((s * 0.298, 0.008, 0.300), 0.312, 0.350, 0.08), ((s * 0.304, 0.002, 0.225), 0.318, 0.355, 0.08), ((s * 0.304, 0.002, 0.188), 0.265, 0.300, 0.07)], P)
    p.slab(mirror(s, [(0.200, -0.146, 0.590), (0.358, -0.146, 0.590), (0.392, -0.152, 0.300), (0.350, -0.152, 0.250), (0.250, -0.152, 0.250), (0.208, -0.152, 0.300)]), (0, -1, 0), 0.050, P, 0.020)
    p.slab(mirror(s, [(0.222, -0.196, 0.345), (0.378, -0.196, 0.345), (0.364, -0.196, 0.275), (0.238, -0.196, 0.275)]), (0, -1, 0), 0.018, A, 0.006)
    # Calf housing with light bars
    p.slab([(x - 0.085, 0.148, 0.615), (x + 0.095, 0.148, 0.615), (x + s * 0.03 + 0.095, 0.164, 0.330), (x + s * 0.03 - 0.095, 0.164, 0.330)], (0, 1, 0), 0.054, G, 0.016)
    for k in range(2):
        z = 0.530 - k * 0.075
        p.slab([(x + s * 0.012 - 0.064, 0.202, z), (x + s * 0.012 + 0.064, 0.202, z), (x + s * 0.012 + 0.064, 0.207, z - 0.042), (x + s * 0.012 - 0.064, 0.207, z - 0.042)], (0, 1, 0), 0.020, E, 0.005)
    if wheels:
        p.tube((s * 0.38, SHIN_WHEEL[1], SHIN_WHEEL[2]), (s * 0.432, SHIN_WHEEL[1], SHIN_WHEEL[2]), [0.08, 0.08], 10, G)
    else:
        p.tube((s * 0.425, 0.030, 0.300), (s * 0.476, 0.030, 0.300), [0.085, 0.085, 0.066], 12, G, stops=[0, 0.65, 1], paint={"end": Q})
        p.slab(mirror(s, [(0.436, -0.105, 0.600), (0.436, 0.105, 0.600), (0.448, 0.095, 0.420), (0.448, -0.095, 0.420)]), (s, 0, 0.1), 0.024, P, 0.010)
    chip(p, mirror(s, [(0.330, -0.197, 0.570), (0.354, -0.197, 0.565), (0.360, -0.197, 0.505), (0.342, -0.197, 0.535)]), (0, -1, 0), X)
    chip(p, mirror(s, [(0.222, -0.198, 0.430), (0.248, -0.198, 0.415), (0.224, -0.198, 0.390)]), (0, -1, 0), X)


def build_foot(p, s):
    ax, ay, az = ANKLE
    p.tube((s * (ax - 0.135), ay, az), (s * (ax + 0.135), ay, az), [0.06, 0.08, 0.08, 0.06], 10, G)
    x = s * (ax + 0.008)
    p.loft([((x, 0.225, 0.046), 0.22, 0.092, 0.018), ((x, 0.165, 0.046), 0.290, 0.092, 0.018), ((x, -0.205, 0.046), 0.345, 0.092, 0.018), ((x, -0.350, 0.042), 0.285, 0.084, 0.018), ((x, -0.390, 0.036), 0.20, 0.068, 0.018)], G, "y")
    p.loft([((x, 0.195, 0.130), 0.18, 0.13, 0.035), ((x, 0.135, 0.145), 0.245, 0.17, 0.045), ((x, -0.065, 0.152), 0.275, 0.185, 0.055), ((x, -0.205, 0.118), 0.288, 0.12, 0.04), ((x, -0.245, 0.104), 0.275, 0.09, 0.03)], P, "y", paint={"start": G})
    p.loft([((x, -0.220, 0.110), 0.318, 0.100, 0.035), ((x, -0.315, 0.096), 0.282, 0.080, 0.030), ((x, -0.370, 0.080), 0.200, 0.048, 0.018)], A, "y")
    p.slab([(x + s * 0.128, -0.13, 0.102), (x + s * 0.128, 0.13, 0.102), (x + s * 0.112, 0.09, 0.212), (x + s * 0.112, -0.05, 0.212)], (s, 0, 0.1), 0.030, P)


# ---------------------------------------------------------------- tank

def road_wheel(p, centre, s, r, width, sides, hub):
    """Low-cost wheel: rubber rim, dished plate and a hub cap on the outer face."""
    x, y, z = centre
    p.tube((x - s * width / 2, y, z), (x + s * width / 2, y, z), [r, r, 0.74 * r, 0.68 * r], sides, D, stops=[0, 1.0, 1.0, 0.76], paint={2: Q, "end": Q})
    p.tube((x + s * width * 0.18, y, z), (x + s * width * 0.56, y, z), [0.34 * r, 0.24 * r], 8, G, paint={"end": hub})


def track_path():
    """Outline of the inner face of the belt in (y, z), wrapped round the end wheels and the road wheels."""
    circles = [(-1.93, 0.545, 0.215), (1.93, 0.560, 0.230), (ROAD_WHEELS[0], WHEEL_RADIUS + 0.09, WHEEL_RADIUS), (ROAD_WHEELS[-1], WHEEL_RADIUS + 0.09, WHEEL_RADIUS)]
    cloud = sorted({(round(cy + r * math.cos(a), 5), round(cz + r * math.sin(a), 5)) for cy, cz, r in circles for a in (2 * math.pi * k / 20 for k in range(20))})

    def chain(points):
        out = []
        for q in points:
            while len(out) >= 2 and (out[-1][0] - out[-2][0]) * (q[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (q[0] - out[-2][0]) <= 1e-9:
                out.pop()
            out.append(q)
        return out[:-1]
    hull = chain(cloud) + chain(cloud[::-1])  # counter-clockwise
    steps, total = [], 0.0
    for a, b in zip(hull, hull[1:] + hull[:1]):
        length = math.hypot(b[0] - a[0], b[1] - a[1])
        steps.append((total, length, a, b))
        total += length
    count, path = 40, []
    for k in range(count):
        d = total * k / count
        start, length, a, b = next(step for step in reversed(steps) if step[0] <= d + 1e-9)
        t = (d - start) / length
        path.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return path


def build_track(p, s):
    """Rubber belt with a raised pad on every second link."""
    path = track_path()
    n, half = len(path), TRACK_WIDTH / 2
    normals = []
    for i in range(n):
        a, b = path[i - 1], path[(i + 1) % n]
        d = Vector((b[1] - a[1], a[0] - b[0], 0)).normalized()
        normals.append((d.x, d.y))
    x = s * TRACK_X
    points, faces = [], []
    for (y, z), (ny, nz) in zip(path, normals):
        for dx, lift in ((-half, 0.0), (half, 0.0), (half, 0.050), (-half, 0.050)):
            points.append((x + dx, y + ny * lift, z + nz * lift))
    for i in range(n):
        j = (i + 1) % n
        for k in range(4):
            faces.append((4 * i + k, 4 * i + (k + 1) % 4, 4 * j + (k + 1) % 4, 4 * j + k))
    p.add(points, faces, D)
    for i in range(0, n, 2):
        j = (i + 1) % n
        out = Vector((0, normals[i][0] + normals[j][0], normals[i][1] + normals[j][1])).normalized()
        a, b = Vector((0, *path[i])), Vector((0, *path[j]))
        a, b = a + (b - a) * 0.10 + out * 0.040, b + (a - b) * 0.10 + out * 0.040
        side = Vector((half + 0.012, 0, 0))
        base = [q + Vector((x, 0, 0)) for q in (a - side, a + side, b + side, b - side)]
        top = [q + out * 0.036 for q in base]
        p.add(base + top, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], G)


def build_running_gear(root, collect):
    for s, tag in ((1, "L"), (-1, "R")):
        track = Part("Track_" + tag, (s * TRACK_X, 0, 0.50), root)
        build_track(track, s)
        collect(track)
        spots = [(y, WHEEL_RADIUS + 0.09, WHEEL_RADIUS - 0.004) for y in ROAD_WHEELS]
        for k, (y, z, r) in enumerate([(-1.93, 0.545, 0.205)] + spots + [(1.93, 0.560, 0.220)]):
            name = "DriveWheel_F" if k == 0 else "DriveWheel_R" if k == len(spots) + 1 else "RoadWheel_%d" % k
            wheel = Part(name + ("_" if k in range(1, len(spots) + 1) else "") + tag, (s * TRACK_X, y, z), root)
            road_wheel(wheel, wheel.origin, s, r, TRACK_WIDTH * 0.92, 12, E if k in (0, len(spots) + 1) else X)
            collect(wheel)


def build_hull(p, corner):
    """Sloped hull with skirts. corner is the material of the front fender caps."""
    front, back = -HULL_LENGTH / 2, HULL_LENGTH / 2
    prism(p, [(front + 0.16, 0.42), (front + 0.02, 0.70), (front + 0.10, 0.80), (back - 0.10, 0.92), (back - 0.04, 0.70), (back - 0.24, 0.36), (front + 0.42, 0.28)], -0.82, 0.82, P, paint={5: G, 6: G})
    prism(p, [(front + 0.06, 0.74), (front + 0.62, 1.05), (back - 0.40, 1.08), (back - 0.03, 0.98), (back - 0.05, 0.76)], -0.93, 0.93, P)
    p.slab([(-0.42, front + 0.66, 1.050), (0.42, front + 0.66, 1.050), (0.42, front + 1.05, 1.058), (-0.42, front + 1.05, 1.058)], (0, 0, 1), 0.030, Q, 0.010)
    p.slab([(-0.86, back - 1.20, 1.074), (0.86, back - 1.20, 1.074), (0.86, back - 0.50, 1.076), (-0.86, back - 0.50, 1.076)], (0, 0, 1), 0.050, P, 0.016)
    for k in range(4):
        y = back - 1.10 + 0.15 * k
        p.slab([(-0.55, y, 1.124), (0.55, y, 1.124), (0.55, y + 0.075, 1.124), (-0.55, y + 0.075, 1.124)], (0, 0, 1), 0.018, G, 0.006)
    p.slab([(-0.52, front + 0.055, 0.710), (0.52, front + 0.055, 0.710), (0.50, front + 0.150, 0.490), (-0.50, front + 0.150, 0.490)], (0, -1, -0.45), 0.030, Q, 0.010)
    for s in (1, -1):
        # Fenders over the tracks, then five skirt panels
        prism(p, [(front + 0.00, 0.72), (front + 0.30, 1.00), (back - 0.40, 1.03), (back + 0.02, 0.95), (back + 0.02, 0.84), (front + 0.20, 0.84)], s * 0.84, s * 1.36, P)
        p.slab(mirror(s, [(0.86, front + 0.02, 0.765), (1.35, front + 0.02, 0.765), (1.35, front + 0.33, 1.022), (0.86, front + 0.33, 1.022)]), (0, -0.62, 1), 0.040, corner, 0.014)
        p.slab(mirror(s, [(0.88, back - 0.34, 1.034), (1.34, back - 0.34, 1.034), (1.34, back - 0.00, 0.968), (0.88, back - 0.00, 0.968)]), (0, 0.2, 1), 0.034, corner, 0.012)
        for k in range(5):
            y0, y1 = -1.96 + 0.80 * k, -1.96 + 0.80 * (k + 1) - 0.022
            drop = 0.09 if k in (0, 4) else 0.0
            p.slab(mirror(s, [(1.355, y0, 0.965), (1.355, y1, 0.965), (1.355, y1, 0.610 + (drop if k == 4 else 0)), (1.355, y0, 0.610 + (drop if k == 0 else 0))]), (s, 0, 0), 0.040, P, 0.012)
        chip(p, mirror(s, [(1.396, -1.10, 0.945), (1.396, -0.96, 0.950), (1.396, -1.02, 0.915)]), (s, 0, 0), X)
        chip(p, mirror(s, [(1.396, 0.62, 0.640), (1.396, 0.74, 0.632), (1.396, 0.70, 0.665)]), (s, 0, 0), X)
        # Head and tail lights
        p.slab(mirror(s, [(0.60, front + 0.045, 0.800), (0.78, front + 0.045, 0.800), (0.78, front + 0.010, 0.745), (0.60, front + 0.010, 0.745)]), (0, -1, 0.35), 0.045, E, 0.008)
        p.slab(mirror(s, [(0.92, back - 0.01, 0.930), (1.28, back - 0.01, 0.930), (1.28, back - 0.01, 0.865), (0.92, back - 0.01, 0.865)]), (0, 1, 0), 0.050, E, 0.008)
        p.tube((s * 0.45, back - 0.12, 0.700), (s * 0.45, back + 0.045, 0.700), [0.110, 0.115, 0.090, 0.084], 12, G, stops=[0, 0.96, 1.0, 0.72], paint={2: D, "end": E})


def build_main_cannon(p, length, radius, tip):
    """Stepped barrel with a sleeve and a muzzle brake. The origin sits at the mantlet, so it can tilt."""
    x, y, z = p.origin
    p.loft([((0, y + 0.10, z), 0.52, 0.34, 0.08), ((0, y - 0.10, z), 0.46, 0.32, 0.08), ((0, y - 0.24, z), 0.32, 0.27, 0.07)], G, "y")
    muzzle(p, (0, y - 0.18, z), (0, y - length, z), radius, P, D, 14,
           radii=[1.55, 1.55, 1.30, 1.30, 1.0, 1.0, 1.42, 1.42], stops=[0, 0.16, 0.18, 0.36, 0.385, 0.84, 0.86, 1.0])
    for t, r, w in ((0.17, 1.66, 0.035), (0.37, 1.42, 0.035)):
        at = y - 0.18 - (length - 0.18) * t
        p.tube((0, at + w, z), (0, at - w, z), [r * radius, r * radius], 14, G)
    at = y - length
    p.tube((0, at + 0.30, z), (0, at + 0.02, z), [1.50 * radius, 1.56 * radius, 1.56 * radius, 1.50 * radius], 14, tip, stops=[0, 0.06, 0.94, 1])


def build_top_gun(p, body):
    """Small remote gun on the turret roof."""
    x, y, z = p.origin
    p.tube((x, y, z - 0.02), (x, y, z + 0.060), [0.110, 0.090], 12, G)
    p.loft([((x, y + 0.24, z + 0.135), 0.15, 0.13, 0.03), ((x, y + 0.20, z + 0.135), 0.20, 0.18, 0.04), ((x, y - 0.14, z + 0.135), 0.20, 0.18, 0.04), ((x, y - 0.20, z + 0.135), 0.14, 0.13, 0.03)], body, "y")
    muzzle(p, (x, y - 0.18, z + 0.135), (x, y - 0.66, z + 0.135), 0.030, G, D, 8, radii=[1.3, 1.3, 1.0, 1.0, 1.5, 1.5], stops=[0, 0.30, 0.33, 0.80, 0.84, 1.0])
