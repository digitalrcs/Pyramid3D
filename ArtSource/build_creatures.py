# build_creatures.py
# Version 1.7 creatures and the explorer's revolver. Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_creatures.py
#
# Exports Assets/Resources/Models/enemy_cobra.fbx, enemy_bat.fbx,
# enemy_scorpion.fbx and weapon_pistol.fbx.
#
# Same conventions as build_models.py: Blender -Y is the front, +Z is up,
# metres, feet on z=0 (except the bat, which is centred on its body). Moving
# parts are separate objects whose origins sit at their joints, so the game
# can sway, flap and snap them in code:
#   enemy_cobra    Body0..Body5 (tail -> neck, pivot at the head-side joint), Head
#   enemy_bat      Body, WingL, WingR (pivots at the shoulders; flap about Y)
#   enemy_scorpion Body, ClawL, ClawR, Tail, Leg0..Leg2 (left, front to back),
#                  Leg3..Leg5 (right, front to back)
#   weapon_pistol  Pistol (origin at the grip)
# "L" is the creature's own left, which is Blender -X (as on the mummy).

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import (box, cylinder, export, finish, join, lathe, material, mesh_object,  # noqa: E402
                          sphere, torus, tube)

random.seed(17)


# ----- Helpers -----

def multi_material(name, bm, mats):
    """Makes a mesh object from bm with several materials, keeping each face's material_index
    (finish() resets the slots, so the indices are put back afterwards)."""
    indices = [f.material_index for f in bm.faces]
    obj = finish(mesh_object(name, bm), mats[0])
    for extra in mats[1:]:
        obj.data.materials.append(material(extra))
    obj.data.polygons.foreach_set("material_index", indices)
    obj.data.update()
    return obj


def rotate_about(objects, pivot, angle, axis="X"):
    """Turns already-placed parts about a hinge point (used to open jaws)."""
    bpy.context.view_layer.update()
    pivot = Vector(pivot)
    turn = Matrix.Translation(pivot) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation(-pivot)
    for obj in objects:
        obj.matrix_world = turn @ obj.matrix_world


def ellipsoid(name, mat, a, b, width, height=None, segments=20, rings=10, roll=0.0):
    """A stretched sphere spanning point a to point b (armour plates, limb segments)."""
    a, b = Vector(a), Vector(b)
    obj = sphere(name, mat, (a + b) / 2, (width, height if height else width, (b - a).length / 2), segments, rings)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((b - a).normalized()) @ \
        Matrix.Rotation(roll, 4, "Z").to_quaternion()
    return obj


def cone(name, mat, base, tip, radius, segments=10):
    return cylinder(name, mat, base, tip, radius, 0.0005, segments)


def orient(obj, direction):
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(Vector(direction).normalized())
    return obj


def catmull_rom(points, per_span=40):
    """Dense smooth path through control points."""
    pts = [Vector(p) for p in points]
    pts = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for k in range(per_span):
            t = k / per_span
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    out.append(pts[-2].copy())
    return out


def resample(path, spacing):
    """Even spacing along a dense path; returns points and their distance along it."""
    lengths = [0.0]
    for i in range(1, len(path)):
        lengths.append(lengths[-1] + (path[i] - path[i - 1]).length)
    total = lengths[-1]
    count = max(2, int(round(total / spacing)) + 1)
    points, dist, j = [], [], 0
    for k in range(count):
        s = total * k / (count - 1)
        while j < len(path) - 2 and lengths[j + 1] < s:
            j += 1
        span = lengths[j + 1] - lengths[j]
        t = 0 if span == 0 else (s - lengths[j]) / span
        points.append(path[j].lerp(path[j + 1], min(1.0, max(0.0, t))))
        dist.append(s)
    return points, dist, total


def frames(points, up=(0, 0, 1)):
    """Parallel-transport frames (tangent, side, up) along a path, so a swept tube never twists."""
    tangents = []
    for i in range(len(points)):
        a = points[max(0, i - 1)]
        b = points[min(len(points) - 1, i + 1)]
        tangents.append((b - a).normalized())
    normal = Vector(up)
    normal = (normal - tangents[0] * normal.dot(tangents[0])).normalized()
    result = []
    for i, t in enumerate(tangents):
        if i > 0:
            normal = tangents[i - 1].rotation_difference(t) @ normal
            normal = (normal - t * normal.dot(t)).normalized()
        result.append((t, t.cross(normal).normalized(), normal))
    return result


def sweep(name, mats, points, radii, frame_list, colour, sides=16, widen=1.0, cap_start=False, cap_end=False):
    """A tube through points with a radius per point. colour(ring, angle) picks each face's
    material index into mats (angle 0 = side, +pi/2 = back/top, -pi/2 = belly)."""
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(points):
        _, side, up = frame_list[i]
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            ring.append(bm.verts.new(p + side * (math.cos(a) * radii[i] * widen) + up * (math.sin(a) * radii[i])))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            face = bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
            face.material_index = colour(i, 2 * math.pi * (k + 0.5) / sides)
    for do_cap, ring_index, centre in ((cap_start, 0, points[0]), (cap_end, -1, points[-1])):
        if do_cap:
            mid = bm.verts.new(centre)
            ring = rings[ring_index]
            for k in range(sides):
                face = bm.faces.new((ring[k], ring[(k + 1) % sides], mid))
                face.material_index = 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return multi_material(name, bm, mats)


