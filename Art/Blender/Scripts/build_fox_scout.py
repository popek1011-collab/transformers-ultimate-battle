"""Build the Fox Scout (robot + sports car) from an empty scene.

    blender --background --python Art/Blender/Scripts/build_fox_scout.py

Writes the .blend, two Unity FBX files, and three preview renders (paths below).
Options go after a lone "--":
    --no-render      skip the preview renders
    --out DIR        write everything under DIR instead of the repo root
    --samples N      preview render quality (default 32)
    --views DIR      also render front / side / back / top check views to DIR

Axes: models face Blender -Y with +Z up, which the FBX export turns into Unity +Z forward, +Y up.
The robot's right hand is therefore on -X. All sizes are in metres.
"""

import math
import os
import sys

import bpy  # first: the pip build of Blender only exposes bmesh after this
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# ---------------------------------------------------------------- tunables

COLORS = {  # sRGB, read off the palette swatches on the concept sheet
    "Orange": (0.93, 0.40, 0.03),
    "White": (0.90, 0.90, 0.88),
    "Charcoal": (0.13, 0.14, 0.17),
    "Cyan_Emissive": (0.00, 0.78, 0.98),
}
CYAN_GLOW = 1.0

ROBOT_HEIGHT = 4.40        # sole to ear tip; close to the other heroes in the game
ROBOT_TRI_BUDGET = 8000
CAR_TRI_BUDGET = 6000

# Robot joints for the left (+X) side, before scaling to ROBOT_HEIGHT
HIP = (0.145, 0.0, 1.29)
KNEE = (0.205, -0.01, 0.74)
ANKLE = (0.245, 0.02, 0.15)
SHOULDER = (0.375, 0.0, 1.95)
ELBOW = (0.475, 0.0, 1.55)
WRIST = (0.535, -0.01, 1.19)
NECK = (0.0, 0.0, 2.10)
WAIST = (0.0, 0.0, 1.47)

CAR_LENGTH = 4.00
CAR_HALF_WIDTH = 0.90
WHEEL_RADIUS = 0.365
WHEEL_WIDTH = 0.27
WHEEL_TRACK = 0.765        # centre line to wheel centre
FRONT_AXLE = 0.84          # distance back from the nose
REAR_AXLE = 3.23
ARCH_RADIUS = 0.412

CANNON_BAY = (1.80, 2.62)  # roof opening, distance back from the nose
CANNON_BAY_HALF_WIDTH = 0.17
CANNON_ARM = 0.34          # hinge to gun pivot
CANNON_DEPLOY_DEGREES = 85.0

BLEND_CAR_OFFSET = 3.0     # car stands beside the robot in the .blend only

BLEND_PATH = "Art/Blender/FoxScout/fox_scout.blend"
FBX_DIR = "Assets/_Project/Art/Models/FoxScout"
RENDER_DIR = "docs/concept-art/models"

O, W, C, E = 0, 1, 2, 3
MATERIAL_ORDER = ("Orange", "White", "Charcoal", "Cyan_Emissive")
SHARP_ANGLE = math.radians(32)


# ---------------------------------------------------------------- mesh toolkit

