"""Extra shapes shared by the roster build scripts (blender-03 and blender-04). Not run on its own."""

import math

import mech_toolkit as kit
from mech_toolkit import Vector, mirror, strip_cap


def chip(p, points, out, mat):
    """Small bare-metal patch for light battle wear."""
    n = len(points)
    lift = Vector(out).normalized() * 0.004
    base = [Vector(q) for q in points]
    p.add(base + [q + lift for q in base], [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)], mat)


def lathe(p, centre, s, profile, sides, mats, closed=False, knobs=None):
    """Shape turned around the X axis. profile lists (x, radius) from the inner side outward to side s.

    mats gives one material per profile band, then the two end caps (inner, outer) unless closed, which joins the last
    row back to the first and leaves a real hole. knobs scales the radius of every second point on the listed rows.
    """
    cx, cy, cz = centre
    points, faces, paint = [], [], []
    for row, (x, radius) in enumerate(profile):
        for i in range(sides):
            a = 2 * math.pi * i / sides
            r = radius * (knobs[row] if knobs and row in knobs and i % 2 else 1.0)
            points.append((cx + s * x, cy + r * math.sin(a), cz + r * math.cos(a)))
    n = len(profile)
    for b in range(n if closed else n - 1):
        for i in range(sides):
            j, c = (i + 1) % sides, (b + 1) % n
            faces.append((b * sides + i, b * sides + j, c * sides + j, c * sides + i))
            paint.append(mats[b])
    if not closed:
        for row, mat in ((0, mats[n - 1]), (n - 1, mats[n])):
            for face in strip_cap(sides):
                faces.append(tuple(row * sides + k for k in face))
                paint.append(mat)
    p.add(points, faces, paint)


def panel(p, grid, offset, mat, paint=None):
    """Closed curved sheet. grid is rows of points; offset is the thickness vector. paint(row, column) is optional."""
    rows, columns, offset = len(grid), len(grid[0]), Vector(offset)
    front = [Vector(q) for row in grid for q in row]
    points, base = front + [q + offset for q in front], rows * columns
    faces, mats = [], []
    for i in range(rows - 1):
        for j in range(columns - 1):
            a = i * columns + j
            for start in (0, base):
                faces.append(tuple(start + k for k in (a, a + 1, a + columns + 1, a + columns)))
                mats.append(paint(i, j) if paint else mat)
    rim = list(range(columns)) + [i * columns + columns - 1 for i in range(1, rows)]
    rim += [(rows - 1) * columns + j for j in range(columns - 2, -1, -1)] + [i * columns for i in range(rows - 2, 0, -1)]
    for a, b in zip(rim, rim[1:] + rim[:1]):
        faces.append((a, b, b + base, a + base))
        mats.append(mat)
    p.add(points, faces, mats)


def hazard(p, outline, out, thick, plate, stripe, width, lean=1, inset=0.012):
    """Armour plate with raised diagonal warning stripes. outline is a convex, flat back edge, as for slab().

    width is the width of one stripe; lean flips the diagonal.
    """
    pts, out = [Vector(q) for q in outline], Vector(out)
    flat_out = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized()  # exact, so no stripe sinks into the plate
    out = flat_out if flat_out.dot(out) > 0 else -flat_out
    p.slab(outline, out, thick, plate, inset)
    mid = sum(pts, Vector()) / len(pts)
    up = Vector((0, 0, 1)) if abs(out.z) < 0.9 else Vector((0, 1, 0))
    right = up.cross(out).normalized()
    up = out.cross(right)
    flat = [((q - mid).dot(right), (q - mid).dot(up)) for q in pts]
    half = min(max(abs(a) for a, _ in flat), max(abs(b) for _, b in flat))
    shrink = 1 - 1.5 * min(inset, thick * 0.6) / half
    flat = [(a * shrink, b * shrink) for a, b in flat]

    def clip(poly, limit, sign):
        """Keep the part of poly where sign * (a + lean * b) <= sign * limit."""
        kept = []
        for (a0, b0), (a1, b1) in zip(poly, poly[1:] + poly[:1]):
            d0, d1 = (sign * (a + lean * b - limit) for a, b in ((a0, b0), (a1, b1)))
            if d0 <= 0:
                kept.append((a0, b0))
            if d0 * d1 < 0:
                t = d0 / (d0 - d1)
                kept.append((a0 + (a1 - a0) * t, b0 + (b1 - b0) * t))
        return kept
    step = width * math.sqrt(2)
    low, high = min(a + lean * b for a, b in flat), max(a + lean * b for a, b in flat)
    count = max(1, int((high - low) / step / 2 + 0.5))
    first = (low + high) / 2 - (count - 0.5) * step
    for k in range(count):
        band = clip(clip(flat, first + 2 * k * step, -1), first + (2 * k + 1) * step, 1)
        if len(band) >= 3:
            chip(p, [mid + right * a + up * b + out * (thick - 0.001) for a, b in band], out, stripe)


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