def slab(name, mat, outline, thickness, x=0.0, bevel=0.0):
    """Like prism() (outline in the Y-Z plane, extruded along X) but centred on x and bevelled."""
    bm = bmesh.new()
    front = [bm.verts.new((x - thickness / 2, y, z)) for y, z in outline]
    face = bm.faces.new(front)
    made = bmesh.ops.extrude_face_region(bm, geom=[face])
    moved = [g for g in made["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=moved, vec=(thickness, 0, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
    return finish(mesh_object(name, bm), mat)


def sheet(name, mats, grid, thickness, colour_front, colour_back):
    """A thin two-sided panel from a grid of points [row][col] (wing membranes, the hood).
    The back surface is offset by thickness(row, col) along the panel's normal."""
    rows, cols = len(grid), len(grid[0])
    bm = bmesh.new()
    front, back = [], []
    for i in range(rows):
        f_row, b_row = [], []
        for j in range(cols):
            p = grid[i][j]
            di = grid[min(rows - 1, i + 1)][j] - grid[max(0, i - 1)][j]
            dj = grid[i][min(cols - 1, j + 1)] - grid[i][max(0, j - 1)]
            n = di.cross(dj)
            n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))
            f_row.append(bm.verts.new(p))
            b_row.append(bm.verts.new(p + n * thickness(i, j)))
        front.append(f_row)
        back.append(b_row)
    for i in range(rows - 1):
        for j in range(cols - 1):
            f = bm.faces.new((front[i][j], front[i][j + 1], front[i + 1][j + 1], front[i + 1][j]))
            f.material_index = colour_front(i, j)
            b = bm.faces.new((back[i][j], back[i + 1][j], back[i + 1][j + 1], back[i][j + 1]))
            b.material_index = colour_back(i, j)
    border = [(0, j) for j in range(cols)] + [(i, cols - 1) for i in range(1, rows)] + \
             [(rows - 1, j) for j in range(cols - 2, -1, -1)] + [(i, 0) for i in range(rows - 2, 0, -1)]
    for k in range(len(border)):
        (i0, j0), (i1, j1) = border[k], border[(k + 1) % len(border)]
        e = bm.faces.new((front[i0][j0], back[i0][j0], back[i1][j1], front[i1][j1]))
        e.material_index = colour_front(min(i0, rows - 2), min(j0, cols - 2))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return multi_material(name, bm, mats)


def report(objects):
    """Prints each part's name, pivot and triangle count before export."""
    bpy.context.view_layer.update()
    total = 0
    for obj in objects:
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        total += tris
        print("  part %-7s pivot (%.3f, %.3f, %.3f)  %5d tris" % ((obj.name,) + tuple(obj.location) + (tris,)))
    print("  total triangles:", total)


def ship(filename, objects):
    report(objects)
    export(filename, objects)


# ----- Cobra -----

