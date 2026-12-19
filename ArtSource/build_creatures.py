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
#   enemy_cobra    Body0 (coil), Body1..Body5 (neck), Head (hood and face)
#   enemy_bat      Body, WingL, WingR (pivots at the shoulders; flap about Y)
#   enemy_scorpion Body, ClawL/R, ThumbL/R, Tail, Leg0..Leg3 (left, front to back),
#                  Leg4..Leg7 (right, front to back)
#   weapon_pistol  Pistol (origin at the grip)
# "L" is the creature's own left, which is Blender -X (as on the mummy).

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector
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


from build_cobra import build_cobra
from build_scorpion import build_scorpion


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


# ----- Revolver -----

def build_pistol():
    axis_z = 0.092
    parts = [
        # Barrel, with a full-length rib, front sight, dark bore and ejector rod housing underneath.
        cylinder("Barrel", "iron", (0, -0.06, axis_z), (0, -0.2, axis_z), 0.0095, segments=24),
        cylinder("Muzzle", "iron", (0, -0.19, axis_z), (0, -0.201, axis_z), 0.0105, segments=24),
        cylinder("Bore", "black", (0, -0.2005, axis_z), (0, -0.2018, axis_z), 0.0055, segments=16),
        box("Rib", "iron", (0, -0.128, axis_z + 0.009), (0.006, 0.136, 0.006), 0.0015),
        box("RibRamp", "iron", (0, -0.184, 0.111), (0.006, 0.029, 0.015), 0.0015),
        box("FrontSight", "iron", (0, -0.186, 0.122), (0.004, 0.014, 0.012), 0.0005),
        box("Bead", "brass", (0, -0.1786, 0.1255), (0.0026, 0.001, 0.005), 0.00035),
        cylinder("RodHousing", "iron", (0, -0.062, axis_z - 0.014), (0, -0.14, axis_z - 0.014), 0.0052, segments=14),
        sphere("RodTip", "silver", (0, -0.142, axis_z - 0.014), (0.0055, 0.004, 0.0055), 12, 6),
        # Frame: lower frame, top strap, recoil shield and the front of the frame holding the barrel.
        box("Frame", "iron", (0, -0.012, 0.07), (0.024, 0.11, 0.022), 0.003),
        box("TopStrap", "iron", (0, -0.02, 0.118), (0.016, 0.08, 0.008), 0.002),
        box("Shield", "iron", (0, 0.022, 0.094), (0.028, 0.012, 0.048), 0.003),
        box("FrameFront", "iron", (0, -0.062, 0.096), (0.02, 0.012, 0.04), 0.003),
        box("RearLeft", "iron", (-.0055, .016, .1245), (.006, .009, .007), .0007),
        box("RearRight", "iron", (.0055, .016, .1245), (.006, .009, .007), .0007),
        box("RearMarkL", "silver", (-.0046,.0206,.126),(.0012,.0005,.0025)),
        box("RearMarkR", "silver", (.0046,.0206,.126),(.0012,.0005,.0025)),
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
        # One brass witness makes cylinder movement visible from the rear.
        if k == 2:
            parts.append(box("FluteMark", "brass", (c*.021, .006, axis_z+s*.021), (.002,.004,.002), .0005))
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
    def limits(z):
        # Intersect the actual inset walnut silhouette at each row. At
        # the butt the panel narrows well before the steel outline does.
        cuts = [y1+(z-z1)*(y2-y1)/(z2-z1)
                for (y1,z1),(y2,z2) in zip(panel,panel[1:]+panel[:1])
                if min(z1,z2) <= z < max(z1,z2)]
        return min(cuts), max(cuts)

    def grip_y(z):
        lo,hi = limits(z)
        return (lo+hi)*.5

    parts.append(slab("GripFrame", "iron", outline, 0.018, 0.0, 0.0025))
    for side in (-1, 1):
        parts.append(slab("Panel%d" % side, "wood", panel, 0.008, side * 0.011, 0.0025))
        parts.append(cylinder("Medallion%d" % side, "brass", (side * 0.0145, grip_y(0.03), 0.03), (side * 0.0158, grip_y(0.03), 0.03), 0.0065, segments=16))
        parts.append(cylinder("GripScrew%d" % side, "silver", (side * 0.0145, grip_y(-0.02), -0.02), (side * 0.0156, grip_y(-0.02), -0.02), 0.0028, segments=10))
        # Shallow knurled diamonds sit inside the bevel. Keep the chequering
        # clear of the medallion and grip screw even on the tapered end.
        for row in range(21):
            z = -.045 + row*.0045
            low, high = zip(*(limits(z+dz) for dz in (-.0025,0,.0025)))
            for column in range(-4,5):
                y = grip_y(z) + (column + (row%2)*.5)*.005
                if y < max(low)+.005 or y > min(high)-.005:
                    continue
                if any(math.hypot(z-h,y-grip_y(h)) < gap for h,gap in ((.03,.009),(-.02,.0055))):
                    continue
                diamond = box("Check", "wood", (side*.01497,y,z),(.00058,.0029,.0029))
                diamond.rotation_euler.x = math.pi/4
                parts.append(diamond)
    parts.append(torus("Lanyard", "silver", (0, 0.07, -0.07), 0.007, 0.0018, rotation=(0, 90, 0), segments=20))
    grip = Vector((0,.04913,0))
    cylinder_parts = [p for p in parts if p.name.startswith(("Drum","Flute","Chamber"))]
    hammer_parts = [p for p in parts if p.name.startswith(("Hammer","Spur"))]
    frame_parts = [p for p in parts if p not in cylinder_parts and p not in hammer_parts]
    # Export separate meshes with origins at their actual pivots relative
    # to the old grip origin. All three meshes are drawn in the inventory.
    export_parts = [join("Pistol",frame_parts,grip),
                    join("ChamberWheel",cylinder_parts,(0,-.020,axis_z)),
                    join("HammerArm",hammer_parts,(0,.029,.096))]
    for obj in export_parts:
        obj.location -= grip
    ship("weapon_pistol", export_parts)


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_cobra, build_bat, build_scorpion, build_pistol):
        print("Building", build.__name__)
        build()
    print("Creatures exported")
