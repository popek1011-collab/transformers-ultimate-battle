"""Extra shapes shared by the roster build scripts (Clank, Razorwing, Dreadnought, Mossback). Not run on its own."""

import math

import mech_toolkit as kit
from mech_toolkit import Vector, mirror, strip_cap


def chip(p, points, out, mat):
    """Small bare-metal patch for light battle wear."""
    n = len(points)
    lift = Vector(out).normalized() * 0.004
    base = [Vector(q) for q in points]
    p.add(base + [q + lift for q in base], [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)], mat)


def plus(p, centre, right, up, size, bar, thick, mat):
    """Medic plus sign. right and up lie in its plane; it is raised along right x up."""
    centre, right, up = Vector(centre), Vector(right).normalized(), Vector(up).normalized()
    out, a, b = right.cross(up), size / 2, bar / 2
    for x0, x1, y0, y1 in ((-b, b, -a, a), (-a, -b, -b, b), (b, a, -b, b)):
        p.slab([centre + right * x + up * y for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))], out, thick, mat, thick * 0.2)


def prism(p, outline, x0, x1, mat, paint=None):
    """Side profile of (y, z) points swept across the width from x0 to x1. paint maps an outline edge to a material."""
    n = len(outline)
    points = [(x, y, z) for x in (x0, x1) for y, z in outline]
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


def muzzle(p, p0, p1, radius, mat, dark, sides=10, lip=1.0, stops=None, radii=None):
    """Barrel with a recessed dark bore at p1."""
    radii = [r * radius for r in (radii or [1.0, 1.0])]
    stops = list(stops or [0.0, 1.0])
    length = (Vector(p1) - Vector(p0)).length
    bore = min(0.30, 0.9 * radius / length)
    n = len(radii)
    p.tube(p0, p1, radii + [radii[-1] * 0.74 * lip, radii[-1] * 0.70 * lip], sides, mat, stops=stops + [1.0, 1.0 - bore], paint={n: dark, "end": dark})


def shell(p, stations, row, paint):
    """Closed vehicle shell from cross-sections along the length.

    row(u) gives one half-section as (x, y, z) from the bottom centre round to the top centre; the other half is mirrored.
    paint(band, column) gives the material, with band -1 and -2 for the front and rear caps.
    """
    rows = [row(u) for u in stations]
    columns = len(rows[0])
    points = [q for r in rows for q in r]
    base = len(points)
    points += [(-x, y, z) for x, y, z in points]
    faces, mats = [], []
    for side in (0, base):
        for i in range(len(rows) - 1):
            for j in range(columns - 1):
                a = side + i * columns + j
                faces.append((a, a + 1, a + columns + 1, a + columns))
                mats.append(paint(i, j))
        for end, band in ((0, -1), (len(rows) - 1, -2)):
            for face in strip_cap_from_centre(columns):
                faces.append(tuple(side + end * columns + k for k in face))
                mats.append(paint(band, face[0]))
    p.add(points, faces, mats)


def strip_cap_from_centre(n):
    """Cap a half-section whose first and last points lie on the centre line."""
    faces, lo, hi = [], 0, n - 1
    while hi - lo >= 3:
        faces.append((lo, lo + 1, hi - 1, hi))
        lo, hi = lo + 1, hi - 1
    if hi - lo == 2:
        faces.append((lo, lo + 1, hi))
    return faces


def fin(p, s, base, mid, tip, mat):
    """Swept helmet fin or horn: three four-point rings written for the left side."""
    faces = [(b * 4 + i, b * 4 + (i + 1) % 4, b * 4 + 4 + (i + 1) % 4, b * 4 + 4 + i) for b in (0, 1) for i in range(4)]
    p.add(mirror(s, base + mid + tip), faces + [(0, 1, 2, 3), (8, 9, 10, 11)], mat)


def ring(x, y, z, w, d):
    """Four points around (x, y) at height z, for fin()."""
    return [(x - w / 2, y - d / 2, z), (x + w / 2, y - d / 2, z), (x + w / 2, y + d / 2, z), (x - w / 2, y + d / 2, z)]


def preview_shots(name, height, alt_name, alt_target, alt_distance, side=-1, back_off=2.85):
    """The four standard preview pictures. side -1 looks from the robot's right, 1 from its left.

    back_off is the camera distance in robot heights.
    """
    return [
        (name + "-robot.png", "robot", (0.60 * side, -1, 0.14), (0, 0, 0.49 * height), back_off * height, (1200, 1500), 80),
        (name + "-robot-back.png", "robot", (-0.65 * side, 1, 0.20), (0, 0, 0.49 * height), back_off * height, (1200, 1500), 80),
        (name + "-" + alt_name + ".png", "alt", (-0.95, -1, 0.45), alt_target, alt_distance, (1600, 1000), 75),
        (name + "-" + alt_name + "-back.png", "alt", (0.95, 1, 0.55), alt_target, alt_distance, (1600, 1000), 75),
    ]