def build_cobra():
    # Spine from the tail tip (coiled on the floor behind, +Y) up to the neck, rearing at the front.
    floor = [(0.30, 0.92), (0.08, 0.98), (-0.16, 0.86), (-0.24, 0.62), (-0.12, 0.40), (0.10, 0.32), (0.16, 0.14)]
    control = [(x * 0.78, y * 0.78 + 0.03, 0.0) for x, y in floor] + [(0.05, 0.0, 0.02), (0.0, -0.06, 0.22), (0.0, -0.04, 0.48), (0.0, 0.0, 0.70), (0.0, -0.06, 0.86)]
    points, dist, total = resample(catmull_rom(control), 0.0125)
    print("  cobra spine length %.2f m" % total)

    def radius_at(f):
        # Thin tail, thickest about 40% along, slimmer neck.
        if f < 0.4:
            return 0.008 + 0.054 * math.sin(f / 0.4 * math.pi / 2) ** 0.8
        return 0.062 - 0.018 * ((f - 0.4) / 0.6) ** 1.3

    radii = [radius_at(d / total) for d in dist]
    for i, p in enumerate(points):  # rest the floor part on the ground
        p.z = max(p.z, radii[i])
    frame_list = frames(points)

    # Materials: 0 jade scales, 1 gold band, 2 black band, 3 amber belly, 4 obsidian back diamonds.
    mats = ["jade", "gold", "black", "amber", "obsidian"]

    def colour(i, angle):
        phase = (dist[i] % 0.11) / 0.11
        if phase < 0.09:
            return 1
        if phase < 0.17 or 0.92 < phase:
            return 2
        if math.sin(angle) < -0.55:
            return 3
        if 0.45 < phase < 0.7 and math.sin(angle) > 0.8:
            return 4
        return 0

    # Six segments, tail to neck; each pivots at its head-side joint.
    cuts = [0.0, 0.22, 0.40, 0.56, 0.70, 0.84, 1.0]
    idx = [min(len(points) - 1, int(round(c * (len(points) - 1)))) for c in cuts]
    parts = []
    for k in range(6):
        a, b = idx[k], idx[k + 1]
        piece = [sweep("Seg%d" % k, mats, points[a:b + 1], radii[a:b + 1], frame_list[a:b + 1],
                       lambda i, ang, off=a: colour(i + off, ang), sides=18, widen=1.12,
                       cap_start=(k == 0), cap_end=(k == 5))]
        if k < 5:  # a hub at the joint so swaying never opens a gap
            piece.append(sphere("Hub%d" % k, "jade", points[b], (radii[b], radii[b], radii[b]), 18, 9))
        parts.append(join("Body%d" % k, piece, tuple(points[b])))

    neck = points[-1].copy()
    head = []
    # The hood: a cupped, flaring shield around the neck; gold and lapis bands like a royal uraeus on
    # the front, jade with a black spectacle mark on the back.
    rows, cols = 16, 19
    width, height = 0.19, 0.36
    base_z = neck.z - 0.2
    grid = []
    for i in range(rows):
        v = i / (rows - 1)
        half = 0.035 + width * math.sin(math.pi * v ** 1.36) ** 0.75
        row = []
        for j in range(cols):
            u = j / (cols - 1) * 2 - 1
            x = u * half
            y = neck.y + 0.03 + 0.04 * (1 - v) - 0.075 * u * u * (half / width)
            row.append(Vector((x, y, base_z + v * height)))
        grid.append(row)

    def hood_front(i, j):
        u = abs(j / (cols - 2) * 2 - 1)
        if u < 0.12 or i < 2:
            return 0
        return 1 if i % 2 else 0

    def hood_back(i, j):
        u, v = j / (cols - 2) * 2 - 1, i / (rows - 2)
        if ((abs(u) - 0.42) / 0.22) ** 2 + ((v - 0.62) / 0.12) ** 2 < 1:
            return 3
        return 2

    head.append(sheet("Hood", ["gold", "lapis", "jade", "black"], grid,
                      lambda i, j: 0.014 * (1 - 0.6 * abs(j / (cols - 1) * 2 - 1)), hood_front, hood_back))
    head.append(ellipsoid("HoodNeck", "jade", neck + Vector((0, 0.0, -0.18)), neck + Vector((0, -0.07, 0.14)), 0.05, 0.046))

    hinge = Vector((0, neck.y - 0.08, neck.z + 0.13))
    skull = sphere("Skull", "jade", hinge + Vector((0, -0.085, 0.012)), (0.062, 0.1, 0.042), 24, 12)
    crown = sphere("Crown", "gold", hinge + Vector((0, -0.07, 0.04)), (0.045, 0.07, 0.018), 20, 8)
    brow_l = sphere("BrowL", "obsidian", hinge + Vector((-0.04, -0.12, 0.035)), (0.02, 0.035, 0.012))
    brow_r = sphere("BrowR", "obsidian", hinge + Vector((0.04, -0.12, 0.035)), (0.02, 0.035, 0.012))
    eye_l = sphere("EyeL", "eye_glow", hinge + Vector((-0.047, -0.125, 0.022)), (0.014, 0.016, 0.013), 16, 8)
    eye_r = sphere("EyeR", "eye_glow", hinge + Vector((0.047, -0.125, 0.022)), (0.014, 0.016, 0.013), 16, 8)
    nose_l = sphere("NostrilL", "black", hinge + Vector((-0.016, -0.18, 0.02)), (0.006, 0.006, 0.004), 8, 4)
    nose_r = sphere("NostrilR", "black", hinge + Vector((0.016, -0.18, 0.02)), (0.006, 0.006, 0.004), 8, 4)
    palate = sphere("Palate", "velvet", hinge + Vector((0, -0.09, -0.012)), (0.05, 0.085, 0.012), 18, 8)
    fang_l = cone("FangL", "ivory", hinge + Vector((-0.024, -0.155, -0.012)), hinge + Vector((-0.022, -0.16, -0.058)), 0.0055, 10)
    fang_r = cone("FangR", "ivory", hinge + Vector((0.024, -0.155, -0.012)), hinge + Vector((0.022, -0.16, -0.058)), 0.0055, 10)
    upper = [skull, crown, brow_l, brow_r, eye_l, eye_r, nose_l, nose_r, palate, fang_l, fang_r]
    for side in (-1, 1):  # a row of small teeth along the upper jaw
        for t in range(3):
            upper.append(cone("Tooth%d%d" % (side, t), "ivory", hinge + Vector((side * (0.035 - t * 0.004), -0.07 - t * 0.025, -0.012)),
                              hinge + Vector((side * (0.035 - t * 0.004), -0.07 - t * 0.025, -0.026)), 0.0025, 6))
    rotate_about(upper, hinge, math.radians(-14))

    jaw = sphere("Jaw", "jade", hinge + Vector((0, -0.08, -0.014)), (0.05, 0.09, 0.016), 20, 10)
    tongue_bed = sphere("Tongue", "velvet", hinge + Vector((0, -0.07, -0.002)), (0.036, 0.07, 0.008), 14, 6)
    chin = sphere("Chin", "amber", hinge + Vector((0, -0.08, -0.024)), (0.042, 0.08, 0.01), 16, 6)
    lower = [jaw, tongue_bed, chin]
    rotate_about(lower, hinge, math.radians(28))
    tip = hinge + Vector((0, -0.17, -0.06))
    lower.append(tube("Fork", "black", [hinge + Vector((0, -0.08, -0.02)), hinge + Vector((0, -0.14, -0.05)), tip], 0.004))
    lower.append(tube("ForkL", "black", [tip, tip + Vector((-0.012, -0.03, -0.004))], 0.0025))
    lower.append(tube("ForkR", "black", [tip, tip + Vector((0.012, -0.03, -0.004))], 0.0025))
    head += upper + lower
    parts.append(join("Head", head, tuple(neck)))
    ship("enemy_cobra", parts)