class Part:
    """Collects closed panels in world space, then becomes one object with its own pivot."""

    def __init__(self, name, origin=(0, 0, 0), parent=None):
        self.name = name
        self.origin = Vector(origin)
        self.parent = parent
        self.bm = bmesh.new()
        self.matrix = Matrix.Identity(4)
        self.object = None

    def add(self, points, faces, mats, bevel=0.0):
        """faces: index tuples. mats: one id, or one id per face."""
        tmp = bmesh.new()
        verts = [tmp.verts.new(self.matrix @ Vector(p)) for p in points]
        for i, face in enumerate(faces):
            f = tmp.faces.new([verts[k] for k in face])
            f.material_index = mats if isinstance(mats, int) else mats[i]
        bmesh.ops.remove_doubles(tmp, verts=tmp.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
        if tmp.calc_volume(signed=True) < 0:  # thin curved strips can fool the recalc; Unity would cull them
            bmesh.ops.reverse_faces(tmp, faces=tmp.faces)
        if bevel > 0:
            edges = [e for e in tmp.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(35)]
            bmesh.ops.bevel(tmp, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True, material=-1)
        self._merge(tmp)

    def _merge(self, tmp):
        mesh = bpy.data.meshes.new("tmp")
        tmp.to_mesh(mesh)
        tmp.free()
        self.bm.from_mesh(mesh)
        bpy.data.meshes.remove(mesh)

    def loft(self, sections, mat=O, axis="z", bevel=0.0, paint=None):
        """Skin through chamfered-rectangle sections.

        section = (centre, width, depth, chamfer). For axis z the ring lies in XY, for y in XZ, for x in YZ.
        paint maps (band, side) or side to a material. Sides run front, front-left, left, back-left, back,
        back-right, right, front-right for axis z.
        """
        points, faces, mats = [], [], []
        for centre, width, depth, chamfer in sections:
            w, d = width / 2, depth / 2
            c = min(chamfer, w * 0.95, d * 0.95)
            ring = [(-w + c, -d), (w - c, -d), (w, -d + c), (w, d - c), (w - c, d), (-w + c, d), (-w, d - c), (-w, -d + c)]
            for a, b in ring:
                offset = {"z": (a, b, 0), "y": (a, 0, b), "x": (0, a, b)}[axis]
                points.append(Vector(centre) + Vector(offset))
        paint = paint or {}
        for band in range(len(sections) - 1):
            for side in range(8):
                a, b = band * 8 + side, band * 8 + (side + 1) % 8
                faces.append((a, b, b + 8, a + 8))
                mats.append(paint.get((band, side), paint.get(side, mat)))
        for base, key in ((0, "start"), ((len(sections) - 1) * 8, "end")):
            for quad in ((0, 1, 2, 7), (7, 2, 3, 6), (6, 3, 4, 5)):
                faces.append(tuple(base + k for k in quad))
                mats.append(paint.get(key, mat))
        self.add(points, faces, mats, bevel)

    def tube(self, p0, p1, radii, sides=10, mat=C, paint=None, stops=None, inner=None):
        """Round part from p0 to p1. radii are spread along it unless stops (0..1) are given."""
        p0, p1 = Vector(p0), Vector(p1)
        axis = (p1 - p0).normalized()
        u = axis.orthogonal().normalized()
        v = axis.cross(u)
        stops = stops or [i / (len(radii) - 1) for i in range(len(radii))]
        points, faces, mats = [], [], []
        for r, t in zip(radii, stops):
            for i in range(sides):
                a = 2 * math.pi * (i + 0.5) / sides
                points.append(p0.lerp(p1, t) + (u * math.cos(a) + v * math.sin(a)) * r)
        paint = paint or {}
        for band in range(len(radii) - 1):
            for i in range(sides):
                j = (i + 1) % sides
                faces.append((band * sides + i, band * sides + j, (band + 1) * sides + j, (band + 1) * sides + i))
                mats.append(paint.get(band, mat))
        for base, key in ((0, "start"), ((len(radii) - 1) * sides, "end")):
            for k in range(sides // 2 - 1):  # quad strip across the cap
                faces.append((base + k, base + k + 1, base + sides - 2 - k, base + sides - 1 - k))
                mats.append(paint.get(key, mat))
        self.add(points, faces, mats)

    def slab(self, outline, out, thick, mat=O, inset=0.012, side_mat=None):
        """Armour plate: outline is its back edge, raised by thick along out, with a light chamfer."""
        pts = [Vector(p) for p in outline]
        out = Vector(out).normalized()
        mid = sum(pts, Vector()) / len(pts)
        n = len(pts)
        inset = min(inset, thick * 0.6)
        rings = [pts, [p + out * (thick - inset) for p in pts]]
        top = []
        for i, p in enumerate(pts):  # inset along the corner bisector, for an even chamfer
            a, b = (pts[i - 1] - p).normalized(), (pts[(i + 1) % n] - p).normalized()
            toward = mid - p
            toward -= out * toward.dot(out)
            sine = max(0.35, math.sqrt(max(0.0, (1 - a.dot(b)) / 2)))
            bisector = a + b
            bisector -= out * bisector.dot(out)  # stay in the plate, even when the outline wraps a curve
            if bisector.length < 0.05 or bisector.dot(toward) < 0:
                bisector = toward
            top.append(p + bisector.normalized() * min(inset / sine, toward.length * 0.45) + out * thick)
        rings.append(top)
        points = [p for ring in rings for p in ring]
        faces, mats = [], []
        for band in range(2):
            for i in range(n):
                j = (i + 1) % n
                faces.append((band * n + i, band * n + j, (band + 1) * n + j, (band + 1) * n + i))
                mats.append(mat if side_mat is None or band else side_mat)
        for base in (0, 2 * n):
            for face in strip_cap(n):
                faces.append(tuple(base + k for k in face))
                mats.append(mat)
        self.add(points, faces, mats)

    def block(self, centre, size, mat=C, bevel=0.01):
        (x, y, z), (w, d, h) = centre, size
        pts = [(x + sx * w / 2, y + sy * d / 2, z + sz * h / 2) for sz in (-1, 1) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        faces = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        self.add(pts, faces, mat, bevel)

    def finish(self, materials, collection, scale=1.0):
        origin = self.origin * scale
        for v in self.bm.verts:
            v.co = v.co * scale - origin
        self.bm.normal_update()
        for f in self.bm.faces:
            f.smooth = True
        for e in self.bm.edges:
            e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < SHARP_ANGLE \
                and e.link_faces[0].material_index == e.link_faces[1].material_index
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        if hasattr(mesh, "use_auto_smooth"):  # Blender 4.0 and older need this for sharp edges
            mesh.use_auto_smooth = True
            mesh.auto_smooth_angle = math.pi
        for name in MATERIAL_ORDER:
            mesh.materials.append(materials[name])
        self.object = bpy.data.objects.new(self.name, mesh)
        collection.objects.link(self.object)
        attach(self.object, origin, self.parent.object if isinstance(self.parent, Part) else self.parent)
        return self.object


def strip_cap(n):
    """Cap an n-gon with quads, plus one triangle when n is odd."""
    faces, lo, hi = [], 0, n - 1
    while hi - lo >= 3:
        faces.append((lo, lo + 1, hi - 1, hi))
        lo, hi = lo + 1, hi - 1
    if hi - lo == 2:
        faces.append((lo, lo + 1, hi))
    return faces


def attach(obj, world_position, parent):
    obj.parent = parent
    base = Vector()
    while parent is not None:
        base += parent.location
        parent = parent.parent
    obj.location = Vector(world_position) - base


def curve(keys):
    """Smooth interpolation through (x, y) keys without overshooting flat runs."""
    xs, ys = [k[0] for k in keys], [k[1] for k in keys]
    slopes = [(ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]) for i in range(len(xs) - 1)]
    tangents = [slopes[0]]
    for a, b in zip(slopes, slopes[1:]):
        tangents.append(0.0 if a * b <= 0 else 2 * a * b / (a + b))
    tangents.append(slopes[-1])

    def sample(x):
        x = min(max(x, xs[0]), xs[-1])
        i = max(k for k in range(len(xs) - 1) if xs[k] <= x)
        h = xs[i + 1] - xs[i]
        t = (x - xs[i]) / h
        return ((2 * t ** 3 - 3 * t * t + 1) * ys[i] + (t ** 3 - 2 * t * t + t) * h * tangents[i]
                + (3 * t * t - 2 * t ** 3) * ys[i + 1] + (t ** 3 - t * t) * h * tangents[i + 1])
    return sample


# ---------------------------------------------------------------- robot

def build_robot(materials, collection):
    root = bpy.data.objects.new("FoxScout_Robot", None)
    root.empty_display_size = 0.3
    collection.objects.link(root)

    pelvis = Part("Pelvis", (0.0, 0.0, 1.36), root)
    build_pelvis(pelvis)
    torso = Part("Torso", WAIST, pelvis)
    build_torso(torso)
    head = Part("Head", NECK, torso)
    build_head(head)
    parts = [pelvis, torso, head]

    for side, tag in ((1, "L"), (-1, "R")):
        def at(p, s=side):
            return (p[0] * s, p[1], p[2])
        arm = Part("Arm_" + tag, at(SHOULDER), torso)
        build_arm(arm, side)
        forearm = Part("Forearm_" + tag, at(ELBOW), arm)
        build_forearm(forearm, side)
        hand = Part("Hand_" + tag, at(WRIST), forearm)
        build_hand(hand, side)
        leg = Part("Leg_" + tag, at(HIP), pelvis)
        build_thigh(leg, side)
        shin = Part("Shin_" + tag, at(KNEE), leg)
        build_shin(shin, side)
        foot = Part("Foot_" + tag, at(ANKLE), shin)
        build_foot(foot, side)
        parts += [arm, forearm, hand, leg, shin, foot]
        grip = (WRIST[0] * side, WRIST[1] - 0.01, WRIST[2] - 0.105)
        if side < 0:
            weapon = Part("Pistol", grip, hand)
            build_pistol(weapon, grip)
        else:
            weapon = Part("Dagger", grip, hand)
            build_dagger(weapon, grip)
        parts.append(weapon)

    top = max(v.co.z for v in head.bm.verts)
    low = min(v.co.z for p in parts for v in p.bm.verts)
    assert abs(low) < 1e-4, "robot soles must sit on z = 0"
    for part in parts:
        part.finish(materials, collection, ROBOT_HEIGHT / top)
    return root


def build_pelvis(p):
    p.loft([((0, 0.01, 1.22), 0.15, 0.15, 0.03), ((0, 0.01, 1.30), 0.22, 0.20, 0.04), ((0, 0, 1.48), 0.23, 0.18, 0.05)], C)
    p.loft([((0, 0, 1.335), 0.33, 0.235, 0.06), ((0, 0, 1.375), 0.40, 0.265, 0.07), ((0, 0, 1.43), 0.39, 0.26, 0.07),
            ((0, 0, 1.455), 0.34, 0.22, 0.06)], O)
    # Front and rear skirt plates
    p.slab([(-0.105, -0.115, 1.45), (0.105, -0.115, 1.45), (0.085, -0.115, 1.29), (0.04, -0.10, 1.17), (-0.04, -0.10, 1.17), (-0.085, -0.115, 1.29)], (0, -1, 0), 0.055, O)
    p.slab([(-0.09, 0.115, 1.44), (0.09, 0.115, 1.44), (0.06, 0.10, 1.22), (-0.06, 0.10, 1.22)], (0, 1, 0), 0.045, O)
    for s in (1, -1):
        p.slab([(s * 0.185, -0.09, 1.445), (s * 0.185, 0.09, 1.445), (s * 0.205, 0.075, 1.29), (s * 0.205, 0, 1.255), (s * 0.205, -0.075, 1.29)], (s, 0, 0.1), 0.035, O)
        p.tube((s * 0.07, 0, HIP[2]), (s * 0.18, 0, HIP[2]), [0.07, 0.075, 0.06], 10, C)


def build_torso(p):
    # Slim charcoal waist with stacked bands
    p.loft([((0, 0, 1.44), 0.23, 0.17, 0.05), ((0, 0, 1.50), 0.205, 0.155, 0.05), ((0, 0, 1.58), 0.22, 0.17, 0.05), ((0, 0, 1.68), 0.30, 0.21, 0.06)], C)
    for z in (1.505, 1.555):
        p.slab([(-0.065, -0.07, z), (0.065, -0.07, z), (0.075, -0.07, z + 0.037), (-0.075, -0.07, z + 0.037)], (0, -1, 0), 0.03, C, 0.006)
    # Chest: broad at the shoulders, tapering hard to the waist
    p.loft([((0, 0.005, 1.63), 0.27, 0.22, 0.06), ((0, 0, 1.75), 0.44, 0.31, 0.09), ((0, 0, 1.90), 0.56, 0.35, 0.10),
            ((0, 0.01, 2.01), 0.51, 0.31, 0.09), ((0, 0.02, 2.065), 0.33, 0.22, 0.07)], O,
           paint={(0, k): C for k in range(8)})
    for s in (1, -1):
        # White V trim under the chest, orange breast plates above it
        p.slab([(0, -0.125, 1.715), (s * 0.235, -0.115, 1.90), (s * 0.255, -0.105, 1.80), (s * 0.09, -0.09, 1.625), (0, -0.095, 1.595)], (0, -1, -0.12), 0.075, W)
        p.slab([(s * 0.004, -0.15, 2.00), (s * 0.12, -0.14, 2.035), (s * 0.235, -0.135, 1.985), (s * 0.24, -0.14, 1.905), (s * 0.004, -0.15, 1.725)], (0, -1, 0.05), 0.075, O)
        # Chevron badge (plain double V, original to the sheet)
        p.slab([(0, -0.223, 1.835), (s * 0.062, -0.218, 1.925), (s * 0.062, -0.218, 1.892), (0, -0.223, 1.795)], (0, -1, 0.05), 0.012, W, 0.003)
        p.slab([(0, -0.223, 1.775), (s * 0.034, -0.221, 1.823), (s * 0.034, -0.221, 1.795), (0, -0.223, 1.742)], (0, -1, 0.05), 0.012, W, 0.003)
        # Collar, side intake, back plates
        p.slab([(s * 0.075, -0.115, 2.045), (s * 0.15, -0.09, 2.045), (s * 0.15, 0.10, 2.045), (s * 0.085, 0.12, 2.045)], (s * 0.25, 0, 1), 0.05, O)
        p.slab([(s * 0.232, -0.075, 1.86), (s * 0.232, 0.07, 1.86), (s * 0.19, 0.055, 1.735), (s * 0.19, -0.055, 1.735)], (s, 0, -0.3), 0.03, C)
        p.slab([(s * 0.05, 0.145, 2.03), (s * 0.215, 0.135, 2.00), (s * 0.235, 0.14, 1.89), (s * 0.12, 0.12, 1.75), (s * 0.05, 0.12, 1.75)], (0, 1, 0), 0.055, O)
        p.slab([(s * 0.05, 0.115, 1.74), (s * 0.12, 0.115, 1.74), (s * 0.235, 0.13, 1.88), (s * 0.235, 0.125, 1.825), (s * 0.11, 0.095, 1.665), (s * 0.05, 0.095, 1.665)], (0, 1, 0), 0.05, W)
    p.loft([((0, 0.10, 1.52), 0.06, 0.06, 0.015), ((0, 0.14, 1.70), 0.075, 0.08, 0.02), ((0, 0.175, 1.90), 0.08, 0.08, 0.02), ((0, 0.13, 2.05), 0.07, 0.07, 0.02)], C)
    p.tube((0, 0.015, 2.03), (0, 0.005, 2.15), [0.068, 0.058, 0.06], 10, C)


def build_head(p):
    # Helmet shell: narrow jaw, long crown
    p.loft([((0, 0.02, 2.135), 0.13, 0.15, 0.035), ((0, 0.005, 2.20), 0.205, 0.225, 0.055), ((0, 0.0, 2.285), 0.235, 0.265, 0.07),
            ((0, 0.01, 2.36), 0.205, 0.24, 0.07), ((0, 0.02, 2.41), 0.11, 0.15, 0.045)], O,
           paint={(1, 0): C, (1, 1): C, (1, 7): C, (0, 0): C})
    # Visor: charcoal surround with a glowing swept V
    p.loft([((0, -0.09, 2.215), 0.19, 0.10, 0.045), ((0, -0.093, 2.285), 0.215, 0.11, 0.05)], C)
    for s in (1, -1):
        p.slab([(s * 0.010, -0.140, 2.222), (s * 0.058, -0.140, 2.226), (s * 0.112, -0.088, 2.256), (s * 0.118, -0.084, 2.286), (s * 0.058, -0.140, 2.268), (s * 0.010, -0.140, 2.247)],
               (s * 0.25, -1, 0), 0.018, E, 0.004)
        # Angry brow that overhangs the visor
        p.slab([(0, -0.125, 2.252), (s * 0.062, -0.122, 2.277), (s * 0.125, -0.07, 2.298), (s * 0.118, -0.05, 2.345), (s * 0.055, -0.095, 2.365), (0, -0.105, 2.365)], (s * 0.12, -1, 0.25), 0.036, O, 0.012)
        p.slab([(0, -0.156, 2.330), (s * 0.042, -0.146, 2.372), (s * 0.042, -0.146, 2.350), (0, -0.156, 2.304)], (0, -1, 0.35), 0.010, W, 0.003)
        # Cheek guards sweep back like fur tufts
        p.slab([(s * 0.095, -0.105, 2.235), (s * 0.108, 0.00, 2.265), (s * 0.108, 0.075, 2.285), (s * 0.098, 0.03, 2.185), (s * 0.078, -0.03, 2.115), (s * 0.072, -0.105, 2.130)], (s, 0, 0), 0.035, O)
        p.slab([(s * 0.085, -0.105, 2.205), (s * 0.095, -0.01, 2.195), (s * 0.075, -0.045, 2.10), (s * 0.055, -0.115, 2.105)], (s, -0.35, -0.1), 0.045, W)
        build_ear(p, s)
    # Angular white faceplate: a short fox wedge with a centre crease, no nose or mouth
    p.loft([((0, -0.07, 2.165), 0.160, 0.125, 0.035), ((0, -0.125, 2.162), 0.118, 0.105, 0.035), ((0, -0.172, 2.166), 0.036, 0.072, 0.012)], W, "y")
    p.loft([((0, 0.10, 2.19), 0.12, 0.07, 0.02), ((0, 0.125, 2.27), 0.13, 0.06, 0.02), ((0, 0.10, 2.35), 0.09, 0.07, 0.02)], C)


def build_ear(p, s):
    """Tall helmet fin: hollow-looking front with a white inner face."""
    base = [(0.030, -0.050, 2.355), (0.108, -0.035, 2.325), (0.118, 0.055, 2.315), (0.040, 0.055, 2.365)]
    knee = [(0.050, -0.030, 2.455), (0.122, -0.018, 2.430), (0.126, 0.035, 2.425), (0.062, 0.038, 2.458)]
    tip = [(0.100, 0.010, 2.592), (0.110, 0.011, 2.590), (0.110, 0.019, 2.590), (0.100, 0.019, 2.592)]
    pts = [(x * s, y, z) for ring in (base, knee, tip) for x, y, z in ring]
    faces = [(b * 4 + i, b * 4 + (i + 1) % 4, b * 4 + 4 + (i + 1) % 4, b * 4 + 4 + i) for b in (0, 1) for i in range(4)]
    p.add(pts, faces + [(0, 1, 2, 3), (8, 9, 10, 11)], O)
    p.slab([(s * 0.050, -0.043, 2.375), (s * 0.098, -0.032, 2.355), (s * 0.108, -0.018, 2.437), (s * 0.102, 0.000, 2.545), (s * 0.063, -0.028, 2.455)], (s * -0.1, -1, 0.15), 0.010, W, 0.004)


def build_arm(p, s):
    x, _, z = SHOULDER
    p.tube((s * 0.25, 0, z), (s * (x + 0.07), 0, z), [0.06, 0.075, 0.075, 0.05], 10, C)
    # Angular shoulder armour: flat plates that flare up and out, white lower edge
    p.loft([((s * 0.270, 0, 2.020), 0.17, 0.12, 0.03), ((s * 0.320, 0, 2.025), 0.25, 0.20, 0.045), ((s * 0.455, 0, 2.040), 0.29, 0.27, 0.05),
            ((s * 0.560, 0, 2.085), 0.26, 0.32, 0.05), ((s * 0.590, 0, 2.105), 0.20, 0.26, 0.04)], O, "x")
    p.slab([(s * 0.572, -0.105, 2.225), (s * 0.572, 0.105, 2.225), (s * 0.572, 0.085, 2.03), (s * 0.572, 0, 1.985), (s * 0.572, -0.085, 2.03)], (s, 0, 0.12), 0.040, O, 0.014)
    p.slab([(s * 0.505, -0.115, 1.965), (s * 0.505, 0.115, 1.965), (s * 0.505, 0.085, 1.865), (s * 0.505, -0.085, 1.865)], (s, 0, 0.18), 0.045, W)
    for f in (1, -1):
        p.slab([(s * 0.335, f * 0.105, 1.955), (s * 0.525, f * 0.135, 1.975), (s * 0.515, f * 0.12, 1.895), (s * 0.375, f * 0.10, 1.880)], (0, f, 0), 0.030, W)
    # Upper arm
    p.loft([((s * 0.40, 0, 1.92), 0.10, 0.11, 0.03), ((s * 0.445, 0, 1.70), 0.095, 0.10, 0.03), ((s * 0.472, 0, 1.56), 0.085, 0.09, 0.03)], C)
    p.loft([((s * 0.420, 0, 1.845), 0.115, 0.13, 0.035), ((s * 0.432, 0, 1.80), 0.14, 0.155, 0.045), ((s * 0.450, 0, 1.70), 0.135, 0.15, 0.045), ((s * 0.460, 0, 1.655), 0.11, 0.12, 0.035)], W)


def build_forearm(p, s):
    ex, ey, ez = ELBOW
    p.tube((s * (ex - 0.062), ey, ez), (s * (ex + 0.062), ey, ez), [0.045, 0.058, 0.058, 0.045], 10, C)
    p.loft([((s * 0.478, 0, 1.55), 0.08, 0.085, 0.025), ((s * 0.505, -0.005, 1.38), 0.10, 0.11, 0.03), ((s * 0.533, -0.01, 1.185), 0.075, 0.08, 0.025)], C)
    # Gauntlet: orange shell, white outer cuff
    p.loft([((s * 0.487, 0.004, 1.500), 0.115, 0.125, 0.035), ((s * 0.494, 0.000, 1.455), 0.155, 0.175, 0.05), ((s * 0.510, -0.004, 1.335), 0.165, 0.18, 0.05),
            ((s * 0.522, -0.007, 1.255), 0.145, 0.155, 0.045), ((s * 0.528, -0.009, 1.225), 0.115, 0.125, 0.035)], O,
           paint={(2, k): W for k in range(8)} | {(3, k): W for k in range(8)})
    p.slab([(s * 0.575, -0.055, 1.475), (s * 0.575, 0.055, 1.475), (s * 0.592, 0.05, 1.345), (s * 0.592, 0, 1.305), (s * 0.592, -0.05, 1.345)], (s, 0, 0.1), 0.028, O)
    # Elbow fin
    p.slab([(s * 0.465, 0.07, 1.50), (s * 0.515, 0.07, 1.50), (s * 0.518, 0.075, 1.38), (s * 0.478, 0.075, 1.38)], (0, 1, 0.55), 0.05, O)


def build_hand(p, s):
    x, y, z = s * WRIST[0], WRIST[1], WRIST[2]
    p.tube((x, y, z + 0.03), (x, y, z - 0.03), [0.034, 0.038, 0.034], 8, C)
    p.loft([((x, y, z - 0.025), 0.06, 0.085, 0.015), ((x, y, z - 0.05), 0.075, 0.115, 0.02), ((x, y, z - 0.10), 0.07, 0.115, 0.02)], C)
    p.slab([(x + s * 0.034, y - 0.045, z - 0.04), (x + s * 0.034, y + 0.045, z - 0.04), (x + s * 0.034, y + 0.045, z - 0.10), (x + s * 0.034, y - 0.045, z - 0.10)], (s, 0, 0), 0.018, W, 0.006)
    # Curled fingers wrap the front-to-back grip line
    for i in range(4):
        fy = y - 0.043 + i * 0.0285
        p.block((x + s * 0.024, fy, z - 0.122), (0.03, 0.025, 0.05), C, 0.005)
        p.block((x - s * 0.012, fy, z - 0.140), (0.05, 0.025, 0.024), C, 0.005)
    p.block((x - s * 0.038, y - 0.030, z - 0.105), (0.024, 0.032, 0.062), C, 0.005)


def build_thigh(p, s):
    p.loft([((s * 0.155, 0, 1.26), 0.11, 0.12, 0.03), ((s * 0.18, 0, 1.00), 0.115, 0.13, 0.03), ((s * 0.203, 0, 0.76), 0.10, 0.11, 0.03)], C)
    # Long white thigh shell; the back stays charcoal like the sheet
    p.loft([((s * 0.160, -0.004, 1.225), 0.125, 0.150, 0.04), ((s * 0.170, -0.008, 1.165), 0.175, 0.205, 0.055), ((s * 0.180, -0.010, 1.06), 0.180, 0.215, 0.06),
            ((s * 0.192, -0.010, 0.915), 0.150, 0.180, 0.05), ((s * 0.198, -0.008, 0.865), 0.115, 0.140, 0.04)], W, paint={4: C})
    p.slab([(s * 0.250, -0.05, 1.16), (s * 0.250, 0.05, 1.16), (s * 0.262, 0.045, 1.02), (s * 0.262, 0, 0.965), (s * 0.262, -0.045, 1.02)], (s, 0, 0), 0.022, O)


def build_shin(p, s):
    kx, ky, kz = KNEE
    p.tube((s * (kx - 0.075), ky, kz), (s * (kx + 0.075), ky, kz), [0.05, 0.066, 0.066, 0.05], 10, C)
    # Orange knee guard, pointed at the top
    x = s * kx
    p.slab([(x - 0.072, -0.065, 0.745), (x - 0.042, -0.055, 0.835), (x, -0.050, 0.872), (x + 0.042, -0.055, 0.835), (x + 0.072, -0.065, 0.745), (x + 0.050, -0.085, 0.645), (x - 0.050, -0.085, 0.645)],
           (0, -1, 0.12), 0.062, O, 0.02)
    p.loft([((s * 0.207, 0.00, 0.73), 0.09, 0.10, 0.03), ((s * 0.225, 0.02, 0.45), 0.12, 0.14, 0.03), ((s * 0.244, 0.02, 0.14), 0.085, 0.09, 0.025)], C)
    # Shin armour flares toward the ankle; calf vents at the back
    p.loft([((s * 0.210, -0.005, 0.690), 0.130, 0.140, 0.04), ((s * 0.215, 0.000, 0.640), 0.175, 0.205, 0.055), ((s * 0.224, 0.012, 0.500), 0.185, 0.235, 0.06),
            ((s * 0.234, 0.012, 0.330), 0.178, 0.215, 0.055), ((s * 0.241, 0.004, 0.215), 0.205, 0.235, 0.06), ((s * 0.244, 0.004, 0.180), 0.180, 0.205, 0.05)], W,
           paint={(0, k): O for k in range(8)} | {(1, k): O for k in (1, 2, 6, 7)} | {(b, 4): C for b in range(5)})
    for i, z in enumerate((0.555, 0.475, 0.395)):
        p.block((s * (0.222 + i * 0.004), 0.128 - i * 0.004, z), (0.085, 0.03, 0.05), C, 0.008)
    p.slab([(s * 0.226, -0.088, 0.625), (s * 0.226 + 0.03, -0.090, 0.60), (s * 0.238 + 0.02, -0.088, 0.30), (s * 0.238, -0.088, 0.265), (s * 0.238 - 0.02, -0.088, 0.30), (s * 0.226 - 0.03, -0.090, 0.60)], (0, -1, 0), 0.032, W)


def build_foot(p, s):
    ax, ay, az = ANKLE
    p.tube((s * (ax - 0.092), ay, az), (s * (ax + 0.092), ay, az), [0.045, 0.062, 0.062, 0.045], 10, C, paint={"start": O, "end": O})
    x = s * (ax + 0.004)
    # Flat sole from z = 0, then a white upper with an orange toe cap
    p.loft([((x, 0.165, 0.036), 0.135, 0.072, 0.014), ((x, 0.12, 0.036), 0.185, 0.072, 0.014), ((x, -0.16, 0.036), 0.220, 0.072, 0.014), ((x, -0.285, 0.032), 0.170, 0.064, 0.014), ((x, -0.315, 0.028), 0.12, 0.054, 0.014)], C, "y")
    p.loft([((x, 0.145, 0.105), 0.115, 0.10, 0.025), ((x, 0.100, 0.120), 0.155, 0.14, 0.035), ((x, -0.050, 0.120), 0.172, 0.14, 0.04), ((x, -0.150, 0.092), 0.180, 0.09, 0.03), ((x, -0.190, 0.080), 0.170, 0.06, 0.02)], W, "y",
           paint={(0, k): C for k in range(8)} | {"start": C})
    p.loft([((x, -0.170, 0.084), 0.198, 0.074, 0.024), ((x, -0.250, 0.074), 0.172, 0.06, 0.022), ((x, -0.295, 0.064), 0.120, 0.036, 0.014)], O, "y")
    p.slab([(x + s * 0.080, -0.10, 0.082), (x + s * 0.080, 0.095, 0.082), (x + s * 0.070, 0.065, 0.172), (x + s * 0.070, -0.045, 0.172)], (s, 0, 0.1), 0.024, O)


def build_pistol(p, grip):
    """Modelled aiming along -Y, then turned to point down the hanging forearm (raise the elbow 90 to aim)."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(90), 4, "X")
    p.loft([((0, 0.012, -0.055), 0.036, 0.05, 0.01), ((0, 0.0, 0.05), 0.036, 0.055, 0.01)], C)
    z = 0.085
    p.loft([((0, 0.085, z), 0.045, 0.06, 0.015), ((0, 0.06, z), 0.068, 0.088, 0.02), ((0, -0.13, z), 0.068, 0.088, 0.02), ((0, -0.155, z), 0.052, 0.068, 0.015)], C, "y")
    for s in (1, -1):
        p.slab([(s * 0.030, 0.045, z + 0.032), (s * 0.030, 0.045, z - 0.018), (s * 0.030, -0.105, z - 0.030), (s * 0.030, -0.135, z + 0.032)], (s, 0, 0), 0.014, O, 0.005)
    p.tube((0, -0.14, z + 0.004), (0, -0.315, z + 0.004), [0.030, 0.030, 0.042, 0.042, 0.034], 10, O, stops=[0, 0.12, 0.2, 0.78, 1.0], paint={0: C, 3: C, "end": E})
    p.tube((0, -0.312, z + 0.004), (0, -0.335, z + 0.004), [0.022, 0.018], 8, E)
    p.loft([((0, 0.045, z + 0.062), 0.028, 0.03, 0.008), ((0, 0.03, z + 0.066), 0.036, 0.042, 0.01), ((0, -0.085, z + 0.066), 0.036, 0.042, 0.01), ((0, -0.10, z + 0.062), 0.028, 0.03, 0.008)], C, "y", paint={"end": E})
    p.block((0, -0.045, 0.012), (0.012, 0.07, 0.012), C, 0.003)
    p.matrix = Matrix.Identity(4)


def build_dagger(p, grip):
    """Reverse of the pistol: blade runs forward from the fist along -Y, tipped down."""
    p.matrix = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(38), 4, "X")
    p.tube((0, 0.095, 0), (0, -0.085, 0), [0.014, 0.024, 0.019, 0.019, 0.024], 8, C, stops=[0, 0.12, 0.2, 0.85, 1.0])
    p.slab([(-0.017, -0.080, 0.062), (-0.017, -0.115, 0.075), (-0.017, -0.125, 0.0), (-0.017, -0.115, -0.075), (-0.017, -0.080, -0.062), (-0.017, -0.072, 0.0)], (1, 0, 0), 0.034, O, 0.006)
    # Cyan energy edge: flat diamond section, charcoal spine inside it
    rows = [(-0.105, 0.040, 0.010), (-0.165, 0.066, 0.013), (-0.36, 0.048, 0.011), (-0.60, 0.003, 0.002)]
    pts = [q for y, h, t in rows for q in ((0, y, h), (t, y, 0), (0, y, -h), (-t, y, 0))]
    faces = [(b * 4 + i, b * 4 + (i + 1) % 4, b * 4 + 4 + (i + 1) % 4, b * 4 + 4 + i) for b in range(3) for i in range(4)]
    p.add(pts, faces + [(0, 1, 2, 3), (12, 13, 14, 15)], E)
    p.loft([((0, -0.10, 0), 0.034, 0.045, 0.010), ((0, -0.17, 0), 0.036, 0.050, 0.012), ((0, -0.33, 0), 0.028, 0.030, 0.008), ((0, -0.43, 0), 0.020, 0.008, 0.003)], C, "y")
    p.matrix = Matrix.Identity(4)


# ---------------------------------------------------------------- car

# Profiles by distance back from the nose, read off the side view
SHOULDER_Z = curve([(0, 0.47), (0.10, 0.56), (0.42, 0.715), (0.84, 0.855), (1.30, 0.805), (2.00, 0.775), (2.70, 0.83), (3.23, 0.895), (3.70, 0.875), (4.0, 0.84)])
DECK_Z = curve([(0, 0.485), (0.10, 0.575), (0.42, 0.685), (0.84, 0.785), (1.20, 0.840), (2.0, 0.86), (3.0, 0.885), (3.40, 0.90), (4.0, 0.875)])
HALF_WIDTH = curve([(0, 0.72), (0.20, 0.80), (0.42, 0.86), (0.84, 0.90), (1.35, 0.855), (2.30, 0.855), (2.80, 0.90), (3.23, 0.925), (3.70, 0.89), (4.0, 0.82)])
SILL_Z = curve([(0, 0.15), (0.42, 0.14), (1.30, 0.16), (2.80, 0.17), (3.65, 0.20), (4.0, 0.33)])
ROOF_Z = curve([(1.10, 0.835), (1.40, 0.985), (1.74, 1.095), (2.05, 1.128), (2.40, 1.115), (2.75, 1.050), (3.20, 0.945), (3.55, 0.885)])
ROOF_HALF = curve([(1.10, 0.60), (1.74, 0.50), (2.30, 0.50), (2.75, 0.48), (3.55, 0.42)])
CABIN_HALF = curve([(1.10, 0.66), (1.60, 0.735), (2.40, 0.745), (3.00, 0.70), (3.55, 0.60)])


def car_y(u):
    return u - CAR_LENGTH / 2


def lower_edge(u):
    z = SILL_Z(u)
    for axle in (FRONT_AXLE, REAR_AXLE):
        d = abs(u - axle)
        if d < ARCH_RADIUS:
            z = max(z, WHEEL_RADIUS + math.sqrt(ARCH_RADIUS ** 2 - d * d))
    return z


def build_car(materials, collection):
    root = bpy.data.objects.new("FoxScout_Car", None)
    root.empty_display_size = 0.3
    collection.objects.link(root)

    body = Part("Body", (0, 0, 0), root)
    build_body(body)
    surface = BVHTree.FromBMesh(body.bm)
    build_cabin(body)
    build_body_details(body, surface)
    parts = [body]

    for axle, end in ((FRONT_AXLE, "F"), (REAR_AXLE, "R")):
        for s, tag in ((1, "L"), (-1, "R")):
            wheel = Part("Wheel_" + end + tag, (s * WHEEL_TRACK, car_y(axle), WHEEL_RADIUS), root)
            build_wheel(wheel, s)
            parts.append(wheel)

    # Hinge at the back of the bay. The gun has its own pivot so it can stay level while the arm swings up.
    hinge = (0, car_y(CANNON_BAY[1] - 0.05), ROOF_Z(CANNON_BAY[1] - 0.05) - 0.135)
    gun_pivot = (0, hinge[1] - CANNON_ARM, hinge[2])
    mount = Part("RoofCannon", hinge, root)
    build_cannon_mount(mount, hinge, gun_pivot)
    gun = Part("RoofCannon_Gun", gun_pivot, mount)
    build_cannon_gun(gun, gun_pivot)
    parts += [mount, gun]
    for s, tag in ((1, "L"), (-1, "R")):
        door = Part("RoofDoor_" + tag, (s * CANNON_BAY_HALF_WIDTH, 0.5 * (car_y(CANNON_BAY[0]) + car_y(CANNON_BAY[1])), ROOF_Z(sum(CANNON_BAY) / 2)), root)
        build_roof_door(door, s)
        parts.append(door)
    for part in parts:
        part.finish(materials, collection)
    return root


def build_body(p):
    """One closed quad shell. Rows follow the wheel arches so there are no boolean cuts."""
    stations = [0.0, 0.06, 0.16, 0.29]
    for axle in (FRONT_AXLE, REAR_AXLE):
        stations += [axle + ARCH_RADIUS * math.sin(math.radians(a)) for a in (-90, -72, -50, -26, 0, 26, 50, 72, 90)]
        if axle == FRONT_AXLE:
            stations += [1.50, 1.80, 2.15, 2.50]
    stations += [3.80, 3.93, 4.0]

    half = 13
    points = []
    for u in stations:
        low, top, wide = lower_edge(u), SHOULDER_Z(u), HALF_WIDTH(u)
        waist = min(max((u - 1.25) / 0.3, 0), 1) * min(max((2.80 - u) / 0.3, 0), 1)  # door hollow
        sill = SILL_Z(u)
        # Floor, inner wheel-well wall, well ceiling: closes the view through the car
        row = [(0.0, sill), (0.545, sill), (0.56, low), (wide - 0.035, low)]
        for t, inset in ((0.14, 0.008), (0.36, 0.0 + 0.045 * waist), (0.62, 0.012 + 0.012 * waist), (0.86, 0.02)):
            row.append((wide - inset, low + (top - low) * t))
        row += [(wide - 0.075, top), (wide * 0.74, top * 0.45 + DECK_Z(u) * 0.55 + 0.006), (wide * 0.50, DECK_Z(u) - 0.004), (wide * 0.22, DECK_Z(u)), (0.0, DECK_Z(u))]
        assert len(row) == half
        front = max(0.0, 1 - u / 0.42) * 0.20
        rear = max(0.0, (u - 3.66) / 0.34) * 0.10
        for x, z in row:
            sweep = (x / CAR_HALF_WIDTH) ** 2
            points.append((x, car_y(u) + sweep * (front - rear), z))
    n = len(stations)
    base = len(points)
    points += [(-x, y, z) for x, y, z in points]  # mirrored half; centre verts merge in add()

    faces, mats = [], []
    for side in (0, base):
        for i in range(n - 1):
            for j in range(half - 1):
                a = side + i * half + j
                faces.append((a, a + 1, a + half + 1, a + half))
                mats.append(C if j < 3 else O)
        for end in (0, n - 1):  # nose and tail caps, split into quads
            r = side + end * half
            for quad in ((0, 1, 11, 12), (1, 2, 10, 11), (2, 3, 9, 10), (3, 4, 8, 9), (4, 5, 7, 8), (5, 6, 7)):
                faces.append(tuple(r + k for k in quad))
                mats.append(O)

    tmp = Part("tmp")
    tmp.add(points, faces, mats)
    bm = tmp.bm
    # Crisp colour breaks: cut the panels along straight lines in side view, then paint each side of the cut
    front_flash = [(0.70, 0.90, 1.50, 0.22), (1.10, 0.90, 1.62, 0.22)]
    rear_flash = [(2.72, 0.90, 2.18, 0.14), (3.17, 0.90, 2.62, 0.14)]
    skirt = (0.0, 0.245, 4.0, 0.285)
    for line in front_flash + rear_flash + [skirt]:
        cut_side(bm, line)
    for f in bm.faces:
        if f.material_index != O:
            continue
        c = f.calc_center_median()
        u, z = c.y + CAR_LENGTH / 2, c.z
        if behind(front_flash[0], u, z) and not behind(front_flash[1], u, z) and abs(c.x) > 0.42:
            f.material_index = W
        if behind(rear_flash[0], u, z) and not behind(rear_flash[1], u, z):
            f.material_index = W
        if z < line_z(skirt, u):
            f.material_index = C
    p._merge(bm)


def line_z(line, u):
    u0, z0, u1, z1 = line
    return z0 + (z1 - z0) * (u - u0) / (u1 - u0)


def behind(line, u, z):
    """True when (u, z) lies on the tail side of a steep side-view line."""
    u0, z0, u1, z1 = line
    return u > u0 + (u1 - u0) * (z - z0) / (z1 - z0)


def cut_side(bm, line):
    u0, z0, u1, z1 = line
    lo, hi = min(u0, u1) - 0.02, max(u0, u1) + 0.02
    pool = [f for f in bm.faces if f.material_index == O and any(lo <= v.co.y + CAR_LENGTH / 2 <= hi for v in f.verts) and abs(f.calc_center_median().x) > 0.42]
    geom = set(pool) | {e for f in pool for e in f.edges} | {v for f in pool for v in f.verts}
    normal = Vector((0, z1 - z0, -(u1 - u0))).normalized()
    bmesh.ops.bisect_plane(bm, geom=list(geom), dist=1e-4, plane_co=(0, car_y(u0), z0), plane_no=normal)


def build_cabin(p):
    """Greenhouse shell with charcoal glass and an open bay in the roof."""
    bay0, bay1 = CANNON_BAY
    stations = [1.10, 1.26, 1.50, 1.74, bay0, 2.05, 2.33, bay1, 2.76, 3.02, 3.30, 3.55]
    columns = 8
    pts = []
    for u in stations:
        roof, rail, base = ROOF_Z(u), ROOF_HALF(u), CABIN_HALF(u)
        floor = min(SHOULDER_Z(u), DECK_Z(u)) - 0.05
        drop = min(0.055, (roof - floor) * 0.3)
        row = [(0, floor), (base, floor), (base - 0.01, floor + 0.075), (rail + 0.055, roof - drop), (rail, roof - drop * 0.4), (rail * 0.68, roof - 0.008), (CANNON_BAY_HALF_WIDTH, roof), (0, roof)]
        bow = max(0.0, 1 - (u - 1.10) / 0.75) * 0.20
        for x, z in row:
            pts.append((x, car_y(u) + bow * (x / 0.66) ** 2, z))
    base = len(pts)
    pts += [(-x, y, z) for x, y, z in pts]
    faces, mats = [], []
    for side in (0, base):
        for i in range(len(stations) - 1):
            mid = (stations[i] + stations[i + 1]) / 2
            for j in range(columns - 1):
                if j == 6 and bay0 < mid < bay1:
                    continue  # the two roof doors close this gap
                a = side + i * columns + j
                faces.append((a, a + 1, a + columns + 1, a + columns))
                glass = (j == 2 and 1.26 < mid < 2.76) or (j >= 4 and mid < 1.74) or (j >= 4 and mid > 2.76 and mid < 3.3)
                white = 2.76 < mid < 3.05 and j in (1, 2, 3)
                mats.append(C if glass else (W if white else O))
        for end in (0, len(stations) - 1):
            r = side + end * columns
            for quad in ((0, 1, 6, 7), (1, 2, 5, 6), (2, 3, 4, 5)):
                faces.append(tuple(r + k for k in quad))
                mats.append(C if end == 0 else O)
    # Charcoal well under the opening
    w = CANNON_BAY_HALF_WIDTH
    inner = [u for u in stations if bay0 <= u <= bay1]
    start = len(pts)
    depth = 0.235
    for u in inner:
        pts += [(-w, car_y(u), ROOF_Z(u)), (-w, car_y(u), ROOF_Z(u) - depth), (w, car_y(u), ROOF_Z(u) - depth), (w, car_y(u), ROOF_Z(u))]
        bow = max(0.0, 1 - (u - 1.10) / 0.75) * 0.20 * (w / 0.66) ** 2
        for k in range(-4, 0):
            x, y, z = pts[k]
            pts[k] = (x, y + bow, z)
    for i in range(len(inner) - 1):
        for j in range(3):
            a = start + i * 4 + j
            faces.append((a, a + 1, a + 5, a + 4))
            mats.append(C)
    # End walls share the roof's centre vertex, so the shell stays watertight
    for i, u in ((0, bay0), (len(inner) - 1, bay1)):
        a = start + i * 4
        mid = stations.index(u) * columns + 7
        faces += [(a, a + 1, mid), (a + 1, a + 2, mid), (a + 2, a + 3, mid)]
        mats += [C, C, C]
    p.add(pts, faces, mats)


def build_body_details(p, surface):
    def cast(origin, direction):
        hit = surface.ray_cast(Vector(origin), Vector(direction))[0]
        if hit is None:
            raise RuntimeError("detail misses the body at %s" % (origin,))
        return hit

    def front(x, z):
        return cast((x, -4, z), (0, 1, 0))

    def back(x, z):
        return cast((x, 4, z), (0, -1, 0))

    def flank(s, u, z):
        return cast((s * 3, car_y(u), z), (-s, 0, 0))

    # Nose: wide charcoal intake, corner vents, splitter
    p.slab([front(x, z) + Vector((0, 0.01, 0)) for x, z in ((-0.46, 0.33), (0, 0.33), (0.46, 0.33), (0.36, 0.20), (0, 0.20), (-0.36, 0.20))], (0, -1, 0), 0.035, C)
    p.slab([(-0.66, -1.93, 0.115), (0.66, -1.93, 0.115), (0.86, -1.60, 0.115), (-0.86, -1.60, 0.115)], (0, 0, 1), 0.05, C)
    p.slab([(-0.40, -2.045, 0.118), (0.40, -2.045, 0.118), (0.62, -1.92, 0.118), (-0.62, -1.92, 0.118)], (0, 0, 1), 0.04, C)
    for s in (1, -1):
        # Swept headlights: charcoal housing, cyan lens
        lamp = ((0.30, 0.485), (0.52, 0.515), (0.735, 0.625), (0.745, 0.565), (0.60, 0.455), (0.40, 0.435))
        p.slab([front(s * x, z) + Vector((0, 0.03, 0)) for x, z in lamp], (s * 0.25, -1, 0.35), 0.045, C, 0.01)
        lens = ((0.345, 0.480), (0.525, 0.505), (0.715, 0.603), (0.715, 0.572), (0.595, 0.472), (0.42, 0.455))
        p.slab([front(s * x, z) + Vector((0, 0.012, 0)) for x, z in lens], (s * 0.25, -1, 0.35), 0.048, E, 0.006)
        p.slab([front(s * x, z) + Vector((0, 0.012, 0)) for x, z in ((0.56, 0.375), (0.70, 0.400), (0.70, 0.275), (0.645, 0.245))], (s * 0.3, -1, 0), 0.045, C)
        p.slab([front(s * x, z) + Vector((0, 0.03, 0)) for x, z in ((0.475, 0.385), (0.535, 0.390), (0.665, 0.205), (0.565, 0.195))], (s * 0.2, -1, 0), 0.058, W)
        p.slab([front(0, 0.468) + Vector((0, 0.01, 0)), front(s * 0.045, 0.482) + Vector((0, 0.01, 0.005)), front(s * 0.045, 0.468) + Vector((0, 0.01, 0.0)), front(0, 0.445) + Vector((0, 0.01, 0))], (0, -1, 0.3), 0.022, W, 0.004)
        # Tail lamps: charcoal housing with a cyan bar (the four-colour palette has no red)
        p.slab([back(s * x, z) + Vector((0, -0.03, 0)) for x, z in ((0.26, 0.765), (0.76, 0.775), (0.76, 0.665), (0.34, 0.665))], (s * 0.15, 1, 0), 0.05, C)
        p.slab([back(s * x, z) + Vector((0, -0.01, 0)) for x, z in ((0.32, 0.745), (0.735, 0.752), (0.735, 0.715), (0.36, 0.715))], (s * 0.15, 1, 0), 0.042, E, 0.006)
        p.tube((s * 0.30, 1.90, 0.36), (s * 0.30, 2.03, 0.36), [0.045, 0.05, 0.05], 10, C)
        # Door seams and handle
        for u0, z0, u1, z1 in ((1.40, 0.735, 1.46, 0.31), (2.44, 0.745, 2.34, 0.31)):
            steps = [flank(s, u0 + (u1 - u0) * k / 8, z0 + (z1 - z0) * k / 8) for k in range(9)]
            pts = [v + Vector((s * dx, dy, 0)) for v in steps for dx, dy in ((-0.012, 0), (0.007, 0), (0.007, 0.012), (-0.012, 0.012))]
            faces = [(4 * b + k, 4 * b + (k + 1) % 4, 4 * b + 4 + (k + 1) % 4, 4 * b + 4 + k) for b in range(8) for k in range(4)]
            p.add(pts, faces + [(0, 1, 2, 3), (32, 33, 34, 35)], C)
        p.slab([flank(s, u, z) - Vector((s * 0.01, 0, 0)) for u, z in ((2.18, 0.690), (2.33, 0.698), (2.33, 0.672), (2.18, 0.664))], (s, 0, 0), 0.026, C, 0.006)
        # Side skirt
        p.slab([(s * 0.775, car_y(u), z) for u, z in ((1.28, 0.135), (2.80, 0.135), (2.80, 0.245), (1.28, 0.205))], (s, 0, 0), 0.082, C)
        # Mirror
        p.loft([((s * 0.72, car_y(1.46), 0.84), 0.05, 0.03, 0.01), ((s * 0.86, car_y(1.47), 0.875), 0.05, 0.03, 0.01)], C, "x")
        p.loft([((s * 0.83, car_y(1.48), 0.90), 0.07, 0.06, 0.02), ((s * 0.88, car_y(1.47), 0.90), 0.13, 0.10, 0.03), ((s * 0.96, car_y(1.50), 0.905), 0.11, 0.085, 0.03), ((s * 0.985, car_y(1.52), 0.905), 0.06, 0.05, 0.015)], O, "x", paint={3: C, 4: C, 2: C})
        # Ducktail tips, continuing the fender line
        p.slab([(s * 0.735, car_y(u), z) for u, z in ((3.50, 0.835), (3.94, 0.800), (4.06, 1.020), (3.98, 1.030))], (s, 0, 0), 0.055, O)
    # Low ducktail spoiler, solid to the deck
    p.loft([((0, car_y(3.56), 0.855), 1.40, 0.06, 0.012), ((0, car_y(3.86), 0.905), 1.46, 0.10, 0.02), ((0, car_y(4.01), 0.945), 1.48, 0.12, 0.02), ((0, car_y(4.04), 0.975), 1.48, 0.045, 0.012)], O, "y", paint={2: W, "end": W})
    p.slab([back(x, z) + Vector((0, -0.03, 0)) for x, z in ((-0.36, 0.735), (0, 0.735), (0.36, 0.735), (0.40, 0.690), (0, 0.690), (-0.40, 0.690))], (0, 1, 0), 0.042, C, 0.006)
    # Diffuser with fins
    p.slab([back(x, z) + Vector((0, -0.05, 0)) for x, z in ((-0.58, 0.46), (0, 0.46), (0.58, 0.46), (0.64, 0.355), (0, 0.355), (-0.64, 0.355))], (0, 1, 0), 0.075, C)
    p.slab([(-0.70, 1.55, 0.20), (0.70, 1.55, 0.20), (0.62, 1.97, 0.29), (-0.62, 1.97, 0.29)], (0, 0, 1), 0.06, C)
    for x in (-0.40, -0.14, 0.14, 0.40):
        p.slab([(x - 0.01, 1.70, 0.24), (x - 0.01, 2.00, 0.30), (x - 0.01, 2.00, 0.22), (x - 0.01, 1.74, 0.17)], (1, 0, 0), 0.02, C, 0.004)


def build_wheel(p, s):
    cx, cy, cz = s * WHEEL_TRACK, car_y(p.origin.y + CAR_LENGTH / 2), WHEEL_RADIUS
    r, half = WHEEL_RADIUS, WHEEL_WIDTH / 2
    sides = 20
    # Tyre and rim barrel as one lathe: inner wall, tread, outer wall, lip, dish
    profile = [(-half, 0.62 * r), (-half, 0.92 * r), (-half * 0.72, r), (half * 0.72, r), (half, 0.92 * r), (half, 0.76 * r), (half * 0.86, 0.72 * r), (half * 0.35, 0.66 * r)]
    pts, faces, mats = [], [], []
    for x, radius in profile:
        for i in range(sides):
            a = 2 * math.pi * i / sides
            pts.append((cx + s * x, cy + radius * math.sin(a), cz + radius * math.cos(a)))
    for b in range(len(profile) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            faces.append((b * sides + i, b * sides + j, (b + 1) * sides + j, (b + 1) * sides + i))
            mats.append(W if b == 5 else C)
    for ring in (0, len(profile) - 1):
        for face in strip_cap(sides):
            faces.append(tuple(ring * sides + k for k in face))
            mats.append(C)
    p.add(pts, faces, mats)
    # Five split spokes and a cyan hub
    face = half * 0.80
    for k in range(5):
        a = 2 * math.pi * k / 5
        def polar(radius, angle, x):
            return (cx + s * x, cy + radius * math.sin(a + angle), cz + radius * math.cos(a + angle))
        spoke = [polar(0.16 * r, -0.50, face * 0.72), polar(0.71 * r, -0.17, face * 0.90), polar(0.71 * r, 0.17, face * 0.90), polar(0.16 * r, 0.50, face * 0.72)]
        p.slab(spoke, (s, 0, 0), 0.03, W, 0.010, C)
    p.tube((cx + s * face * 0.6, cy, cz), (cx + s * (face + 0.022), cy, cz), [0.19 * r, 0.19 * r, 0.12 * r], 10, C, stops=[0, 0.75, 1], paint={"end": E})


def build_cannon_mount(p, hinge, gun):
    _, hy, hz = hinge
    p.tube((-0.105, hy, hz), (0.105, hy, hz), [0.024, 0.032, 0.032, 0.024], 8, C, stops=[0, 0.1, 0.9, 1])
    for s in (1, -1):
        p.slab([(s * 0.062, hy + 0.028, hz - 0.020), (s * 0.062, hy + 0.028, hz + 0.022), (s * 0.062, gun[1] - 0.026, hz + 0.022), (s * 0.062, gun[1] - 0.026, hz - 0.020)], (s, 0, 0), 0.024, C, 0.006)
    p.tube((-0.092, gun[1], gun[2]), (0.092, gun[1], gun[2]), [0.018, 0.022, 0.022, 0.018], 8, C, stops=[0, 0.1, 0.9, 1])
    p.block((0, (hy + gun[1]) / 2, hz - 0.004), (0.10, 0.10, 0.026), C, 0.005)


def build_roof_door(p, s):
    """Half of the bay cover, cut to the roof curve so it sits flush. Folds outward about its long edge."""
    gap = 0.004
    bay0, bay1 = CANNON_BAY
    stops = [bay0 + gap, 2.05, 2.33, bay1 - gap]
    pts = []
    for lift in (0.0, -0.016):
        for u in stops:
            for x in (gap / 2, CANNON_BAY_HALF_WIDTH - gap):
                shift = max(0.0, 1 - (u - 1.10) / 0.75) * 0.20 * (x / 0.66) ** 2
                pts.append((s * x, car_y(u) + shift, ROOF_Z(u) + lift))
    faces, mats = [], []
    for layer, mat in ((0, O), (8, C)):
        for i in range(3):
            a = layer + i * 2
            faces.append((a, a + 1, a + 3, a + 2))
            mats.append(mat)
    rim = [0, 1, 3, 5, 7, 6, 4, 2]
    for a, b in zip(rim, rim[1:] + rim[:1]):
        faces.append((a, b, b + 8, a + 8))
        mats.append(O)
    p.add(pts, faces, mats)


def build_cannon_gun(p, pivot):
    y, z = pivot[1], pivot[2] + 0.030
    front = car_y(CANNON_BAY[0]) + 0.025
    p.tube((0, y - 0.10, z), (0, front, z), [0.044, 0.044, 0.060, 0.060, 0.048, 0.048], 10, O, stops=[0, 0.14, 0.20, 0.72, 0.78, 1.0], paint={0: C, 1: C, 4: C, 3: C, "end": E})
    p.tube((0, front + 0.10, z), (0, front + 0.06, z), [0.056, 0.056], 10, C)
    p.loft([((0, y + 0.195, z), 0.070, 0.066, 0.018), ((0, y + 0.150, z), 0.112, 0.104, 0.028), ((0, y - 0.12, z), 0.118, 0.110, 0.028), ((0, y - 0.165, z), 0.090, 0.086, 0.02)], C, "y", paint={"start": O, (0, 0): O, (0, 4): O})
    p.loft([((0, y + 0.09, z + 0.060), 0.040, 0.020, 0.006), ((0, y - 0.09, z + 0.060), 0.040, 0.020, 0.006)], C, "y", paint={"end": E})
    for s in (1, -1):
        p.slab([(s * 0.056, y + 0.11, z + 0.024), (s * 0.056, y - 0.08, z + 0.024), (s * 0.056, y - 0.10, z - 0.016), (s * 0.056, y + 0.11, z - 0.016)], (s, 0, 0), 0.014, O, 0.004)


# ---------------------------------------------------------------- scene, export, render

def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def make_materials():
    result = {}
    for name in MATERIAL_ORDER:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        rgba = tuple(srgb_to_linear(c) for c in COLORS[name]) + (1.0,)
        mat.diffuse_color = rgba
        shader = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = rgba
        shader.inputs["Roughness"].default_value = 0.55
        if name == "Cyan_Emissive":
            shader.inputs["Emission Color"].default_value = rgba
            shader.inputs["Emission Strength"].default_value = CYAN_GLOW
        result[name] = mat
    return result


def family(root):
    return [root] + list(root.children_recursive)


def count_tris(root):
    return sum(len(p.vertices) - 2 for o in family(root) if o.type == "MESH" for p in o.data.polygons)


def quad_share(root):
    polys = [p for o in family(root) if o.type == "MESH" for p in o.data.polygons]
    return sum(len(p.vertices) == 4 for p in polys) / len(polys)


TO_UNITY = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))  # Z-up facing -Y  ->  Y-up facing +Z


class Reporter:
    """Stands in for the export operator, which the exporter only uses for messages."""

    def report(self, level, message):
        print("FBX export:", level, message)


def export_fbx(root, path):
    """Export with every part at zero rotation and unit scale.

    The stock "apply transform" option leaves 90 degree twists on nested children, so the axes are
    converted here and the exporter is told the data is already Y-up.
    """
    from io_scene_fbx import export_fbx_bin

    os.makedirs(os.path.dirname(path), exist_ok=True)
    keep = root.location.copy()
    root.location = (0, 0, 0)

    def convert(matrix):
        for o in family(root):
            o.location = matrix @ o.location
            if o.type == "MESH":
                o.data.transform(matrix)
        bpy.context.view_layer.update()

    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in family(root):
        o.select_set(True)
    convert(TO_UNITY)
    export_fbx_bin.save(Reporter(), bpy.context, filepath=path, use_selection=True, object_types={"EMPTY", "MESH"},
                        global_matrix=Matrix.Identity(4), axis_forward="-Z", axis_up="Y", global_scale=1.0, apply_unit_scale=True,
                        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False, mesh_smooth_type="OFF",
                        use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    convert(TO_UNITY.inverted())
    root.location = keep
    bpy.context.view_layer.update()


def pose(root, angles):
    """Rotate named parts in degrees about X, Y, Z. Returns an undo list."""
    undo = []
    for o in family(root):
        if o.name in angles:
            undo.append((o, o.rotation_euler.copy()))
            o.rotation_euler = [math.radians(a) for a in angles[o.name]]
    return undo


def unpose(undo):
    for o, rotation in undo:
        o.rotation_euler = rotation


ROBOT_PREVIEW_POSE = {  # preview only: the .blend and FBX keep the neutral stance
    "Torso": (3, 0, 10), "Head": (0, 0, -6),
    "Arm_R": (-30, 12, -28), "Forearm_R": (-62, 0, 0), "Arm_L": (8, -20, 0), "Forearm_L": (-30, 0, 12),
    "Leg_L": (-12, -9, 0), "Shin_L": (16, 2, 0), "Leg_R": (8, 9, 0), "Shin_R": (4, -2, 0),
}
CANNON_DEPLOYED = {"RoofCannon": (-CANNON_DEPLOY_DEGREES, 0, 0), "RoofCannon_Gun": (CANNON_DEPLOY_DEGREES, 0, 0),
                   "RoofDoor_L": (0, 172, 0), "RoofDoor_R": (0, -172, 0)}


def plant_feet(root):
    """Turn the posed feet flat again and set the lower sole on the ground."""
    bpy.context.view_layer.update()
    feet = [o for o in family(root) if o.name.startswith("Foot_")]
    for foot, yaw in zip(sorted(feet, key=lambda o: o.name), (14, -14)):
        foot.rotation_euler = (foot.parent.matrix_world.to_3x3().inverted() @ Matrix.Rotation(math.radians(yaw), 3, "Z")).to_euler()
    bpy.context.view_layer.update()
    return -min((o.matrix_world @ v.co).z for o in feet for v in o.data.vertices)


class Studio:
    """Temporary camera, lights and backdrop. Removed again, so the saved .blend holds only the models."""

    def __init__(self, samples=32):
        scene = bpy.context.scene
        self.scene, self.made = scene, []
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = samples
        scene.cycles.use_denoising = True
        scene.view_settings.view_transform = "Standard"
        scene.render.image_settings.file_format = "PNG"
        world = bpy.data.worlds.new("Studio")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (0.90, 0.94, 1.0, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = 0.42
        self.old_world, scene.world = scene.world, world
        for name, direction, energy in (("Key", (-0.9, -1.1, 1.5), 2.3), ("Rim", (1.3, 0.6, 0.9), 1.0)):
            light = bpy.data.lights.new(name, "SUN")
            light.energy, light.angle = energy, math.radians(8)
            o = self._link(bpy.data.objects.new(name, light))
            o.rotation_euler = Vector(direction).to_track_quat("Z", "Y").to_euler()
        plane = bpy.data.meshes.new("Backdrop")
        # Seamless studio sweep: floor that curves up into a wall behind the subject
        path = [(-40, 0)] + [(9 + 6 * math.sin(a), 6 - 6 * math.cos(a)) for a in (math.pi / 2 * k / 12 for k in range(13))] + [(15, 40)]
        plane.from_pydata([(x, y, z) for y, z in path for x in (-60, 60)], [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(path) - 1)])
        for polygon in plane.polygons:
            polygon.use_smooth = True
        mat = bpy.data.materials.new("Backdrop")
        mat.use_nodes = True
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.50, 0.55, 0.61, 1)
        mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
        plane.materials.append(mat)
        self.backdrop = self._link(bpy.data.objects.new("Backdrop", plane))
        self.camera = self._link(bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera")))
        scene.camera = self.camera

    def _link(self, obj):
        bpy.context.scene.collection.objects.link(obj)
        self.made.append(obj)
        return obj

    def shoot(self, path, subject, hidden, direction, target, distance, size, lens=70, ortho=None, lift=0.0):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        for o in family(hidden):
            o.hide_render = True
        keep = subject.location.copy()
        subject.location = (0, 0, lift)
        d = Vector(direction).normalized()
        self.backdrop.rotation_euler.z = math.atan2(d.x, -d.y) if abs(d.z) < 0.9 else 0.0
        self.camera.location = Vector(target) + d * distance
        self.camera.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
        self.camera.data.lens = lens
        self.camera.data.type = "ORTHO" if ortho else "PERSP"
        if ortho:
            self.camera.data.ortho_scale = ortho
        self.scene.render.resolution_x, self.scene.render.resolution_y = size
        self.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        subject.location = keep
        for o in family(hidden):
            o.hide_render = False

    def close(self):
        self.scene.world = self.old_world
        for o in self.made:
            bpy.data.objects.remove(o, do_unlink=True)


def render_previews(robot, car, out_dir, samples):
    studio = Studio(samples)
    undo = pose(robot, ROBOT_PREVIEW_POSE | {"Foot_L": (0, 0, 0), "Foot_R": (0, 0, 0)})
    drop = plant_feet(robot)
    studio.shoot(os.path.join(out_dir, "fox-scout-robot.png"), robot, car, (-0.55, -1, 0.14), (0, -0.02 * ROBOT_HEIGHT, 0.49 * ROBOT_HEIGHT), 2.7 * ROBOT_HEIGHT, (1200, 1500), 80, lift=drop)
    unpose(undo)
    studio.shoot(os.path.join(out_dir, "fox-scout-car.png"), car, robot, (-0.95, -1, 0.42), (0, 0, 0.50), 9.2, (1600, 1000), 75)
    undo = pose(car, CANNON_DEPLOYED)
    bpy.context.view_layer.update()
    studio.shoot(os.path.join(out_dir, "fox-scout-car-cannon-up.png"), car, robot, (-0.95, -1, 0.42), (0, 0, 0.50), 9.2, (1600, 1000), 75)
    unpose(undo)
    studio.close()


def render_checks(robot, car, out_dir):
    studio = Studio(samples=10)
    views = {"front": (0, -1, 0), "side": (-1, 0, 0), "back": (0, 1, 0), "quarter_back": (0.8, 1, 0.45)}
    for name, d in views.items():
        studio.shoot(os.path.join(out_dir, "robot_%s.png" % name), robot, car, d, (0, 0, ROBOT_HEIGHT / 2), 12, (430, 640), ortho=1.12 * ROBOT_HEIGHT)
        studio.shoot(os.path.join(out_dir, "car_%s.png" % name), car, robot, d, (0, 0, 0.6), 8, (800, 400), ortho=4.4)
    studio.shoot(os.path.join(out_dir, "car_top.png"), car, robot, (0, -0.001, 1), (0, 0, 0.6), 8, (300, 560), ortho=4.4)
    studio.shoot(os.path.join(out_dir, "robot_head.png"), robot, car, (-0.5, -1, 0.12), (0, 0, 0.85 * ROBOT_HEIGHT), 12, (560, 560), ortho=0.46 * ROBOT_HEIGHT)
    undo = pose(car, CANNON_DEPLOYED)
    bpy.context.view_layer.update()
    studio.shoot(os.path.join(out_dir, "car_deployed.png"), car, robot, (-0.95, -1, 0.42), (0, 0, 0.6), 9.2, (800, 500), 75)
    studio.shoot(os.path.join(out_dir, "car_deployed_side.png"), car, robot, (-1, 0, 0), (0, 0, 0.7), 8, (800, 400), ortho=4.4)
    unpose(undo)
    studio.close()


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0


def option(args, name, default=None):
    return args[args.index(name) + 1] if name in args else default


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.abspath(option(args, "--out", os.path.join(here, "..", "..", "..")))

    clear_scene()
    materials = make_materials()
    collections = {}
    for name in ("FoxScout_Robot", "FoxScout_Car"):
        collections[name] = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collections[name])
    robot = build_robot(materials, collections["FoxScout_Robot"])
    car = build_car(materials, collections["FoxScout_Car"])
    car.location.x = BLEND_CAR_OFFSET
    bpy.context.view_layer.update()

    for root, budget in ((robot, ROBOT_TRI_BUDGET), (car, CAR_TRI_BUDGET)):
        tris = count_tris(root)
        print("%s: %d tris (budget %d), %.0f%% quads" % (root.name, tris, budget, 100 * quad_share(root)))
        if tris > budget:
            raise RuntimeError(root.name + " is over its triangle budget")

    export_fbx(robot, os.path.join(out, FBX_DIR, "FoxScout_Robot.fbx"))
    export_fbx(car, os.path.join(out, FBX_DIR, "FoxScout_Car.fbx"))
    if "--no-render" not in args:
        render_previews(robot, car, os.path.join(out, RENDER_DIR), int(option(args, "--samples", 32)))
    if "--views" in args:
        render_checks(robot, car, os.path.abspath(option(args, "--views")))

    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    blend = os.path.join(out, BLEND_PATH)
    os.makedirs(os.path.dirname(blend), exist_ok=True)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backup next to the file
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
    print("Fox Scout build finished with Blender " + bpy.app.version_string)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)  # make a headless run fail loudly
