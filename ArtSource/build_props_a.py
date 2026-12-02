# build_props_a.py
# Detailed replacements for the blocky puzzle props. Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_props_a.py
#
# Exports to Assets/Resources/Models:
#   prop_altar         Body
#   prop_basin         Bowl (basin + its chains), Water, Counterweight (origin at its centre 1.4, 0.4, 2.2)
#   prop_cistern       Body (rim, wall, plinth and sandstone ibis statue), Water
#   ibis_bird          Body, Neck (origin at neck base), LegL, LegR (origins at hips)
#   prop_feeding_bowl  Body, Grain
#   prop_ring          Body (papyrus-bundle post + bronze ring), Rope (coil + line to the ring)
#   prop_tablet        Body (round-topped stela on its foot)
#
# Conventions as build_models.py: metres, +Z up, floor at z = 0, the front faces Blender -Y,
# whole-prop origin at (0, 0, 0). Material names are swapped for the game's own materials.
# "L" is the creature's own left, which is Blender -X.

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import (box, cylinder, export, finish, join, lathe, material, mesh_object,  # noqa: E402,F401
                          prism, select_only, sphere, torus, tube)
from build_creatures import catmull_rom, frames, multi_material, report, resample, sheet  # noqa: E402

import build_models  # noqa: E402
build_models.COLOURS.setdefault("water", (0.15, 0.35, 0.45))
build_models.COLOURS.setdefault("mirror", (0.9, 0.9, 0.92))

random.seed(31)
TAU = 2 * math.pi


# ----- Helpers -----

def merge(name, objects, pivot=(0, 0, 0)):
    """join() that also works for a single object."""
    if len(objects) > 1:
        return join(name, objects, pivot)
    obj = objects[0]
    select_only([obj])
    obj.name = name
    obj.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def apply_mods(obj):
    select_only([obj])
    for mod in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def subsurf(obj, levels=1):
    mod = obj.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = levels
    mod.render_levels = levels
    apply_mods(obj)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def weather(obj, amount=0.004, scale=7.0, seed=0.0):
    """Pushes vertices in and out along their normals with smooth noise: worn, slightly uneven stone."""
    obj.data.update()
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
    for v in obj.data.vertices:
        n = noise.noise(v.co * scale + off) + 0.5 * noise.noise(v.co * scale * 3.1 + off)
        v.co += v.normal * (n * amount)
    obj.data.update()
    return obj