# ----- Bat -----

def membrane_panel(a_path, b_path, across, sag, scallop_dir=None, scallop=0.0):
    """Grid between two equally long point lists; the far row can scallop inward."""
    rows = len(a_path)
    grid = []
    for i in range(rows):
        f = i / (rows - 1)
        row = []
        for j in range(across + 1):
            u = j / across
            p = a_path[i].lerp(b_path[i], u)
            p = p + Vector((0, 0, -sag * math.sin(math.pi * u) * math.sin(math.pi * min(1.0, f * 1.2))))
            if scallop_dir is not None:
                p = p + scallop_dir * (scallop * math.sin(math.pi * u) * f ** 3)
            row.append(p)
        grid.append(row)
    return grid


def dense(points):
    out = []
    for i in range(len(points) - 1):
        a, b = Vector(points[i]), Vector(points[i + 1])
        out += [a.lerp(b, t / 30) for t in range(30)]
    out.append(Vector(points[-1]))
    return out


def along(points, count):
    pts, _, _ = resample(dense(points), 0.002)
    return [pts[int(round(k * (len(pts) - 1) / (count - 1)))].copy() for k in range(count)]


def build_bat_wing(side):
    s = -1 if side == "L" else 1
    shoulder = Vector((s * 0.055, -0.05, 0.03))
    elbow = Vector((s * 0.22, 0.03, 0.05))
    wrist = Vector((s * 0.40, -0.08, 0.06))
    tips = {2: Vector((s * 0.70, -0.05, 0.03)), 3: Vector((s * 0.63, 0.20, 0.0)),
            4: Vector((s * 0.47, 0.30, 0.0)), 5: Vector((s * 0.30, 0.25, 0.01))}
    hip = Vector((s * 0.05, 0.15, -0.01))

    def knuckle(n):
        return wrist.lerp(tips[n], 0.55) + Vector((0, 0.02 if n > 2 else -0.01, 0.012))

    def ray(n):
        start = wrist + (knuckle(n) - wrist).normalized() * 0.012
        return [start, knuckle(n), tips[n]]

    parts = []
    # Bones: arm, forearm and four long fingers, with knuckles; a hooked thumb claw at the wrist.
    parts.append(cylinder("Humerus", "black", shoulder, elbow, 0.016, 0.012, 12))
    parts.append(cylinder("Forearm", "black", elbow, wrist, 0.012, 0.009, 12))
    parts.append(sphere("Shoulder", "black", shoulder, (0.026, 0.026, 0.024), 14, 7))
    parts.append(sphere("Elbow", "black", elbow, (0.014, 0.014, 0.014), 12, 6))
    parts.append(sphere("Wrist", "black", wrist, (0.015, 0.015, 0.013), 12, 6))
    for n in (2, 3, 4, 5):
        k = knuckle(n)
        parts.append(cylinder("Fa%d" % n, "black", wrist, k, 0.0065, 0.005, 8))
        parts.append(cylinder("Fb%d" % n, "black", k, tips[n], 0.005, 0.0022, 8))
        parts.append(sphere("K%d" % n, "black", k, (0.0075, 0.0075, 0.0075), 8, 4))
    thumb_tip = wrist + Vector((s * 0.01, -0.05, 0.025))
    parts.append(cylinder("Thumb", "black", wrist, thumb_tip, 0.006, 0.004, 8))
    parts.append(cone("ThumbClaw", "ivory", thumb_tip, thumb_tip + Vector((s * 0.004, -0.012, -0.018)), 0.004, 8))

    # Membranes: velvet panels between the fingers with scalloped trailing edges, an inner panel from
    # the arm down to the body, and a small leading-edge flap in front of the arm.
    panels = []
    rows = 12
    for a, b in ((2, 3), (3, 4), (4, 5)):
        mid = (tips[a] + tips[b]) / 2
        panels.append(membrane_panel(along(ray(a), rows), along(ray(b), rows), 7, 0.012,
                                     (wrist - mid).normalized(), 0.07))
    trailing = [hip, (hip + tips[5]) / 2 + Vector((s * -0.03, -0.07, 0.0)), tips[5]]
    panels.append(membrane_panel(along([shoulder, elbow, wrist], rows), along(trailing, rows), 7, 0.015))
    front_edge = [shoulder + Vector((0, -0.01, 0.0)), (shoulder + wrist) / 2 + Vector((0, -0.04, 0.005)), wrist]
    panels.append(membrane_panel(along([shoulder, elbow, wrist], 10), along(front_edge, 10), 3, 0.004))
    for n, grid in enumerate(panels):
        parts.append(sheet("Membrane%d" % n, ["velvet", "black"], grid, lambda i, j: 0.004,
                           lambda i, j: 0, lambda i, j: 0))
    return join("Wing" + side, parts, tuple(shoulder))


