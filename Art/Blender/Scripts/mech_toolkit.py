"""Shared Blender helpers for the MetalShift character build scripts.

Not run on its own: every build_<name>.py imports it. The method is the one used for the Fox Scout.
Models face Blender -Y with +Z up, which the FBX export turns into Unity +Z forward, +Y up. Sizes are in metres.
"""

import math
import os
import sys
import traceback

import bpy  # first: the pip build of Blender only exposes bmesh after this
import bmesh
from mathutils import Matrix, Vector

ROBOT_TRI_BUDGET = 8000
ALT_TRI_BUDGET = 6000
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

    def loft(self, sections, mat=0, axis="z", bevel=0.0, paint=None):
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

    def tube(self, p0, p1, radii, sides=10, mat=2, paint=None, stops=None, inner=None):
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

    def slab(self, outline, out, thick, mat=0, inset=0.012, side_mat=None):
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

    def block(self, centre, size, mat=2, bevel=0.01):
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
        for material in materials:
            mesh.materials.append(material)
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


def mirror(s, points):
    """Points written for the left (+X) side, moved to side s."""
    return [(x * s, y, z) for x, y, z in points]


def build_wheel(p, centre, s, r, width, sides, tyre, rim, hub, cap):
    """Tyre, dished rim, five spokes and a hub. s is the side the rim faces."""
    cx, cy, cz = centre
    half = width / 2
    profile = [(-half, 0.60 * r), (-half, 0.90 * r), (-half * 0.70, r), (half * 0.70, r), (half, 0.90 * r), (half, 0.72 * r), (half * 0.40, 0.66 * r)]
    points, faces, mats = [], [], []
    for x, radius in profile:
        for i in range(sides):
            a = 2 * math.pi * i / sides
            points.append((cx + s * x, cy + radius * math.sin(a), cz + radius * math.cos(a)))
    for b in range(len(profile) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            faces.append((b * sides + i, b * sides + j, (b + 1) * sides + j, (b + 1) * sides + i))
            mats.append(rim if b == 5 else tyre)
    for ring in (0, len(profile) - 1):
        for face in strip_cap(sides):
            faces.append(tuple(ring * sides + k for k in face))
            mats.append(tyre)
    p.add(points, faces, mats)
    for k in range(5):
        a = 2 * math.pi * k / 5

        def polar(radius, angle, x):
            return (cx + s * x, cy + radius * math.sin(a + angle), cz + radius * math.cos(a + angle))
        p.slab([polar(0.16 * r, -0.6, half * 0.55), polar(0.69 * r, -0.17, half * 0.72), polar(0.69 * r, 0.17, half * 0.72), polar(0.16 * r, 0.6, half * 0.55)],
               (s, 0, 0), half * 0.2, rim, half * 0.07)
    p.tube((cx + s * half * 0.5, cy, cz), (cx + s * half * 1.02, cy, cz), [0.23 * r, 0.23 * r, 0.14 * r], 10, hub, stops=[0, 0.75, 1], paint={"end": cap})


def build_fist(p, wrist, s, k, mat, plate):
    """Closed hand around a front-to-back grip line. k scales it. Returns the grip centre."""
    x, y, z = s * wrist[0], wrist[1], wrist[2]
    p.tube((x, y, z + 0.03 * k), (x, y, z - 0.03 * k), [0.036 * k, 0.040 * k, 0.036 * k], 8, mat)
    p.loft([((x, y, z - 0.025 * k), 0.065 * k, 0.09 * k, 0.015 * k), ((x, y, z - 0.05 * k), 0.08 * k, 0.12 * k, 0.02 * k), ((x, y, z - 0.10 * k), 0.075 * k, 0.12 * k, 0.02 * k)], mat)
    p.slab([(x + s * 0.036 * k, y + a * k, z + b * k) for a, b in ((-0.047, -0.04), (0.047, -0.04), (0.047, -0.10), (-0.047, -0.10))], (s, 0, 0), 0.018 * k, plate, 0.006 * k)
    for i in range(4):
        fy = y + (-0.045 + i * 0.030) * k
        p.block((x + s * 0.026 * k, fy, z - 0.122 * k), (0.032 * k, 0.026 * k, 0.05 * k), mat, 0)
        p.block((x - s * 0.012 * k, fy, z - 0.140 * k), (0.052 * k, 0.026 * k, 0.025 * k), mat, 0)
    p.block((x - s * 0.040 * k, y - 0.032 * k, z - 0.105 * k), (0.026 * k, 0.034 * k, 0.064 * k), mat, 0.005 * k)
    return x, y, z - 0.108 * k


def build_wing(p, stations, chord, paint):
    """Closed tapered panel. stations: (leading edge, trailing edge, thickness direction and size) from root to tip.

    chord lists the row positions from 0 (leading edge) to 1. paint(span_band, chord_band, outer_face) gives the material.
    """
    points, faces, mats = [], [], []
    rows = len(chord)
    for lead, trail, thick in stations:
        lead, trail, thick = Vector(lead), Vector(trail), Vector(thick)
        for face in (1, -1):
            for c in chord:
                swell = 0.30 if c in (0.0, 1.0) else 1.0
                points.append(lead.lerp(trail, c) + thick * (face * swell * 0.5))
    ring = 2 * rows
    for b in range(len(stations) - 1):
        for layer in (0, 1):
            for c in range(rows - 1):
                a = b * ring + layer * rows + c
                faces.append((a, a + 1, a + ring + 1, a + ring))
                mats.append(paint(b, c, layer == 0))
        for c, band in ((0, 0), (rows - 1, rows - 2)):
            a = b * ring + c
            faces.append((a, a + rows, a + rows + ring, a + ring))
            mats.append(paint(b, band, True))
    for b, band in ((0, 0), (len(stations) - 1, len(stations) - 2)):
        for c in range(rows - 1):
            a = b * ring + c
            faces.append((a, a + 1, a + rows + 1, a + rows))
            mats.append(paint(band, c, True))
    p.add(points, faces, mats)


def make_root(name, collection):
    root = bpy.data.objects.new(name, None)
    root.empty_display_size = 0.3
    collection.objects.link(root)
    return root


def finish_robot(parts, materials, collection, height):
    """Scale to the target height and check that the soles are on the ground."""
    top = max(v.co.z for p in parts for v in p.bm.verts if p.name == "Head")
    low = min(v.co.z for p in parts for v in p.bm.verts)
    if abs(low) > 1e-4:
        raise RuntimeError("robot soles must sit on z = 0, lowest point is %.4f" % low)
    for part in parts:
        part.finish(materials, collection, height / top)


def stand_on_ground(parts):
    """Drop or lift all parts and their pivots together so the lowest point is z = 0."""
    drop = Vector((0, 0, -min(v.co.z for p in parts for v in p.bm.verts)))
    for part in parts:
        part.origin += drop
        for v in part.bm.verts:
            v.co += drop


# ---------------------------------------------------------------- materials, export, render

def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def make_materials(colors):
    """colors: name -> (sRGB colour, glow strength). Returned in order, so part code can use plain indices."""
    result = []
    for name, (color, glow) in colors.items():
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        rgba = tuple(srgb_to_linear(c) for c in color) + (1.0,)
        mat.diffuse_color = rgba
        shader = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = rgba
        shader.inputs["Roughness"].default_value = 0.55
        if glow > 0:
            shader.inputs["Emission Color"].default_value = rgba
            shader.inputs["Emission Strength"].default_value = glow
        result.append(mat)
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


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0


def option(args, name, default=None):
    return args[args.index(name) + 1] if name in args else default


def run(name, colors, build_robot, build_alt, robot_pose, shots, alt_offset):
    """Build, check, export, render and save one character.

    Options after a lone "--": --no-render, --out DIR, --samples N, --only TEXT (pictures whose name contains TEXT),
    --views DIR (extra check pictures).
    shots: preview pictures as (file name, "robot" or "alt", direction, target, distance, size, lens).
    """
    try:
        args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
        here = os.path.dirname(os.path.abspath(__file__))
        out = os.path.abspath(option(args, "--out", os.path.join(here, "..", "..", "..")))
        clear_scene()
        materials = make_materials(colors)
        roots = {}
        for key, build, budget in (("Robot", build_robot, ROBOT_TRI_BUDGET), ("Alt", build_alt, ALT_TRI_BUDGET)):
            collection = bpy.data.collections.new(name + "_" + key)
            bpy.context.scene.collection.children.link(collection)
            root = roots[key] = make_root(name + "_" + key, collection)
            build(root, materials, collection)
            bpy.context.view_layer.update()
            tris = count_tris(root)
            print("%s: %d tris (budget %d), %.0f%% quads" % (root.name, tris, budget, 100 * quad_share(root)))
            if tris > budget:
                raise RuntimeError(root.name + " is over its triangle budget")
            export_fbx(root, os.path.join(out, "Assets/_Project/Art/Models", name, root.name + ".fbx"))
        robot, alt = roots["Robot"], roots["Alt"]
        alt.location.x = alt_offset  # side by side in the .blend only
        bpy.context.view_layer.update()

        if "--no-render" not in args:
            shots = [shot for shot in shots if option(args, "--only", "") in shot[0]]
            render_shots(robot, alt, robot_pose, shots, os.path.join(out, "docs/concept-art/models"), int(option(args, "--samples", 32)))
        if "--views" in args:
            render_checks(robot, alt, os.path.abspath(option(args, "--views")))

        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        blend = os.path.join(out, "Art/Blender", name, name.lower() + ".blend")
        os.makedirs(os.path.dirname(blend), exist_ok=True)
        bpy.data.orphans_purge(do_recursive=True)
        bpy.context.preferences.filepaths.save_version = 0  # no .blend1 backup next to the file
        bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
        print(name + " build finished with Blender " + bpy.app.version_string)
    except Exception:
        traceback.print_exc()
        sys.exit(1)  # make a headless run fail loudly


def render_shots(robot, alt, robot_pose, shots, out_dir, samples):
    studio = Studio(samples)
    for file_name, key, direction, target, distance, size, lens in shots:
        subject, hidden = (robot, alt) if key == "robot" else (alt, robot)
        undo, lift = [], 0.0
        if key == "robot":  # posed for the picture only: the .blend and FBX keep the neutral stance
            undo = pose(robot, {**robot_pose, "Foot_L": (0, 0, 0), "Foot_R": (0, 0, 0)})
            lift = plant_feet(robot)
        studio.shoot(os.path.join(out_dir, file_name), subject, hidden, direction, target, distance, size, lens, lift=lift)
        unpose(undo)
    studio.close()


def render_checks(robot, alt, out_dir):
    height = max((o.matrix_world @ v.co).z for o in family(robot) if o.type == "MESH" for v in o.data.vertices)
    corners = [o.matrix_world @ v.co - alt.location for o in family(alt) if o.type == "MESH" for v in o.data.vertices]
    span = 1.08 * max(max(c[k] for c in corners) - min(c[k] for c in corners) for k in (0, 1))
    middle = [(max(c[k] for c in corners) + min(c[k] for c in corners)) / 2 for k in range(3)]
    studio = Studio(samples=8)
    for view, d in {"front": (0, -1, 0), "side": (-1, 0, 0), "back": (0, 1, 0), "quarter": (-0.8, -1, 0.35), "quarter_back": (0.8, 1, 0.45)}.items():
        studio.shoot(os.path.join(out_dir, "robot_%s.png" % view), robot, alt, d, (0, 0, height / 2), 12, (470, 640), ortho=1.12 * height)
        studio.shoot(os.path.join(out_dir, "alt_%s.png" % view), alt, robot, d, middle, 10, (800, 480), ortho=span)
    studio.shoot(os.path.join(out_dir, "alt_top.png"), alt, robot, (0, -0.001, 1), middle, 10, (560, 560), ortho=span)
    studio.shoot(os.path.join(out_dir, "robot_head.png"), robot, alt, (-0.5, -1, 0.12), (0, 0, 0.85 * height), 12, (560, 560), ortho=0.46 * height)
    studio.close()