def rbox(name, mat, center, size, bevel=0.01, segs=2, smooth=True):
    """A box built at real size, so the bevel is the same width on every edge."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, calc_uvs=True)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=segs, affect="EDGES", clamp_overlap=True)
    obj = mesh_object(name, bm)
    obj.location = center
    return finish(obj, mat, smooth)


def rect_lathe(name, mat, hw, hd, profile, step=0.0, fn=None, cap_bottom=True, cap_top=True, center=(0, 0, 0)):
    """Like lathe() but around a rectangle: each (dx, z) profile point becomes a rectangular ring
    dx outside the hw x hd half-size rectangle. Mitred corners for free (plinths, cornices).
    With step > 0 the sides are subdivided and fn(s, z, corner_dist) can push points outward."""
    corners = [(hw, -hd), (hw, hd), (-hw, hd), (-hw, -hd)]
    dirs = [(1, -1), (1, 1), (-1, 1), (-1, -1)]
    samples = []  # (base point, offset direction, perimeter distance, distance to nearest corner)
    s = 0.0
    for i in range(4):
        a, b = Vector(corners[i]), Vector(corners[(i + 1) % 4])
        side = (b - a)
        length = side.length
        normal = Vector((side.y, -side.x)).normalized()
        samples.append((a, Vector(dirs[i]), s, 0.0))
        n = max(1, int(length / step)) if step > 0 else 1
        for k in range(1, n):
            t = k / n
            samples.append((a + side * t, normal, s + length * t, min(t, 1 - t) * length))
        s += length
    bm = bmesh.new()
    rings = []
    for dx, z in profile:
        ring = []
        for base, d, sp, cd in samples:
            extra = fn(sp, z, cd) if fn else 0.0
            p = base + d * (dx + extra)
            ring.append(bm.verts.new((p.x + center[0], p.y + center[1], z + center[2])))
        rings.append(ring)
    m = len(samples)
    for j in range(len(rings) - 1):
        for k in range(m):
            bm.faces.new((rings[j][k], rings[j][(k + 1) % m], rings[j + 1][(k + 1) % m], rings[j + 1][k]))
    if cap_bottom:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), mat)


def lathe_fn(name, mat, profile, segments=48, fn=None, location=(0, 0, 0), arc=(0.0, TAU), closed_loop=False):
    """lathe() with a per-vertex radial push fn(angle, r, z, index) (petals, flutes, lobes).
    arc limits the sweep; closed_loop joins the last profile point back to the first."""
    full = abs(arc[1] - arc[0] - TAU) < 1e-6
    count = segments if full else segments + 1
    bm = bmesh.new()
    rings = []
    for i in range(count):
        a = arc[0] + (arc[1] - arc[0]) * i / segments
        ring = []
        for j, (r, z) in enumerate(profile):
            rr = r + (fn(a, r, z, j) if fn and r > 1e-6 else 0.0)
            ring.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), z)))
        rings.append(ring)
    n = len(profile)
    spans = n if closed_loop else n - 1
    for i in range(segments):
        r0, r1 = rings[i], rings[(i + 1) % count]
        for j in range(spans):
            a, b, c, d = r0[j], r1[j], r1[(j + 1) % n], r0[(j + 1) % n]
            if len({a, b, c, d}) == 4:
                bm.faces.new((a, b, c, d))
    if not full and closed_loop:
        bm.faces.new(rings[0])
        bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    obj = mesh_object(name, bm)
    obj.location = location
    return finish(obj, mat)


def densify(profile, per=4):
    """Adds in-between points to a (r, z) profile so radial patterns have rows to work with."""
    out = []
    for i in range(len(profile) - 1):
        (r0, z0), (r1, z1) = profile[i], profile[i + 1]
        for k in range(per):
            t = k / per
            out.append((r0 + (r1 - r0) * t, z0 + (z1 - z0) * t))
    out.append(profile[-1])
    return out


def petal(a, t, count, phase=0.0, width=0.46):
    """Lotus petal relief: 0..1 height of a pointed petal at angle a and fraction t (0 base, 1 tip)."""
    if t <= 0.0 or t >= 1.0:
        return 0.0
    u = abs(((a * count / TAU) + phase) % 1.0 - 0.5)
    w = width * math.sin(math.pi * t ** 0.75) ** 0.6
    if u >= w:
        return 0.0
    body = math.sqrt(1 - (u / w) ** 2)
    rib = 0.35 * math.exp(-(u / 0.035) ** 2) * (1 - t)
    return max(0.0, body - rib)


def lotus(a, t, count, depth):
    """Two rows of petals: tall front petals and shorter ones peeping between them."""
    front = petal(a, t, count)
    back = 0.6 * petal(a, t / 0.72, count, 0.5, 0.42) if t < 0.72 else 0.0
    return depth * max(front, back)


def loft(name, mat, points, widths, heights, sides=12, up=(0, 0, 1), cap=True, mats=None, colour=None):
    """A smooth body through points with an elliptical cross-section (width, height) at each.
    Ends close to a point. colour(i, k) picks a material index into mats."""
    pts = [Vector(p) for p in points]
    fr = frames(pts, up)
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(pts):
        _, side, upv = fr[i]
        ring = []
        for k in range(sides):
            a = TAU * k / sides
            ring.append(bm.verts.new(p + side * (math.cos(a) * widths[i]) + upv * (math.sin(a) * heights[i])))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
            f.material_index = colour(i, k) if colour else 0
    if cap:
        for ring, centre, rev in ((rings[0], pts[0] - fr[0][0] * 0.0, True), (rings[-1], pts[-1], False)):
            mid = bm.verts.new(centre)
            for k in range(sides):
                tri = (ring[k], ring[(k + 1) % sides], mid)
                f = bm.faces.new(tri if not rev else tuple(reversed(tri)))
                f.material_index = colour(0 if rev else len(rings) - 2, k) if colour else 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if mats:
        return multi_material(name, bm, mats)
    return finish(mesh_object(name, bm), mat)


def chain(name, mat, start, end, a=0.03, r=0.009, straight=0.04, segs=12, sides=6, phase=0.0):
    """A real chain of interlocking oval links (each a swept stadium) from start to end."""
    start, end = Vector(start), Vector(end)
    axis = (end - start).normalized()
    length = (end - start).length
    pitch = straight + 2 * a - 2 * r
    count = max(1, int((length - (straight + 2 * a)) / pitch) + 1)
    turn = Vector((0, 0, 1)).rotation_difference(axis).to_matrix()
    half = segs // 2
    # Centre line of one link in its local XZ plane: (point, outward direction in the plane).
    path = []
    for k in range(half):
        ang = math.pi * k / (half - 1)
        radial = Vector((math.cos(ang), 0, math.sin(ang)))
        path.append((Vector((0, 0, straight / 2)) + radial * a, radial))
    for k in range(half):
        ang = math.pi + math.pi * k / (half - 1)
        radial = Vector((math.cos(ang), 0, math.sin(ang)))
        path.append((Vector((0, 0, -straight / 2)) + radial * a, radial))
    bm = bmesh.new()
    for i in range(count):
        spin = Matrix.Rotation(phase + (math.pi / 2) * (i % 2), 3, "Z")
        offset = straight / 2 + a + i * pitch
        rings = []
        for p, radial in path:
            ring = []
            for k in range(sides):
                b = TAU * k / sides
                local = p + radial * (math.cos(b) * r) + Vector((0, 1, 0)) * (math.sin(b) * r)
                local = spin @ local + Vector((0, 0, offset))
                ring.append(bm.verts.new(start + turn @ local))
            rings.append(ring)
        n = len(rings)
        for j in range(n):
            for k in range(sides):
                bm.faces.new((rings[j][k], rings[(j + 1) % n][k], rings[(j + 1) % n][(k + 1) % sides], rings[j][(k + 1) % sides]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    obj = finish(mesh_object(name, bm), mat)
    return obj


def rope(name, control, radius, spacing=0.02, sides=12, twist=None, per_span=30):
    """A three-strand laid rope along a smooth path through control points."""
    path = catmull_rom(control, per_span)
    pts, dist, total = resample(path, spacing)
    fr = frames(pts)
    w = twist if twist else TAU / (radius * 7.0)
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(pts):
        _, side, upv = fr[i]
        ring = []
        for k in range(sides):
            b = TAU * k / sides
            bump = abs(math.cos(1.5 * (b - w * dist[i])))
            rr = radius * (0.8 + 0.2 * bump ** 0.6)
            ring.append(bm.verts.new(p + side * (math.cos(b) * rr) + upv * (math.sin(b) * rr)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
    for ring, centre in ((rings[0], pts[0]), (rings[-1], pts[-1])):
        mid = bm.verts.new(centre)
        for k in range(sides):
            bm.faces.new((ring[k], ring[(k + 1) % sides], mid))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), "rope")


def beaded_ring(name, mat, radius, z, minor, count, segments=None, ring_count=8):
    """A ring of beads (bead-and-reel moulding) as one torus whose thickness pulses."""
    segments = segments or count * 4
    bm = bmesh.new()
    rows = []
    for i in range(segments):
        a = TAU * i / segments
        m = minor * (0.55 + 0.45 * abs(math.cos(a * count / 2)) ** 0.5)
        row = []
        for j in range(ring_count):
            b = TAU * j / ring_count
            rr = radius + m * math.cos(b)
            row.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), z + m * math.sin(b))))
        rows.append(row)
    for i in range(segments):
        for j in range(ring_count):
            bm.faces.new((rows[i][j], rows[(i + 1) % segments][j], rows[(i + 1) % segments][(j + 1) % ring_count], rows[i][(j + 1) % ring_count]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), mat)


def extrude_xz(name, mat, outline, y0, y1, bevel=0.0, segs=2):
    """A flat outline drawn in the X-Z plane, extruded from y0 to y1 (stela slab, border, relief)."""
    bm = bmesh.new()
    front = [bm.verts.new((x, y0, z)) for x, z in outline]
    face = bm.faces.new(front)
    made = bmesh.ops.extrude_face_region(bm, geom=[face])
    moved = [g for g in made["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=moved, vec=(0, y1 - y0, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=segs, affect="EDGES", clamp_overlap=True)
    return finish(mesh_object(name, bm), mat)


def band_xz(name, mat, inner, outer, y0, y1):
    """A closed band between two outlines with the same point count (raised borders)."""
    bm = bmesh.new()
    n = len(inner)
    layers = []
    for y in (y0, y1):
        layers.append(([bm.verts.new((x, y, z)) for x, z in inner], [bm.verts.new((x, y, z)) for x, z in outer]))
    for li in range(2):
        ins, outs = layers[li]
        for k in range(n):
            bm.faces.new((ins[k], ins[(k + 1) % n], outs[(k + 1) % n], outs[k]))
    for which in range(2):
        a, b = layers[0][which], layers[1][which]
        for k in range(n):
            bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), mat)


def boolean_cut(obj, cutter):
    mod = obj.modifiers.new("Cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.object = cutter
    mod.solver = "EXACT"
    apply_mods(obj)
    bpy.data.objects.remove(cutter, do_unlink=True)
    return obj


def place(objects, offset=(0, 0, 0), scale=1.0, rot_z=0.0):
    """Scales/turns/moves already-built parts as a group about the origin."""
    m = Matrix.Translation(Vector(offset)) @ Matrix.Rotation(rot_z, 4, "Z") @ Matrix.Scale(scale, 4)
    bpy.context.view_layer.update()
    for obj in objects:
        obj.matrix_world = m @ obj.matrix_world
    return objects


def ship(filename, objects):
    report(objects)
    export(filename, objects)


def ankh_relief(prefix, mat, x, y, z, size, depth=0.012):
    """A raised ankh on a face pointing -Y, centred at (x, z), its front at y - depth."""
    s = size
    loop = torus(prefix + "Loop", mat, (x, y - depth / 2, z + 0.28 * s), 0.09 * s, 0.028 * s, rotation=(90, 0, 0), scale=(1, 1.3, 0.35))
    arms = rbox(prefix + "Arms", mat, (x, y - depth / 2, z + 0.1 * s), (0.32 * s, depth, 0.06 * s), 0.004)
    stem = rbox(prefix + "Stem", mat, (x, y - depth / 2, z - 0.15 * s), (0.065 * s, depth, 0.44 * s), 0.004)
    return [loop, arms, stem]


# ----- 1. Relic altar -----

def build_altar():
    W, D = 1.3, 0.6  # half sizes of the block's main faces
    parts = []
    # Plinth, walls, horizontal torus roll and cavetto (gorge) cornice in one moulded profile.
    body_profile = [(0.045, 0.0), (0.045, 0.07), (0.035, 0.09), (0.02, 0.1), (0.012, 0.115), (0.0, 0.125),
                    (0.0, 0.8), (0.008, 0.805), (0.02, 0.815), (0.027, 0.83), (0.027, 0.845), (0.02, 0.86), (0.008, 0.868),
                    (0.0, 0.872), (0.0, 0.88)]
    body = rect_lathe("Block", "stone", W, D, body_profile)
    # Gorge cornice: flares out in a concave sweep, carved with vertical palm-leaf flutes.
    gorge = [(0.0, 0.88), (0.006, 0.882), (0.006, 0.892)]
    for k in range(1, 10):
        t = k / 9
        gorge.append((0.006 + 0.064 * t ** 2.2, 0.892 + 0.09 * math.sin(t * math.pi / 2)))
    gorge += [(0.072, 0.985), (0.072, 1.0), (0.0, 1.0)]

    def flutes(s, z, cd):
        if z < 0.895 or z > 0.98 or cd < 0.04:
            return 0.0
        t = (z - 0.892) / 0.09
        return -0.006 * (0.5 + 0.5 * math.cos(s * TAU / 0.1)) * math.sin(t * math.pi)

    cornice = rect_lathe("Cornice", "stone", W, D, gorge, step=0.025, fn=flutes, cap_bottom=False)
    parts += [body, cornice]

    # Recessed picture panel on the front: flat, 2.3 x 0.56, surface at y = -0.57, centred z 0.48.
    cutter = rbox("Cutter", "stone", (0, -0.65, 0.48), (2.3, 0.16, 0.56), 0)
    boolean_cut(body, cutter)
    # A slim carved frame moulding inside the recess edge.
    for nm, c, sz in (("FrameT", (0, -0.575, 0.751), (2.3, 0.012, 0.018)), ("FrameB", (0, -0.575, 0.209), (2.3, 0.012, 0.018)),
                      ("FrameL", (-1.141, -0.575, 0.48), (0.018, 0.012, 0.56)), ("FrameR", (1.141, -0.575, 0.48), (0.018, 0.012, 0.56))):
        parts.append(rbox(nm, "stone", c, sz, 0.004))

    # Vertical torus rolls on the four corners, bound with carved ties.
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * W, sy * D
            parts.append(cylinder("Roll%d%d" % (sx, sy), "stone", (cx, cy, 0.12), (cx, cy, 0.8), 0.03, segments=16))
            for i in range(5):
                z = 0.2 + i * 0.14
                parts.append(torus("Tie%d%d%d" % (sx, sy, i), "stone", (cx, cy, z), 0.03, 0.006, segments=12,
                                   rotation=(8 if i % 2 else -8, 0, 0)))

    # Top slab: basalt with a gold edge band and a gold inlay border; top surface exactly at z = 1.06.
    slab = rect_lathe("Slab", "basalt", 1.33, 0.63, [(0.0, 1.0), (0.012, 1.004), (0.016, 1.012), (0.016, 1.05),
                                                       (0.01, 1.058), (0.0, 1.06)])
    trim = rect_lathe("Trim", "gold", 1.33, 0.63, [(0.017, 1.018), (0.02, 1.022), (0.02, 1.042), (0.017, 1.046)],
                      cap_bottom=False, cap_top=False)
    parts += [slab, trim]
    for nm, c, sz in (("InlayF", (0, -0.56, 1.0601), (2.56, 0.02, 0.0004)), ("InlayB", (0, 0.56, 1.0601), (2.56, 0.02, 0.0004)),
                      ("InlayL", (-1.27, 0, 1.0601), (0.02, 1.14, 0.0004)), ("InlayR", (1.27, 0, 1.0601), (0.02, 1.14, 0.0004))):
        parts.append(rbox(nm, "gold", c, sz, 0))
    # Offering-table spout (hetep table) at the front centre, with its libation channel in gold.
    spout = extrude_xz("Spout", "basalt", [(-0.13, 1.0), (0.13, 1.0), (0.13, 1.06), (-0.13, 1.06)], -0.7, -0.6, 0.008, 2)
    parts.append(spout)
    for x in (-0.035, 0.035):  # the libation channel's raised gold lips
        parts.append(rbox("Lip%d" % (x > 0), "gold", (x, -0.66, 1.0602), (0.012, 0.09, 0.0006), 0))
    # Gold studs along the frieze below the cornice.
    for i in range(13):
        x = -1.2 + i * 0.2
        parts.append(sphere("StudF%d" % i, "gold", (x, -D - 0.024, 0.835), (0.012, 0.008, 0.012), 10, 6))
        parts.append(sphere("StudB%d" % i, "gold", (x, D + 0.024, 0.835), (0.012, 0.008, 0.012), 10, 6))

    # Side and back faces: raised palace-façade panels and ankhs in low relief.
    for sx in (-1, 1):
        parts.append(rbox("SidePanel%d" % sx, "stone", (sx * (W + 0.005), 0, 0.46), (0.012, 0.9, 0.56), 0.004))
        parts.append(rbox("SideInner%d" % sx, "sandstone", (sx * (W + 0.01), 0, 0.46), (0.006, 0.78, 0.46), 0.002))
        for k, y in enumerate((-0.2, 0.2)):
            loop = ankh_relief("SAnkh%d%d" % (sx, k), "gold", 0, 0, 0, 0.75, 0.01)
            place(loop, (0, 0, 0))
            m = Matrix.Translation((sx * (W + 0.018), y, 0.47)) @ Matrix.Rotation(sx * math.pi / 2, 4, "Z")
            bpy.context.view_layer.update()
            for o in loop:
                o.matrix_world = m @ o.matrix_world
            parts += loop
    for i in range(7):  # serekh niches on the back face
        x = -0.9 + i * 0.3
        parts.append(rbox("Niche%d" % i, "stone", (x, D + 0.006, 0.46), (0.12, 0.012, 0.6), 0.003))
        parts.append(rbox("NicheIn%d" % i, "stone", (x, D + 0.012, 0.46), (0.05, 0.012, 0.54), 0.002))

    weather(body, 0.0025, 9, 1)
    weather(cornice, 0.0015, 11, 2)
    ship("prop_altar", [merge("Body", parts)])


# ----- 2. Hanging bronze basin -----

def build_basin():
    outer = densify([(0.0, 1.235), (0.12, 1.237), (0.3, 1.25), (0.46, 1.275), (0.58, 1.31), (0.67, 1.36), (0.72, 1.41), (0.745, 1.46)], 2)
    lip = [(0.752, 1.475), (0.772, 1.482), (0.782, 1.492), (0.782, 1.502), (0.772, 1.51), (0.735, 1.512),
           (0.72, 1.5), (0.705, 1.46), (0.66, 1.39), (0.58, 1.33), (0.45, 1.29), (0.28, 1.268), (0.0, 1.262)]
    profile = outer + lip
    n_outer = len(outer)

    def deco(a, r, z, j):
        if j >= n_outer:
            return 0.0
        t = r / 0.73  # petals radiate from the base boss out to the shoulder
        return lotus(a, (t - 0.12) / 0.86, 16, 0.022)

    bowl = lathe_fn("Basin", "bronze", profile, 112, deco)
    parts = [bowl,
             lathe("Boss", "bronze_bright", [(0, 1.2), (0.03, 1.203), (0.06, 1.218), (0.075, 1.237), (0.0, 1.237)], 24),
             beaded_ring("Beads", "bronze_bright", 0.748, 1.468, 0.009, 48, ring_count=6),
             torus("Shoulder", "bronze_bright", (0, 0, 1.41), 0.722, 0.006, segments=64)]
    hang_z = 2.65
    for i in range(3):
        a = math.radians(90 + i * 120)
        lug_p = Vector((0.73 * math.cos(a), 0.73 * math.sin(a), 1.545))
        lug = torus("Lug%d" % i, "bronze", tuple(lug_p), 0.03, 0.009, segments=16)
        lug.rotation_mode = "QUATERNION"
        lug.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(Vector((-math.sin(a), math.cos(a), 0)))
        plate = rbox("LugPlate%d" % i, "bronze_bright", (0.75 * math.cos(a), 0.75 * math.sin(a), 1.508), (0.06, 0.06, 0.012), 0.004)
        plate.rotation_euler = (0, 0, a)
        parts += [lug, plate]
        top = Vector((0.07 * math.cos(a), 0.07 * math.sin(a), hang_z - 0.02))
        parts.append(chain("Hang%d" % i, "bronze", lug_p + (top - lug_p).normalized() * 0.03, top, 0.022, 0.0065, 0.03, 8, 6, a))
    parts.append(torus("Spreader", "bronze_bright", (0, 0, hang_z), 0.075, 0.012, segments=24))
    parts.append(torus("TopRing", "bronze", (0, 0, hang_z + 0.06), 0.035, 0.01, rotation=(90, 0, 0), segments=16))
    parts.append(chain("MainChain", "bronze", (0, 0, hang_z + 0.075), (0, 0, 5.55), 0.03, 0.009, 0.04, 8, 6))
    bowl_obj = merge("Bowl", parts, (0, 0, 0))

    water = lathe("Water", "water", [(0, 1.468), (0.73, 1.468), (0.73, 1.478), (0, 1.478)], 64)
    water_obj = merge("Water", [water], (0, 0, 0))

    # Counterweight: dark carved stone with moulded bands, a cartouche and a bronze cap and lifting ring.
    c = Vector((1.4, 0.4, 2.2))
    w = [rbox("Stone", "basalt", tuple(c), (0.56, 0.56, 0.7), 0.035, 3)]
    for z in (-0.29, 0.29):
        w.append(rbox("Band%d" % (z > 0), "basalt", tuple(c + Vector((0, 0, z))), (0.6, 0.6, 0.06), 0.015, 2))
    w.append(rbox("Cartouche", "basalt", tuple(c + Vector((0, -0.285, 0.0))), (0.2, 0.02, 0.36), 0.008))
    w.append(torus("CartRing", "gold", tuple(c + Vector((0, -0.296, 0.0))), 0.115, 0.008, rotation=(90, 0, 0), scale=(0.85, 1.55, 1)))
    w += ankh_relief("CwAnkh", "gold", c.x, c.y - 0.295, c.z + 0.01, 0.55, 0.008)
    w.append(rbox("Cap", "bronze", tuple(c + Vector((0, 0, 0.36))), (0.42, 0.42, 0.03), 0.008))
    for sx in (-1, 1):
        for sy in (-1, 1):
            w.append(sphere("Rivet%d%d" % (sx, sy), "bronze_bright", tuple(c + Vector((sx * 0.17, sy * 0.17, 0.378))), (0.015, 0.015, 0.01), 10, 6))
    w.append(cylinder("Eye", "bronze", tuple(c + Vector((0, 0, 0.37))), tuple(c + Vector((0, 0, 0.42))), 0.03))
    w.append(torus("LiftRing", "bronze", tuple(c + Vector((0, 0, 0.47))), 0.055, 0.013, rotation=(90, 0, 0), segments=24))
    w.append(chain("WeightChain", "bronze", tuple(c + Vector((0, 0, 0.52))), (c.x, c.y, 5.55), 0.026, 0.008, 0.035, 8, 6, 0.5))
    weather(w[0], 0.003, 8, 3)
    weight_obj = merge("Counterweight", w, tuple(c))
    ship("prop_basin", [bowl_obj, water_obj, weight_obj])


# ----- 3. Cistern with ibis statue -----

def annulus_block(name, mat, r0, r1, a0, a1, z0, z1, segs=6):
    profile = [(r0, z0), (r1, z0), (r1, z1), (r0, z1)]
    bm = bmesh.new()
    rings = []
    for i in range(segs + 1):
        a = a0 + (a1 - a0) * i / segs
        rings.append([bm.verts.new((r * math.cos(a), r * math.sin(a), z)) for r, z in profile])
    for i in range(segs):
        for j in range(4):
            bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][(j + 1) % 4], rings[i][(j + 1) % 4]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.018, segments=2, affect="EDGES", clamp_overlap=True)
    obj = finish(mesh_object(name, bm), mat)
    return obj


def plinth(prefix, mat, cx, cy, hw, hd, height):
    """Egyptian pedestal: stepped base, plain shaft, torus roll and gorge cornice."""
    h = height
    prof = [(0.05, 0.0), (0.05, 0.08), (0.03, 0.1), (0.015, 0.12), (0.0, 0.135), (0.0, h - 0.24),
            (0.012, h - 0.232), (0.02, h - 0.215), (0.012, h - 0.198), (0.0, h - 0.19)]
    for k in range(1, 8):
        t = k / 7
        prof.append((0.06 * (1 - math.cos(t * math.pi / 2)), h - 0.19 + 0.15 * math.sin(t * math.pi / 2) ** 0.8))
    prof += [(0.065, h - 0.03), (0.065, h), (0.0, h)]
    body = rect_lathe(prefix + "Plinth", mat, hw, hd, prof, center=(cx, cy, 0))
    weather(body, 0.003, 8, 5)
    parts = [body]
    # A recessed panel on the front with a raised moon disc and crescent (Thoth's emblem).
    parts.append(rbox(prefix + "PanelL", mat, (cx - hw + 0.06, cy - hd - 0.008, h * 0.5), (0.03, 0.016, h - 0.5), 0.004))
    parts.append(rbox(prefix + "PanelR", mat, (cx + hw - 0.06, cy - hd - 0.008, h * 0.5), (0.03, 0.016, h - 0.5), 0.004))
    parts.append(rbox(prefix + "PanelT", mat, (cx, cy - hd - 0.008, h - 0.27), (2 * hw - 0.09, 0.016, 0.03), 0.004))
    parts.append(rbox(prefix + "PanelB", mat, (cx, cy - hd - 0.008, 0.23), (2 * hw - 0.09, 0.016, 0.03), 0.004))
    disc = cylinder(prefix + "Moon", "gold", (cx, cy - hd + 0.002, h * 0.6), (cx, cy - hd - 0.016, h * 0.6), 0.11, segments=32)
    crescent = torus(prefix + "Crescent", "gold", (cx, cy - hd - 0.006, h * 0.6 - 0.03), 0.15, 0.014, rotation=(90, 0, 0), segments=32)
    parts += [disc, crescent]
    return parts


def build_cistern():
    parts = []
    count = 14
    for i in range(count):
        a0 = TAU * i / count + 0.004
        a1 = TAU * (i + 1) / count - 0.004
        top = 0.42 + random.uniform(-0.008, 0.004)
        blk = annulus_block("Blk%d" % i, "stone", 1.2, 1.45, a0, a1, 0.0, top, 6)
        weather(blk, 0.006, 6, i)
        parts.append(blk)
    # Moulded coping: torus roll on the outer edge with a fillet and a rounded inner lip.
    cop = [(1.2, 0.41), (1.44, 0.41), (1.47, 0.42), (1.49, 0.44), (1.5, 0.465), (1.49, 0.49), (1.47, 0.505),
           (1.45, 0.51), (1.44, 0.53), (1.43, 0.56), (1.4, 0.57), (1.25, 0.57), (1.22, 0.565), (1.205, 0.55), (1.2, 0.53)]
    coping = lathe_fn("Coping", "sandstone", cop, 112, closed_loop=True)
    weather(coping, 0.004, 5, 9)
    parts.append(coping)
    # Masonry lining inside, going down below the floor, with a floor at its bottom.
    lining = lathe_fn("Lining", "stone", [(1.14, -0.3), (1.21, -0.3), (1.21, 0.41), (1.14, 0.41)], 64, closed_loop=True)
    parts.append(lining)
    parts.append(cylinder("Floor", "stone", (0, 0, -0.32), (0, 0, -0.28), 1.16, segments=48))
    # Bronze dovetail clamps tying the rim blocks together.
    for i in range(count):
        a = TAU * i / count
        clamp = rbox("Clamp%d" % i, "bronze", (1.33 * math.cos(a), 1.33 * math.sin(a), 0.405), (0.03, 0.09, 0.02), 0.005)
        clamp.rotation_euler = (0, 0, a)
        parts.append(clamp)

    # Plinth at the back carrying a carved sandstone sacred ibis.
    parts += plinth("C", "stone", 0, 1.3, 0.5, 0.3, 1.2)
    statue = ibis_parts(statue=True)
    flat = [o for group in statue.values() for o in group]
    flat.append(rbox("StatueBase", "sandstone", (0, 0.04, 0.03), (0.34, 0.6, 0.06), 0.01))
    flat.append(lathe_fn("Support", "sandstone", [(0, 0.06), (0.06, 0.06), (0.045, 0.2), (0.05, 0.3), (0.0, 0.3)], 16, location=(0, 0.1, 0)))
    place(flat, (0, 1.3, 1.2), 1.1)
    parts += flat
    body = merge("Body", parts)
    water = merge("Water", [lathe("Water", "water", [(0, 0.495), (1.205, 0.495), (1.205, 0.5), (0, 0.5)], 96)])
    ship("prop_cistern", [body, water])


# ----- 4. African sacred ibis -----

def ibis_parts(statue=False):
    """Returns {"Body": [...], "Neck": [...], "LegL": [...], "LegR": [...]} for a standing ibis
    about 0.75 m tall facing -Y. statue=True makes a carved sandstone version (sturdier legs)."""
    white = "sandstone" if statue else "white"
    black = "sandstone" if statue else "black"
    eye = "sandstone" if statue else "obsidian"
    leg_scale = 1.8 if statue else 1.0
    out = {"Body": [], "Neck": [], "LegL": [], "LegR": []}

    # Body: a lofted teardrop, deepest at the breast, tapering to the tail; subdivided smooth.
    spine = [(0, -0.205, 0.468), (0, -0.18, 0.47), (0, -0.13, 0.462), (0, -0.05, 0.452), (0, 0.04, 0.445),
             (0, 0.13, 0.432), (0, 0.21, 0.418), (0, 0.28, 0.405), (0, 0.33, 0.398)]
    widths = [0.012, 0.055, 0.092, 0.112, 0.112, 0.095, 0.065, 0.034, 0.01]
    heights = [0.012, 0.06, 0.092, 0.105, 0.1, 0.082, 0.056, 0.026, 0.008]
    body = loft("BodyCore", white, spine, widths, heights, 16)
    for v in body.data.vertices:  # a fuller breast and belly, a flatter back
        if v.co.z < 0.45:
            v.co.z -= (0.45 - v.co.z) * 0.25 * max(0.0, 1 - abs(v.co.y + 0.03) / 0.25)
    subsurf(body, 1 if statue else 2)
    out["Body"].append(body)

    # Folded wings lying along the flanks; the primaries' ends are black.
    for sx in (-1, 1):
        path = [(sx * 0.078, -0.12, 0.492), (sx * 0.097, -0.02, 0.483), (sx * 0.09, 0.1, 0.466),
                (sx * 0.07, 0.2, 0.446), (sx * 0.042, 0.29, 0.424), (sx * 0.024, 0.35, 0.41)]
        lat = [0.012, 0.02, 0.021, 0.018, 0.011, 0.004]
        tall = [0.045, 0.085, 0.082, 0.062, 0.036, 0.01]

        def wing_colour(i, k):
            return 1 if i >= 3 else 0

        wing = loft("Wing%d" % sx, white, path, lat, tall, 12, up=(0, 0, 1), mats=[white, black], colour=wing_colour)
        subsurf(wing, 1)
        out["Body"].append(wing)
        for f in range(4):  # loose primary feathers fanned slightly
            y0 = 0.17 + f * 0.012
            fp = [(sx * (0.085 - f * 0.006), y0, 0.452 - f * 0.006), (sx * (0.06 - f * 0.006), y0 + 0.1, 0.43 - f * 0.007),
                  (sx * (0.035 - f * 0.004), y0 + 0.19 + f * 0.008, 0.405 - f * 0.008)]
            feather = loft("Prim%d%d" % (sx, f), black, fp, [0.004, 0.0035, 0.001], [0.018, 0.014, 0.002], 6)
            out["Body"].append(feather)

    # Lacy black plumes (elongated tertials) draping over the tail.
    plumes = 5 if statue else 9
    for p in range(plumes):
        c = (p - (plumes - 1) / 2) / ((plumes - 1) / 2)  # -1 .. 1 across the back
        x0 = c * 0.06
        spread = c * 0.05
        lift = (1 - abs(c)) * 0.012
        ctrl = [(x0 * 0.8, 0.06 + abs(c) * 0.03, 0.505 + lift - abs(c) * 0.012), (x0 + spread * 0.3, 0.18, 0.5 + lift - abs(c) * 0.02),
                (x0 + spread * 0.7, 0.29, 0.468 + lift - abs(c) * 0.03), (x0 + spread, 0.36, 0.415 - abs(c) * 0.03),
                (x0 + spread * 1.15, 0.395 + random.uniform(-0.01, 0.01), 0.345 - abs(c) * 0.03 + random.uniform(-0.012, 0.012))]
        pts, _, _ = resample(catmull_rom(ctrl, 16), 0.014 if not statue else 0.025)
        fr = frames(pts, (0, 0, 1))
        cols = 7 if not statue else 3
        grid = []
        for i, pt in enumerate(pts):
            t = i / (len(pts) - 1)
            half = (0.008 + 0.026 * math.sin(math.pi * min(1, t * 1.15)) ** 0.7) * (1 - 0.35 * t)
            row = []
            for j in range(cols):
                u = j / (cols - 1) * 2 - 1
                lacy = (i + j) % 2 == 0 and abs(u) > 0.5 and t > 0.25 and not statue
                fray = 1 + (random.uniform(0.1, 0.6) if lacy else 0)
                droop = -0.016 * u * u - (0.01 * t if lacy else 0)  # barbs droop and hang free at the edges
                row.append(pt + fr[i][1] * (u * half * fray) + fr[i][2] * droop)
            grid.append(row)
        thick = 0.006 if statue else 0.002
        plume = sheet("Plume%d" % p, [black], grid, lambda i, j: thick, lambda i, j: 0, lambda i, j: 0)
        out["Body"].append(plume)
    # Short white tail under the plumes.
    tail = loft("Tail", white, [(0, 0.26, 0.42), (0, 0.33, 0.405), (0, 0.38, 0.39)], [0.04, 0.035, 0.008], [0.015, 0.012, 0.004], 10)
    subsurf(tail, 1)
    out["Body"].append(tail)

    # Neck and bare head in one smooth loft, then the long down-curved bill.
    neck_pts = [(0, -0.13, 0.47), (0, -0.18, 0.505), (0, -0.2, 0.56), (0, -0.197, 0.62), (0, -0.188, 0.67),
                (0, -0.195, 0.705), (0, -0.207, 0.728), (0, -0.226, 0.737), (0, -0.248, 0.734), (0, -0.262, 0.727)]
    neck_w = [0.042, 0.03, 0.021, 0.018, 0.0175, 0.019, 0.021, 0.022, 0.017, 0.011]
    neck_h = [0.045, 0.03, 0.021, 0.018, 0.0175, 0.02, 0.025, 0.026, 0.019, 0.012]
    if statue:
        neck_w = [w * 1.15 for w in neck_w]
        neck_h = [h * 1.15 for h in neck_h]

    def neck_colour(i, k):
        return 0 if i == 0 else 1

    neck = loft("NeckHead", white, neck_pts, neck_w, neck_h, 12, up=(0, -1, 0), mats=[white, black], colour=neck_colour)
    subsurf(neck, 1 if statue else 2)
    bill_pts = [(0, -0.255, 0.729), (0, -0.3, 0.721), (0, -0.345, 0.697), (0, -0.385, 0.655), (0, -0.41, 0.6), (0, -0.42, 0.552)]
    bill = loft("Bill", black, bill_pts, [0.0085, 0.0072, 0.0062, 0.0052, 0.0038, 0.0012],
                [0.012, 0.0095, 0.008, 0.0065, 0.0048, 0.0014], 10, up=(0, 0, 1))
    subsurf(bill, 1)
    out["Neck"] += [neck, bill]
    for sx in (-1, 1):
        out["Neck"].append(sphere("Eye%d" % sx, eye, (sx * 0.0175, -0.231, 0.743), (0.005, 0.0055, 0.0055), 12, 8))
        if not statue:
            out["Neck"].append(sphere("Glint%d" % sx, "white", (sx * 0.0208, -0.2335, 0.7445), (0.0012, 0.0012, 0.0012), 6, 4))

    # Legs: feathered thigh, bare tibia, backward-bending ankle joint, tarsus, four toes.
    for side, sx in (("L", -1), ("R", 1)):
        x = sx * 0.048
        leg = [sphere("Thigh" + side, white, (x, 0.035, 0.37), (0.032, 0.045, 0.045), 16, 10)]
        r = 0.0075 * leg_scale
        knee = (x, 0.078, 0.2)
        foot = (sx * 0.052, 0.018, 0.016)
        leg.append(tube("Tibia" + side, black, [(x, 0.04, 0.36), (x, 0.06, 0.28), knee], r, [1.15, 1.0, 0.95]))
        leg.append(sphere("Ankle" + side, black, knee, (r * 1.4, r * 1.5, r * 1.6), 10, 6))
        leg.append(tube("Tarsus" + side, black, [knee, (sx * 0.05, 0.05, 0.11), foot], r * 0.95, [1.0, 0.95, 1.0]))
        leg.append(sphere("Heel" + side, black, foot, (r * 1.2, r * 1.3, r * 1.0), 10, 6))
        for k, ang in enumerate((-28, 0, 28)):
            a = math.radians(ang)
            d = Vector((math.sin(a) * sx * -1, -math.cos(a), 0))
            length = 0.085 if ang == 0 else 0.072
            f0 = Vector(foot)
            toe = [f0, f0 + d * (length * 0.35) + Vector((0, 0, -0.004)), f0 + d * (length * 0.75) + Vector((0, 0, -0.008)),
                   f0 + d * length + Vector((0, 0, -0.012))]
            leg.append(tube("Toe%s%d" % (side, k), black, [tuple(p) for p in toe], r * 0.55 * (1.3 if statue else 1), [1.0, 0.9, 0.7, 0.4]))
        leg.append(tube("Hallux" + side, black, [foot, (sx * 0.052, 0.04, 0.008), (sx * 0.052, 0.052, 0.004)], r * 0.45, [1.0, 0.8, 0.5]))
        out["Leg" + side] = leg
    return out


def build_ibis():
    parts = ibis_parts()
    body = merge("Body", parts["Body"], (0, 0, 0))
    neck = merge("Neck", parts["Neck"], (0, -0.15, 0.48))
    leg_l = merge("LegL", parts["LegL"], (-0.048, 0.035, 0.38))
    leg_r = merge("LegR", parts["LegR"], (0.048, 0.035, 0.38))
    ship("ibis_bird", [body, neck, leg_l, leg_r])


# ----- 5. Feeding bowl -----

def build_feeding_bowl():
    outer = densify([(0.0, 0.0), (0.16, 0.0), (0.18, 0.012), (0.2, 0.03), (0.26, 0.07), (0.31, 0.13), (0.335, 0.19)], 3)
    n_outer = len(outer)
    rest = [(0.345, 0.205), (0.352, 0.22), (0.35, 0.235), (0.338, 0.244), (0.31, 0.244), (0.3, 0.232),
            (0.29, 0.19), (0.25, 0.12), (0.18, 0.08), (0.0, 0.07)]

    def deco(a, r, z, j):
        if j >= n_outer or z < 0.035:
            return 0.0
        return lotus(a, (z - 0.035) / 0.16, 12, 0.016)

    bowl = lathe_fn("Bowl", "stone", outer + rest, 112, deco)
    weather(bowl, 0.0008, 14, 4)
    parts = [bowl,
             torus("FootRing", "stone", (0, 0, 0.012), 0.168, 0.012, segments=48),
             torus("LipRoll", "stone", (0, 0, 0.2), 0.343, 0.008, segments=64)]
    body = merge("Body", parts)

    # Grain: a heaped mound with a lumpy surface plus loose kernels on top and around the rim.
    def lumps(a, r, z, j):
        return 0.006 * noise.noise(Vector((math.cos(a) * 9, math.sin(a) * 9, z * 20)))

    surface = [(0.285, 0.212), (0.25, 0.24), (0.19, 0.265), (0.12, 0.283), (0.06, 0.293), (0.0, 0.296)]
    heap = lathe_fn("Heap", "grain", [(0.0, 0.075), (0.17, 0.083), (0.235, 0.12), (0.275, 0.18)] + surface, 40, lumps)

    def heap_z(r):
        for (r0, z0), (r1, z1) in zip(surface, surface[1:]):
            if r1 <= r <= r0:
                return z1 + (z0 - z1) * (r - r1) / (r0 - r1)
        return surface[0][1]

    for v in heap.data.vertices:
        v.co.z += 0.004 * noise.noise(v.co * 40)
    grain = [heap]
    for i in range(70):
        a = random.uniform(0, TAU)
        rr = math.sqrt(random.random()) * 0.26
        z = heap_z(rr) + 0.002
        k = sphere("Kernel%d" % i, "grain", (rr * math.cos(a), rr * math.sin(a), z), (0.0055, 0.009, 0.0045), 6, 4)
        k.rotation_euler = (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, TAU))
        grain.append(k)
    ship("prop_feeding_bowl", [body, merge("Grain", grain)])


# ----- 6. Mooring post with ring and rope -----

def build_ring():
    def stems(a, r, z, j):
        # Eight papyrus stems bundled together (rounded lobes), with small stems in the gaps up top.
        lobe = abs(math.cos(a * 4))
        cap = 1.0 if z > 1.32 else 0.0
        small = 0.018 * cap * max(0.0, abs(math.sin(a * 4)) - 0.6) / 0.4
        return r * 0.12 * (lobe ** 0.5 - 1) + small

    prof = densify([(0.15, 0.16), (0.16, 0.24), (0.165, 0.32), (0.162, 0.9), (0.155, 1.2), (0.148, 1.25)], 3)
    prof += [(0.15, 1.31), (0.17, 1.34), (0.2, 1.38), (0.215, 1.43), (0.21, 1.47), (0.19, 1.5), (0.16, 1.52), (0.0, 1.52)]
    prof = [(0.0, 0.16)] + prof
    shaft = lathe_fn("Shaft", "sandstone", prof, 96, stems)
    weather(shaft, 0.003, 7, 6)
    parts = [shaft,
             lathe("Base", "stone", [(0, 0), (0.26, 0), (0.27, 0.02), (0.27, 0.1), (0.25, 0.135), (0.2, 0.16), (0.0, 0.16)], 48),
             rbox("Abacus", "stone", (0, 0, 1.56), (0.36, 0.36, 0.08), 0.012)]
    for k in range(5):  # binding bands below the capital
        parts.append(torus("Band%d" % k, "sandstone" if k % 2 else "stone", (0, 0, 1.25 + k * 0.016), 0.155, 0.007, segments=48))
    weather(parts[1], 0.003, 6, 7)
    # Bronze boss with rivets on the abacus front, a staple, and the heavy ring hanging from it.
    parts.append(rbox("BossPlate", "bronze", (0, -0.186, 1.56), (0.16, 0.014, 0.075), 0.005))
    for sx in (-1, 1):
        parts.append(sphere("Rivet%d" % sx, "bronze_bright", (sx * 0.06, -0.195, 1.56), (0.011, 0.007, 0.011), 10, 6))
    parts.append(torus("Staple", "bronze", (0, -0.215, 1.588), 0.028, 0.009, rotation=(0, 90, 0), segments=20, scale=(1, 1.1, 1)))
    ring_c = (0, -0.25, 1.38)
    parts.append(torus("Ring", "bronze", ring_c, 0.2, 0.026, rotation=(90, 0, 0), segments=64))
    parts.append(torus("RingBand", "bronze_bright", (0, -0.25, 1.38 + 0.2), 0.03, 0.006, rotation=(0, 90, 0), segments=16))
    ship_body = merge("Body", parts)

    # Rope: a coil on the floor at (0, -0.5, 0), with its end rising and lashed round the ring's bottom.
    coil = []
    turns = 3.4
    steps = 120
    for i in range(steps + 1):
        t = i / steps
        a = t * turns * TAU
        layer = t * turns
        rr = 0.2 - 0.045 * (layer % 1.0 > 0.5 and 0 or 0) - 0.01 * math.floor(layer)
        z = 0.02 + 0.034 * (layer / turns) * 2.2
        coil.append((rr * math.cos(a), -0.5 + rr * math.sin(a), z))
    last = Vector(coil[-1])
    ring_bottom = Vector((0, -0.25, 1.38 - 0.2))
    rise = [tuple(last + Vector((0.03, -0.03, 0.08))), (0.05, -0.38, 0.5), (0.02, -0.3, 0.95), tuple(ring_bottom + Vector((0, -0.01, -0.06)))]
    # Lashing: a few wraps round the ring's wire, then the tail end hanging down.
    lash = []
    for k in range(13):
        b = k / 12 * 2.5 * TAU
        x = -0.04 + 0.08 * k / 12
        lash.append((x, -0.25 + 0.034 * math.sin(b), 1.18 + 0.034 * math.cos(b)))
    tail = [(0.05, -0.27, 1.14), (0.06, -0.28, 1.05), (0.07, -0.27, 0.98)]
    rope_obj = rope("RopeLine", coil + rise + lash + tail, 0.018, 0.018, 10)
    ship("prop_ring", [ship_body, merge("Rope", [rope_obj])])


# ----- 7. Inscribed stela -----

def stela_outline(d, z0=0.2, half=1.0, shoulder=1.6, apex=2.0, arc_pts=28):
    """Round-topped stela outline inset by d (X-Z plane), counter-clockwise seen from the front."""
    zc = (apex ** 2 - shoulder ** 2 - half ** 2) / (2 * (apex - shoulder)) if False else None
    # Circle through (+-half, shoulder) and (0, apex).
    zc = ((apex ** 2) - (shoulder ** 2) - half ** 2) / (2 * (apex - shoulder))
    R = apex - zc
    rr = R - d
    hx = half - d
    zs = zc + math.sqrt(max(0.0, rr * rr - hx * hx))
    a0 = math.atan2(zs - zc, hx)
    pts = [(-hx, z0 + d), (hx, z0 + d)]
    for k in range(arc_pts + 1):
        a = a0 + (math.pi - 2 * a0) * k / arc_pts
        pts.append((rr * math.cos(a), zc + rr * math.sin(a)))
    return pts


def build_tablet():
    parts = []
    y_front, y_back = -0.15, 0.15
    slab = extrude_xz("Slab", "basalt", stela_outline(0.0), y_front, y_back, 0.02, 2)
    weather(slab, 0.002, 6, 8)
    parts.append(slab)
    # Raised border around the face.
    border = band_xz("Border", "basalt", stela_outline(0.085), stela_outline(0.03), y_front - 0.012, y_front + 0.002)
    parts.append(border)
    # Gold cap sheath along the arched top.
    cap_in = stela_outline(-0.004, arc_pts=28)[2:]
    cap_out = stela_outline(-0.026, arc_pts=28)[2:]
    cap_outline = cap_out + list(reversed(cap_in))
    parts.append(extrude_xz("Cap", "gold", cap_outline, -0.163, 0.163, 0.006, 1))
    for sx in (-1, 1):  # gold corner shoes where the cap ends at the shoulders
        x0, z0 = cap_in[0] if sx > 0 else cap_in[-1]
        parts.append(rbox("CapEnd%d" % sx, "gold", (x0 + sx * 0.012, 0, z0 - 0.02), (0.03, 0.33, 0.06), 0.005))
    # Picture panel: 1.8 x 0.6, centred z 1.1, 0.01 proud of the face (front surface at y = -0.16).
    parts.append(rbox("Panel", "basalt", (0, y_front - 0.005, 1.1), (1.8, 0.01, 0.6), 0))
    # Register lines framing the panel and the lunette.
    for z in (0.785, 1.415):
        parts.append(rbox("Register%d" % (z > 1), "gold", (0, y_front - 0.006, z), (1.84, 0.012, 0.014), 0.003))
    # Winged sun disc in the lunette, flanked by two uraeus cobras.
    zc = 1.6
    parts.append(cylinder("SunDisc", "gold", (0, y_front + 0.002, zc), (0, y_front - 0.024, zc), 0.08, segments=36))
    parts.append(torus("SunRim", "gold", (0, y_front - 0.02, zc), 0.08, 0.008, rotation=(90, 0, 0), segments=36))
    for sx in (-1, 1):
        # Uraeus: a rearing cobra body curving up beside the disc, with its hood.
        parts.append(tube("Uraeus%d" % sx, "gold", [(sx * 0.06, y_front - 0.012, zc - 0.11), (sx * 0.105, y_front - 0.012, zc - 0.065),
                                                     (sx * 0.095, y_front - 0.012, zc - 0.01), (sx * 0.1, y_front - 0.012, zc + 0.045)], 0.009, [0.6, 1.0, 1.1, 0.9]))
        parts.append(sphere("Hood%d" % sx, "gold", (sx * 0.1, y_front - 0.014, zc + 0.06), (0.02, 0.008, 0.028), 12, 8))
        # Wings: three overlapping bands of feathers (coverts, secondaries, long primaries), each a
        # raised relief whose lower edge is scalloped into the rounded feather ends.
        rows = ((0.0, 0.09, 0.4, 8, 0.018), (-0.065, 0.025, 0.56, 11, 0.012), (-0.135, -0.035, 0.68, 14, 0.006))
        for row, (zb, zt, length, count, proud) in enumerate(rows):
            x_in = 0.115
            top, bottom = [], []
            steps = count * 4
            for k in range(steps + 1):
                t = k / steps
                x = x_in + length * t
                lift = 0.02 * t * t  # wings sweep gently up to the tips
                taper = (zt - zb) * (1 - 0.65 * t ** 2.5)
                z_top = zb + lift + taper
                ph = (k % 4) / 4.0
                z_bot = zb + lift - 0.024 * math.sin(math.pi * ph) ** 0.6
                top.append((sx * x, z_top))
                bottom.append((sx * x, z_bot))
            outline = top + list(reversed(bottom))
            if sx < 0:
                outline = list(reversed(outline))
            parts.append(extrude_xz("Wing%d%d" % (sx, row), "basalt", [(x, z + zc) for x, z in outline],
                                    y_front - proud, y_front + 0.002, 0.003, 1))
            parts.append(tube("Covert%d%d" % (sx, row), "gold", [(sx * x_in, y_front - proud - 0.001, zc + zt - 0.004),
                                                                (sx * (x_in + length * 0.5), y_front - proud - 0.001, zc + zt - 0.004 + 0.005 - (zt - zb) * 0.1),
                                                                (sx * (x_in + length * 0.97), y_front - proud - 0.001, zc + zb + 0.02 + 0.006)], 0.0035))
    # Lower register: columns of carved signs in low relief.
    random.seed(77)
    for col in range(16):
        x = -0.84 + col * 0.112
        parts.append(rbox("Div%d" % col, "basalt", (x - 0.056, y_front - 0.004, 0.53), (0.006, 0.008, 0.44), 0))
        z = 0.72
        while z > 0.34:
            kind = random.random()
            if kind < 0.3:
                h = 0.03
                parts.append(rbox("G%d_%d" % (col, int(z * 1000)), "basalt", (x, y_front - 0.005, z - h / 2), (0.07, 0.01, h * 0.6), 0.002, 1))
            elif kind < 0.55:
                h = 0.05
                parts.append(sphere("G%d_%d" % (col, int(z * 1000)), "basalt", (x, y_front - 0.003, z - h / 2), (0.018, 0.006, 0.018), 8, 4))
            elif kind < 0.8:
                h = 0.07
                parts.append(rbox("G%d_%d" % (col, int(z * 1000)), "basalt", (x, y_front - 0.005, z - h / 2), (0.012, 0.01, h * 0.8), 0.002, 1))
            else:
                h = 0.06
                parts.append(tube("G%d_%d" % (col, int(z * 1000)), "basalt", [(x - 0.03, y_front - 0.004, z - 0.04), (x, y_front - 0.004, z - 0.012), (x + 0.03, y_front - 0.004, z - 0.04)], 0.005))
            z -= h + 0.012
    parts.append(rbox("RegisterLow", "gold", (0, y_front - 0.006, 0.31), (1.84, 0.012, 0.014), 0.003))
    # Foot base: moulded stone, slightly worn.
    foot = rect_lathe("Foot", "stone", 1.16, 0.26, [(0.04, 0.0), (0.04, 0.05), (0.025, 0.07), (0.012, 0.085), (0.0, 0.1),
                                                      (0.0, 0.17), (-0.015, 0.18), (-0.02, 0.2), (-0.21, 0.2)])
    weather(foot, 0.004, 6, 10)
    parts.append(foot)
    ship("prop_tablet", [merge("Body", parts)])


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    builds = (build_altar, build_basin, build_cistern, build_ibis, build_feeding_bowl, build_ring, build_tablet)
    for build in builds:
        if only and build.__name__ not in only:
            continue
        print("Building", build.__name__)
        build()
    print("Props A exported")
