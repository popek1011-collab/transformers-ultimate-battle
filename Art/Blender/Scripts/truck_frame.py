"""Six-wheel truck parts shared by build_grindstone.py and build_siphon.py. Not run on its own.

Cabs, decks, cranes and trim belong to each character's own script. Materials are passed in, so the order is free.
"""

import math

from mech_toolkit import Part, Vector, strip_cap
from mech_parts import lathe

AXLES = ("F", "M", "R")  # front, middle, rear


def truck_wheel(p, centre, s, r, width, sides, tyre, rim, hub, cap):
    """Knobbly tyre, deep-dished steel rim and a hub. s is the side the rim faces."""
    h = width / 2
    profile = [(-h * 0.80, 0.62 * r), (-h, 0.90 * r), (-h * 0.72, r), (h * 0.72, r), (h, 0.90 * r), (h * 0.96, 0.66 * r), (h * 0.80, 0.60 * r), (h * 0.34, 0.50 * r)]
    lathe(p, centre, s, profile, sides, [tyre] * 5 + [rim, hub] + [tyre, hub], knobs={1: 0.985, 2: 0.985, 3: 0.985, 4: 0.985})
    x, y, z = centre
    lathe(p, centre, s, [(h * 0.30, 0.30 * r), (h * 0.66, 0.28 * r), (h * 0.84, 0.17 * r)], 10, [rim, cap, rim, cap])


def six_wheels(root, axle_rows, track, r, width, paint, sides=18):
    """Six wheels on three axles, each its own part. axle_rows gives the Y of each axle from front to rear."""
    parts = []
    for y, end in zip(axle_rows, AXLES):
        for s, tag in ((1, "L"), (-1, "R")):
            wheel = Part("Wheel_" + end + tag, (s * track, y, r), root)
            truck_wheel(wheel, wheel.origin, s, r, width, sides, *paint)
            parts.append(wheel)
    return parts


def taper(p, outline, half, mat, paint=None):
    """Side profile of (y, z) points, with half(z) as the half width at each height. paint maps an edge to a material."""
    n = len(outline)
    points = [(s * half(z), y, z) for s in (-1, 1) for y, z in outline]
    faces, mats = [], []
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, j + n, i + n))
        mats.append((paint or {}).get(i, mat))
    for base in (0, n):
        for face in strip_cap(n):
            faces.append(tuple(base + k for k in face))
            mats.append(mat)
    p.add(points, faces, mats)


def fender(p, x0, x1, path, thick, mat):
    """Armoured mudguard: a strip of plate following path, a list of (y, z) points, from x0 to x1."""
    n = len(path)
    normals = []
    for i in range(n):
        a, b = Vector((*path[max(i - 1, 0)], 0)), Vector((*path[min(i + 1, n - 1)], 0))
        d = (b - a).normalized()
        normals.append((-d.y, d.x))
    points = []
    for (y, z), (ny, nz) in zip(path, normals):
        points += [(x0, y, z), (x1, y, z), (x1, y + ny * thick, z + nz * thick), (x0, y + ny * thick, z + nz * thick)]
    faces = [(4 * i + k, 4 * i + (k + 1) % 4, 4 * i + 4 + (k + 1) % 4, 4 * i + 4 + k) for i in range(n - 1) for k in range(4)]
    p.add(points, faces + [(0, 1, 2, 3), tuple(4 * (n - 1) + k for k in range(4))], mat)


def arch_path(y0, y1, r, top, foot):
    """Flat-topped wheel arch over one axle (y0 == y1) or a pair, front to rear. top is its height, foot its lower end."""
    return [(y0 - r, foot), (y0 - r * 0.94, top - r * 0.42), (y0 - r * 0.55, top), (y1 + r * 0.55, top), (y1 + r * 0.94, top - r * 0.42), (y1 + r, foot)]


def chassis(p, y0, y1, axle_rows, r, track, mat):
    """Ladder frame and axles."""
    for s in (1, -1):
        p.loft([((s * 0.34, y0, r + 0.10), 0.12, 0.22, 0.02), ((s * 0.34, y1, r + 0.10), 0.12, 0.22, 0.02)], mat, "y")
    for y in axle_rows:
        p.tube((-track, y, r), (track, y, r), [0.065, 0.065], 8, mat)
        p.loft([((0, y - 0.15, r), 0.16, 0.16, 0.04), ((0, y, r), 0.26, 0.26, 0.06), ((0, y + 0.15, r), 0.16, 0.16, 0.04)], mat, "y")


def strut(p, a, b, radius, sleeve, rod, split=0.55, sides=8):
    """Hydraulic ram: a thick sleeve from a, then a thin bright rod to b."""
    p.tube(a, b, [radius, radius, radius * 0.55, radius * 0.55], sides, sleeve, stops=[0, split, split + 0.01, 1], paint={2: rod, "end": rod})


def beam(p, a, b, size_a, size_b, mat, chamfer=0.02, up=(0, 0, 1)):
    """Box girder from a to b. size is (width, height) at each end; width lies across the vehicle."""
    a, b = Vector(a), Vector(b)
    along = (b - a).normalized()
    side = along.cross(Vector(up)).normalized()
    top = side.cross(along)
    points = []
    for centre, (w, h) in ((a, size_a), (b, size_b)):
        w, h = w / 2, h / 2
        c = min(chamfer, w * 0.9, h * 0.9)
        points += [centre + side * x + top * z for x, z in ((-w + c, -h), (w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h + c))]
    faces = [(k, (k + 1) % 8, (k + 1) % 8 + 8, k + 8) for k in range(8)]
    for base in (0, 8):
        faces += [tuple(base + k for k in quad) for quad in ((0, 1, 2, 7), (7, 2, 3, 6), (6, 3, 4, 5))]
    p.add(points, faces, mat)


def mirrors(p, s, y, z, x, mat, glass_mat):
    """Truck door mirror on a bracket."""
    p.tube((s * (x - 0.10), y, z + 0.16), (s * (x + 0.10), y - 0.02, z + 0.16), [0.018, 0.018], 6, mat)
    p.loft([((s * (x + 0.10), y - 0.02, z - 0.16), 0.09, 0.07, 0.02), ((s * (x + 0.11), y - 0.02, z + 0.02), 0.12, 0.09, 0.025), ((s * (x + 0.10), y - 0.02, z + 0.20), 0.09, 0.07, 0.02)], mat)
    p.slab([(s * (x + 0.11) + a, y + 0.018, z + b) for a, b in ((-0.035, 0.12), (0.035, 0.12), (0.035, -0.10), (-0.035, -0.10))], (0, 1, 0), 0.012, glass_mat, 0.003)