def build_bat():
    body = []
    body.append(sphere("Torso", "black", (0, 0.03, 0), (0.07, 0.12, 0.062), 24, 12))
    body.append(sphere("Ruff", "clay", (0, -0.065, 0.0), (0.062, 0.06, 0.056), 20, 10))
    body.append(sphere("Belly", "clay", (0, 0.04, -0.03), (0.05, 0.09, 0.035), 18, 8))
    # Fur: little tufts all over the back and shoulders, swept toward the tail.
    for i in range(70):
        a = random.uniform(-math.pi, math.pi)
        b = random.uniform(-0.2, 1.2)
        n = Vector((math.cos(b) * math.sin(a), math.cos(a) * 0.9, math.sin(b) * 0.9 + 0.1)).normalized()
        p = Vector((n.x * 0.068, 0.03 + n.y * 0.115, n.z * 0.06))
        tuft = lathe("Tuft%d" % i, "black" if p.y > -0.03 else "clay",
                     [(0, 0), (0.009, 0), (0.005, 0.012), (0, 0.024)], 6, tuple(p))
        orient(tuft, n + Vector((0, 1.3, 0)))
        body.append(tuft)

    hc = Vector((0, -0.125, 0.02))
    body.append(sphere("Head", "black", hc, (0.05, 0.048, 0.046), 22, 11))
    body.append(sphere("Snout", "clay", hc + Vector((0, -0.045, -0.012)), (0.028, 0.035, 0.024), 16, 8))
    body.append(sphere("NoseLeaf", "clay", hc + Vector((0, -0.078, 0.005)), (0.012, 0.006, 0.02), 12, 6))
    body.append(sphere("NostrilL", "black", hc + Vector((-0.007, -0.083, -0.004)), (0.003, 0.003, 0.003), 6, 4))
    body.append(sphere("NostrilR", "black", hc + Vector((0.007, -0.083, -0.004)), (0.003, 0.003, 0.003), 6, 4))
    body.append(sphere("Mouth", "velvet", hc + Vector((0, -0.065, -0.03)), (0.02, 0.014, 0.008), 12, 6))
    for side in (-1, 1):
        body.append(cone("Fang%d" % side, "ivory", hc + Vector((side * 0.011, -0.072, -0.024)),
                         hc + Vector((side * 0.010, -0.074, -0.046)), 0.0038, 8))
        body.append(sphere("Eye%d" % side, "eye_glow", hc + Vector((side * 0.026, -0.04, 0.018)), (0.011, 0.009, 0.01), 12, 6))
        body.append(sphere("Lid%d" % side, "black", hc + Vector((side * 0.026, -0.036, 0.026)), (0.014, 0.01, 0.006), 10, 5))
        # Tall pointed ears, flattened, tipped outward and back, with clay insides facing forward.
        ear = lathe("Ear%d" % side, "black", [(0, 0), (0.028, 0), (0.022, 0.05), (0.008, 0.09), (0, 0.1)], 14,
                    tuple(hc + Vector((side * 0.03, 0.0, 0.025))))
        inner = lathe("EarIn%d" % side, "clay", [(0, 0), (0.019, 0), (0.014, 0.05), (0.004, 0.08), (0, 0.085)], 12,
                      tuple(hc + Vector((side * 0.03, -0.006, 0.03))))
        for part, flat in ((ear, 0.35), (inner, 0.3)):
            part.scale = (1, flat, 1)
            part.rotation_euler = (math.radians(-12), math.radians(side * 28), 0)
        body += [ear, inner]
        # Hind legs trailing back with hooked toes.
        knee = Vector((side * 0.05, 0.12, -0.03))
        foot = Vector((side * 0.075, 0.2, -0.035))
        body.append(cylinder("Thigh%d" % side, "black", (side * 0.035, 0.09, -0.02), knee, 0.011, 0.008, 10))
        body.append(cylinder("Shin%d" % side, "black", knee, foot, 0.008, 0.006, 10))
        body.append(sphere("Foot%d" % side, "clay", foot, (0.012, 0.015, 0.007), 10, 5))
        for t in range(3):
            toe = foot + Vector((side * (t - 1) * 0.007, 0.012, 0.0))
            body.append(cone("Toe%d%d" % (side, t), "ivory", toe, toe + Vector((0, 0.012, 0.01)), 0.0025, 6))
    body.append(cylinder("Tail", "black", (0, 0.14, -0.015), (0, 0.22, -0.03), 0.006, 0.003, 8))
    tail_web = membrane_panel(along([(-0.05, 0.12, -0.03), (-0.075, 0.2, -0.035)], 6),
                              along([(0.0, 0.14, -0.015), (0.0, 0.22, -0.03)], 6), 4, 0.004)
    body.append(sheet("TailWebL", ["velvet"], tail_web, lambda i, j: 0.003, lambda i, j: 0, lambda i, j: 0))
    tail_web = membrane_panel(along([(0.0, 0.14, -0.015), (0.0, 0.22, -0.03)], 6),
                              along([(0.05, 0.12, -0.03), (0.075, 0.2, -0.035)], 6), 4, 0.004)
    body.append(sheet("TailWebR", ["velvet"], tail_web, lambda i, j: 0.003, lambda i, j: 0, lambda i, j: 0))

    parts = [join("Body", body, (0, 0, 0)), build_bat_wing("L"), build_bat_wing("R")]
    ship("enemy_bat", parts)


# ----- Scorpion -----

def build_scorpion():
    body = []
    # Cephalothorax shield, then seven overlapping armour plates over an amber underbelly.
    body.append(sphere("Shield", "obsidian", (0, -0.3, 0.24), (0.165, 0.17, 0.085), 20, 10))
    body.append(sphere("ShieldRim", "bronze", (0, -0.3, 0.225), (0.172, 0.176, 0.06), 20, 6))
    body.append(sphere("Underbelly", "amber", (0, 0.06, 0.19), (0.17, 0.42, 0.06), 16, 8))
    widths = [0.36, 0.40, 0.43, 0.43, 0.40, 0.35, 0.28]
    for i, w in enumerate(widths):
        y = -0.15 + i * 0.085
        z = 0.245 + 0.012 * math.sin(i / 6 * math.pi)
        body.append(sphere("Plate%d" % i, "obsidian", (0, y, z), (w / 2, 0.068, 0.078), 16, 8))
        body.append(sphere("Band%d" % i, "bronze", (0, y + 0.035, z - 0.012), (w / 2 + 0.006, 0.03, 0.07), 14, 5))
        body.append(sphere("Keel%d" % i, "bronze", (0, y - 0.005, z + 0.074), (0.018, 0.04, 0.012), 8, 4))
    # Eyes: a glowing pair on a raised mound, and three small glowing eyes at each front corner.
    body.append(sphere("Mound", "obsidian", (0, -0.36, 0.315), (0.04, 0.035, 0.022), 14, 7))
    for side in (-1, 1):
        body.append(sphere("EyeM%d" % side, "eye_glow", (side * 0.022, -0.375, 0.33), (0.016, 0.016, 0.014), 10, 5))
        for t in range(3):
            body.append(sphere("EyeS%d%d" % (side, t), "eye_glow",
                               (side * (0.1 + t * 0.018), -0.43 + t * 0.012, 0.27 - t * 0.004), (0.008, 0.008, 0.008), 6, 4))
        body.append(ellipsoid("Chelicera%d" % side, "bronze", (side * 0.035, -0.42, 0.21), (side * 0.04, -0.5, 0.2), 0.022, 0.018, 10, 5))
        body.append(cone("Fangtip%d" % side, "amber", (side * 0.04, -0.5, 0.2), (side * 0.03, -0.53, 0.18), 0.01, 8))
        for i in range(3):  # sockets where the legs join
            body.append(sphere("Socket%d%d" % (side, i), "bronze", (side * 0.16, (-0.24, -0.06, 0.12)[i], 0.2), (0.035, 0.035, 0.03), 8, 4))
        body.append(sphere("ClawSocket%d" % side, "bronze", (side * 0.15, -0.4, 0.22), (0.04, 0.04, 0.035), 10, 5))
    parts = [join("Body", body, (0, 0, 0))]

    # Pincers: arm segments reaching forward to big bulbous hands with curved, notched fingers.
    for side, s in (("L", -1), ("R", 1)):
        sh = Vector((s * 0.15, -0.4, 0.22))
        e1 = Vector((s * 0.35, -0.5, 0.28))
        e2 = Vector((s * 0.33, -0.7, 0.27))
        hand_a, hand_b = Vector((s * 0.31, -0.74, 0.27)), Vector((s * 0.29, -0.94, 0.27))
        claw = [ellipsoid("Femur", "obsidian", sh, e1, 0.035, 0.03, 16, 8),
                ellipsoid("Patella", "obsidian", e1, e2, 0.04, 0.034, 16, 8),
                sphere("J1", "bronze", e1, (0.038, 0.038, 0.034), 12, 6),
                sphere("J2", "bronze", e2, (0.042, 0.042, 0.036), 12, 6),
                ellipsoid("Hand", "obsidian", hand_a, hand_b, 0.085, 0.065, 18, 9),
                ellipsoid("HandRidge", "bronze", hand_a + Vector((0, 0.01, 0.045)), hand_b + Vector((0, 0.0, 0.035)), 0.022, 0.012, 12, 6)]
        fixed = [hand_b + Vector((s * 0.035, -0.0, 0.0)), hand_b + Vector((s * 0.04, -0.07, 0.0)), hand_b + Vector((s * 0.0, -0.14, 0.0))]
        moving = [hand_b + Vector((s * -0.04, 0.0, 0.0)), hand_b + Vector((s * -0.06, -0.06, 0.01)), hand_b + Vector((s * -0.015, -0.13, 0.01))]
        claw.append(tube("Fixed", "obsidian", fixed, 0.028, [1.0, 0.75, 0.12]))
        claw.append(tube("Moving", "obsidian", moving, 0.025, [1.0, 0.75, 0.12]))
        claw.append(cone("FixedTip", "amber", fixed[2] + Vector((0, 0.012, 0)), fixed[2] + Vector((-s * 0.01, -0.02, 0)), 0.006, 8))
        claw.append(cone("MovingTip", "amber", moving[2] + Vector((0, 0.012, 0)), moving[2] + Vector((s * 0.01, -0.02, 0)), 0.006, 8))
        for t in range(4):  # serrated inner edges
            f = 0.25 + t * 0.15
            claw.append(cone("ToothF%d" % t, "amber", fixed[0].lerp(fixed[2], f) + Vector((-s * 0.012, 0, 0)),
                             fixed[0].lerp(fixed[2], f) + Vector((-s * 0.03, -0.005, 0)), 0.006, 6))
            claw.append(cone("ToothM%d" % t, "amber", moving[0].lerp(moving[2], f) + Vector((s * 0.012, 0, 0)),
                             moving[0].lerp(moving[2], f) + Vector((s * 0.028, -0.005, 0)), 0.006, 6))
        parts.append(join("Claw" + side, claw, tuple(sh)))

    # Tail: five swelling segments arching up and forward over the back, a bulb and a glowing sting.
    pts = [Vector(p) for p in [(0, 0.38, 0.25), (0, 0.55, 0.3), (0, 0.68, 0.41), (0, 0.73, 0.54), (0, 0.68, 0.64), (0, 0.57, 0.68)]]
    radii = [0.07, 0.066, 0.062, 0.058, 0.056]
    tail = []
    for k in range(5):
        a, b = pts[k], pts[k + 1]
        ext = (b - a).normalized() * 0.018
        tail.append(ellipsoid("Seg%d" % k, "obsidian", a - ext, b + ext, radii[k], radii[k] * 0.9, 14, 8))
        ring = torus("Ring%d" % k, "bronze", tuple(a), radii[k] * 0.92, 0.009, segments=10)
        orient(ring, b - a)
        tail.append(ring)
        mid, d = (a + b) / 2, (b - a).normalized()
        out = d.cross(Vector((1, 0, 0))).normalized()  # points away from the arch (back / up)
        if out.dot(Vector((0, 0.5, 1))) < 0:
            out = -out
        for side in (-1, 1):
            spot = mid + out * radii[k] * 0.7 + Vector((side * radii[k] * 0.45, 0, 0))
            tail.append(cone("Spine%d%d" % (k, side), "bronze", spot, spot + out * 0.03 - d * 0.012, 0.009, 6))
    bulb_end = Vector((0, 0.45, 0.65))
    tail.append(ellipsoid("Bulb", "amber", pts[5] - Vector((0, -0.02, 0.0)), bulb_end, 0.06, 0.055, 18, 9))
    tail.append(torus("BulbRing", "bronze", tuple(pts[5]), 0.05, 0.009, segments=10))
    orient(tail[-1], bulb_end - pts[5])
    sting = [bulb_end + Vector((0, 0.01, 0.0)), Vector((0, 0.39, 0.62)), Vector((0, 0.36, 0.56)), Vector((0, 0.37, 0.52))]
    tail.append(tube("Sting", "obsidian", sting, 0.028, [1.0, 0.7, 0.35, 0.15]))
    tail.append(cone("StingTip", "ember_glow", Vector((0, 0.368, 0.535)), Vector((0, 0.385, 0.49)), 0.0075, 10))
    parts.append(join("Tail", tail, tuple(pts[0])))

    # Legs: Leg0..2 on the left (front to back), Leg3..5 on the right.
    number = 0
    for s in (-1, 1):
        for i in range(3):
            yh = (-0.24, -0.06, 0.12)[i]
            dy = (-0.14, 0.0, 0.16)[i]
            hip = Vector((s * 0.16, yh, 0.2))
            knee = Vector((s * 0.37, yh + dy * 0.45, 0.36))
            ankle = Vector((s * 0.56, yh + dy * 0.9, 0.11))
            foot = Vector((s * 0.63, yh + dy * 1.1, 0.0))
            leg = [ellipsoid("Femur", "bronze", hip, knee, 0.026, 0.022, 12, 6),
                   ellipsoid("Tibia", "bronze", knee, ankle, 0.022, 0.019, 12, 6),
                   cylinder("Tarsus", "bronze", ankle, foot, 0.013, 0.006, 10),
                   sphere("Hip", "obsidian", hip, (0.03, 0.03, 0.028), 10, 5),
                   sphere("Knee", "obsidian", knee, (0.028, 0.028, 0.026), 10, 5),
                   sphere("Ankle", "obsidian", ankle, (0.02, 0.02, 0.018), 8, 4),
                   cone("Claw", "amber", foot + Vector((0, 0, 0.012)), foot + Vector((s * 0.025, dy * 0.1, 0.0)), 0.007, 6)]
            for t in range(2):  # bristly spurs
                p = knee.lerp(ankle, 0.3 + t * 0.35)
                leg.append(cone("Spur%d" % t, "obsidian", p, p + Vector((s * 0.015, 0.012, 0.025)), 0.006, 6))
            parts.append(join("Leg%d" % number, leg, tuple(hip)))
            number += 1
    ship("enemy_scorpion", parts)


# ----- Revolver -----

def build_pistol():
    axis_z = 0.092
    parts = [
        # Barrel, with a full-length rib, front sight, dark bore and ejector rod housing underneath.
        cylinder("Barrel", "iron", (0, -0.06, axis_z), (0, -0.2, axis_z), 0.0095, segments=24),
        cylinder("Muzzle", "iron", (0, -0.19, axis_z), (0, -0.201, axis_z), 0.0105, segments=24),
        cylinder("Bore", "black", (0, -0.2005, axis_z), (0, -0.2018, axis_z), 0.0055, segments=16),
        box("Rib", "iron", (0, -0.128, axis_z + 0.009), (0.006, 0.136, 0.006), 0.0015),
        box("FrontSight", "silver", (0, -0.19, axis_z + 0.016), (0.003, 0.012, 0.01), 0.001),
        cylinder("RodHousing", "iron", (0, -0.062, axis_z - 0.014), (0, -0.14, axis_z - 0.014), 0.0052, segments=14),
        sphere("RodTip", "silver", (0, -0.142, axis_z - 0.014), (0.0055, 0.004, 0.0055), 12, 6),
        # Frame: lower frame, top strap, recoil shield and the front of the frame holding the barrel.
        box("Frame", "iron", (0, -0.012, 0.07), (0.024, 0.11, 0.022), 0.003),
        box("TopStrap", "iron", (0, -0.02, 0.118), (0.016, 0.08, 0.008), 0.002),
        box("Shield", "iron", (0, 0.022, 0.094), (0.028, 0.012, 0.048), 0.003),
        box("FrameFront", "iron", (0, -0.062, 0.096), (0.02, 0.012, 0.04), 0.003),
        box("RearSight", "iron", (0, 0.02, 0.124), (0.01, 0.01, 0.005), 0.001),
        # Six-shot cylinder with bevelled ends, flutes, chamber mouths and a silver centre pin.
        cylinder("Drum", "iron", (0, -0.054, axis_z), (0, 0.014, axis_z), 0.021, segments=36),
        torus("DrumFront", "iron", (0, -0.054, axis_z), 0.019, 0.0028, rotation=(90, 0, 0), segments=36),
        torus("DrumBack", "iron", (0, 0.014, axis_z), 0.019, 0.0028, rotation=(90, 0, 0), segments=36),
        cylinder("Pin", "silver", (0, -0.058, axis_z), (0, -0.05, axis_z), 0.0035, segments=12),
        # Hammer with a chequered spur, trigger and guard.
        box("Hammer", "iron", (0, 0.031, 0.108), (0.007, 0.012, 0.026), 0.0015),
        box("Spur", "iron", (0, 0.04, 0.121), (0.009, 0.016, 0.005), 0.0015),
        torus("Guard", "iron", (0, -0.014, 0.05), 0.019, 0.0026, rotation=(0, 90, 0), segments=28),
        tube("Trigger", "brass", [(0, -0.006, 0.064), (0, -0.01, 0.052), (0, -0.017, 0.042)], 0.0032),
        # Cylinder release latch and screws.
        box("Latch", "silver", (-0.013, 0.03, 0.082), (0.004, 0.012, 0.006), 0.001),
        cylinder("ScrewA", "brass", (-0.0125, -0.03, 0.074), (-0.0135, -0.03, 0.074), 0.003, segments=10),
        cylinder("ScrewB", "brass", (-0.0125, 0.008, 0.07), (-0.0135, 0.008, 0.07), 0.003, segments=10),
    ]
    for part in parts:
        if part.name in ("Hammer", "Spur"):  # the hammer leans back
            part.rotation_euler = (math.radians(-20), 0, 0)
    for k in range(6):  # flutes and chamber mouths
        a = math.radians(30 + k * 60)
        c, s = math.cos(a), math.sin(a)
        parts.append(box("Flute%d" % k, "black", (c * 0.0205, -0.022, axis_z + s * 0.0205), (0.004, 0.04, 0.004), 0.0015))
        parts[-1].rotation_euler = (0, -a, 0)
        b = math.radians(k * 60)
        parts.append(cylinder("Chamber%d" % k, "black", (math.cos(b) * 0.012, -0.0545, axis_z + math.sin(b) * 0.012),
                              (math.cos(b) * 0.012, -0.0552, axis_z + math.sin(b) * 0.012), 0.0045, segments=12))
    # Grip: an iron grip frame with walnut panels, brass medallions and a silver lanyard ring.
    # The grip rakes back and ends in a rounded butt, like a service revolver's.
    outline = [(0.0, 0.064), (0.046, 0.068), (0.054, 0.05), (0.062, 0.02), (0.072, -0.015), (0.08, -0.042),
               (0.08, -0.056), (0.068, -0.064), (0.048, -0.064), (0.033, -0.052), (0.022, -0.026), (0.012, 0.0),
               (0.004, 0.03), (-0.002, 0.05)]
    cy = sum(y for y, _ in outline) / len(outline)
    cz = sum(z for _, z in outline) / len(outline)
    panel = [(cy + (y - cy) * 0.86, cz + (z - cz) * 0.86 - 0.002) for y, z in outline]
    slant = math.atan2(0.039, 0.124)

    def grip_y(z):  # the middle of the grip at height z
        return 0.029 + (0.064 - z) / 0.124 * 0.039

    parts.append(slab("GripFrame", "iron", outline, 0.018, 0.0, 0.0025))
    for side in (-1, 1):
        parts.append(slab("Panel%d" % side, "wood", panel, 0.008, side * 0.011, 0.0025))
        parts.append(cylinder("Medallion%d" % side, "brass", (side * 0.0145, grip_y(0.03), 0.03), (side * 0.0158, grip_y(0.03), 0.03), 0.0065, segments=16))
        parts.append(cylinder("GripScrew%d" % side, "silver", (side * 0.0145, grip_y(-0.02), -0.02), (side * 0.0156, grip_y(-0.02), -0.02), 0.0028, segments=10))
        for row in range(6):  # chequering grooves on the walnut, square to the grip
            z = -0.045 + row * 0.011
            if abs(z - 0.03) > 0.01:
                groove = box("Groove%d%d" % (side, row), "wood", (side * 0.0152, grip_y(z), z), (0.0012, 0.034, 0.0018), 0)
                groove.rotation_euler = (slant, 0, 0)
                parts.append(groove)
    parts.append(torus("Lanyard", "silver", (0, 0.07, -0.07), 0.007, 0.0018, rotation=(0, 90, 0), segments=20))
    export_parts = [join("Pistol", parts, (0, grip_y(0.0), 0.0))]
    ship("weapon_pistol", export_parts)


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_cobra, build_bat, build_scorpion, build_pistol):
        print("Building", build.__name__)
        build()
    print("Creatures exported")
