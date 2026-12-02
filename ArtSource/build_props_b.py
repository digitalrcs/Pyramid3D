# build_props_b.py
# Detailed replacements for the puzzle props that were built from Unity cubes and
# cylinders in Props.cs. Run it from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_props_b.py
#
# Exports into Assets/Resources/Models:
#   prop_mirror        Body, Tarnish, Polished
#   prop_sluice        Body, Water
#   prop_ledge         Body, Plank
#   prop_dial          Body, Pointer (origin at the dial centre, 0,0,1.07; points to -Y)
#   prop_bell_frame    Body
#   prop_reed          Body, Reed
#   prop_tuning_plate  Body, Fork
#   prop_veil_door     Body, Veil
#   prop_archive       Body
#   prop_niche         Body
#   prop_ankh_base     Body
#
# Same conventions as build_models.py: metres, +Z up, floor at z=0, the front of
# each prop faces Blender -Y, origin on the floor centre. Materials are matched by
# name in Unity (Art.Named) and replaced by the game's own materials.

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models  # noqa: E402
from build_models import (cylinder, export, finish, join, mesh_object, select_only, sphere)  # noqa: E402

build_models.COLOURS.update({"water": (0.15, 0.35, 0.42), "mirror": (0.92, 0.94, 0.97)})

ALLOWED = {"sandstone", "stone", "basalt", "gold", "bronze", "wood", "rope", "ivory", "white", "black", "clay",
           "lapis", "eye_glow", "flame_glow", "iron", "silver", "sapphire", "obsidian", "jade", "amber", "pearl",
           "copper", "brass", "bronze_bright", "velvet", "reed", "linen_cloth", "papyrus", "grain", "water", "mirror"}

TAU = 2 * math.pi


# ----- Geometry helpers -----

def bm_obj(name, bm, mat, smooth=True):
    return finish(mesh_object(name, bm), mat, smooth)


def wear(bm, amount, freq=5.0, seed=0):
    """Erodes a stone surface: every vertex sinks a little along its normal, by a noisy amount,
    so edges look rounded, chipped and weathered rather than machine-cut."""
    bm.normal_update()
    off = Vector((seed * 1.731, seed * 3.117, seed * 0.713))
    for v in bm.verts:
        n1 = noise.noise(v.co * freq + off)
        n2 = noise.noise(v.co * freq * 3.1 + off * 2.0)
        sink = amount * (0.55 + 0.45 * n1 + 0.35 * n2)
        v.co -= v.normal * max(0.0, sink)


def rbox(name, mat, center, size, bevel=0.01, segs=2, cuts=0, worn=0.0, seed=0, freq=5.0):
    """A box built at its real size with rounded (bevelled) edges, optionally weathered."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if cuts:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
    if bevel > 0:
        bm.normal_update()
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and
                 e.link_faces[0].normal.dot(e.link_faces[1].normal) < 0.5]
        bmesh.ops.bevel(bm, geom=edges, offset=min(bevel, min(size) * 0.45), offset_type="OFFSET",
                        segments=segs, profile=0.5, affect="EDGES", clamp_overlap=True)
    if worn:
        wear(bm, worn, freq, seed)
    obj = bm_obj(name, bm, mat)
    obj.location = center
    return obj


def lathe2(name, mat, profile, segments=48, lobes=0, depth=0.0, mode="lobe", location=(0, 0, 0), closed=False,
           default_k=1.0):
    """Spins (r, z[, k]) points around Z. With lobes, the radius is modulated around the turn:
    'lobe' makes bundled stems (papyrus columns, lotus petals), 'flute' makes concave fluting.
    k (0..1) scales the modulation for that profile row."""
    bm = bmesh.new()
    rings = []
    for i in range(segments):
        a = TAU * i / segments
        if lobes:
            if mode == "lobe":
                m = 1.0 - abs(math.cos(lobes * a / 2)) ** 0.55
            else:
                m = abs(math.sin(lobes * a / 2)) ** 0.8
        else:
            m = 0.0
        row = []
        for p in profile:
            r, z = p[0], p[1]
            k = p[2] if len(p) > 2 else default_k
            rr = r * (1.0 - depth * k * m)
            row.append(bm.verts.new((location[0] + rr * math.cos(a), location[1] + rr * math.sin(a), location[2] + z)))
        rings.append(row)
    n = len(profile)
    for i in range(segments):
        for j in range(n if closed else n - 1):
            a, b = rings[i][j], rings[(i + 1) % segments][j]
            c, d = rings[(i + 1) % segments][(j + 1) % n], rings[i][(j + 1) % n]
            if len({a, b, c, d}) == 4:
                bm.faces.new((a, b, c, d))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.00005)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=0.00001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm_obj(name, bm, mat)


def ring(name, mat, R, z, r, segments=48, sides=8, center=(0, 0)):
    """A torus (bead moulding) lying flat at height z."""
    prof = [(R + r * math.cos(TAU * k / sides), r * math.sin(TAU * k / sides)) for k in range(sides)]
    return lathe2(name, mat, prof, segments, location=(center[0], center[1], z), closed=True)


def sweep(name, mat, path, section, closed=False, up=(0, 0, 1), scales=None, cap=True):
    """Sweeps a 2D cross-section (u, v) along a path. For a path lying in a plane, 'up' is that
    plane's normal; u runs across the path within the plane, v along 'up'."""
    up = Vector(up)
    pts = [Vector(p) for p in path]
    n = len(pts)
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(pts):
        if closed:
            t = pts[(i + 1) % n] - pts[i - 1]
        else:
            t = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]
        t.normalize()
        side = t.cross(up)
        if side.length < 1e-6:
            side = t.orthogonal()
        side.normalize()
        nup = side.cross(t).normalized()
        s = scales[i] if scales else 1.0
        rings.append([bm.verts.new(p + side * u * s + nup * v * s) for u, v in section])
    m = len(section)
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(m):
            k = (j + 1) % m
            bm.faces.new((a[j], a[k], b[k], b[j]))
    if not closed and cap:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1][::-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.00001)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm_obj(name, bm, mat)


def circle_section(r, sides=8, sx=1.0, sy=1.0):
    return [(r * sx * math.cos(TAU * k / sides), r * sy * math.sin(TAU * k / sides)) for k in range(sides)]


def catmull(points, per=8):
    """Smooth path through control points."""
    P = [Vector(p) for p in points]
    out = []
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, len(P) - 1)]
        for s in range(per):
            t = s / per
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t))
    out.append(P[-1])
    return out


def moulding(name, mat, w, d, profile, center=(0, 0)):
    """A rectangular moulding: profile points (outset, z) are run around a w x d rectangle with
    mitred corners (plinths, cornices, cavetto crowns)."""
    bm = bmesh.new()
    rings = []
    cx, cy = center
    for o, z in profile:
        hw, hd = w / 2 + o, d / 2 + o
        rings.append([bm.verts.new((cx + x, cy + y, z)) for x, y in ((-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd))])
    for a, b in zip(rings, rings[1:]):
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    caps = len(bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    obj = bm_obj(name, bm, mat)
    # The flat end caps are shaded flat, so the big top face doesn't pick up the moulding's curvature.
    for i in (caps - 2, caps - 1):
        obj.data.polygons[i].use_smooth = False
    return obj


def cavetto(z0, height, out, steps=6, base_roll=0.0):
    """Profile for the Egyptian cavetto ('gorge') cornice: a torus roll, then a concave flare."""
    prof = [(-0.002, z0)]
    if base_roll:
        for k in range(5):
            a = -math.pi / 2 + math.pi * k / 4
            prof.append((base_roll * (0.6 + math.cos(a)), z0 + base_roll * (1 + math.sin(a))))
        z0 += base_roll * 2
    for k in range(steps + 1):
        t = k / steps
        prof.append((out * t ** 2.2, z0 + height * 0.85 * math.sin(t * math.pi / 2)))
    prof.append((out, z0 + height))
    prof.append((-0.002, z0 + height))
    return prof


def plate(name, mat, outline, z0, thickness, bevel=0.0):
    """Extrudes an outline drawn in the XY plane upward (needles, stars, wings)."""
    bm = bmesh.new()
    bottom = [bm.verts.new((x, y, z0)) for x, y in outline]
    top = [bm.verts.new((x, y, z0 + thickness)) for x, y in outline]
    bm.faces.new(bottom[::-1])
    bm.faces.new(top)
    n = len(outline)
    for i in range(n):
        bm.faces.new((bottom[i], bottom[(i + 1) % n], top[(i + 1) % n], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bevel:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, offset_type="OFFSET", segments=1,
                        profile=0.5, affect="EDGES", clamp_overlap=True)
    return bm_obj(name, bm, mat)


def oval_disc(name, mat, center, rx, rz, thickness, segments=72):
    """A flat oval disc facing -Y (mirror faces)."""
    cx, cy, cz = center
    bm = bmesh.new()
    front = [bm.verts.new((cx + rx * math.cos(TAU * i / segments), cy - thickness / 2, cz + rz * math.sin(TAU * i / segments)))
             for i in range(segments)]
    back = [bm.verts.new((v.co.x, cy + thickness / 2, v.co.z)) for v in front]
    bm.faces.new(front)
    bm.faces.new(back[::-1])
    for i in range(segments):
        j = (i + 1) % segments
        bm.faces.new((front[i], back[i], back[j], front[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm_obj(name, bm, mat)


def cut(obj, cutter):
    """Boolean-subtracts cutter from obj (slots, recesses, sockets)."""
    mod = obj.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.object = cutter
    mod.solver = "EXACT"
    select_only([obj])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter, do_unlink=True)
    return obj


def frame_matrix(origin, right, up):
    r = Vector(right).normalized()
    u = Vector(up).normalized()
    n = r.cross(u)
    return Matrix(((r.x, u.x, n.x, origin[0]), (r.y, u.y, n.y, origin[1]), (r.z, u.z, n.z, origin[2]), (0, 0, 0, 1)))


def place(objects, M):
    bpy.context.view_layer.update()
    for o in objects:
        o.matrix_world = M @ o.matrix_world
    return objects


def rotz(objects, angle, pivot=(0, 0, 0)):
    pivot = Vector(pivot)
    return place(objects, Matrix.Translation(pivot) @ Matrix.Rotation(angle, 4, "Z") @ Matrix.Translation(-pivot))


def rivets(mat, points, r=0.008):
    out = []
    for p in points:
        s = sphere("Rivet", mat, p, (r, r, r), 8, 4)
        out.append(s)
    return out


# ----- Hieroglyphs -----
# Glyphs are drawn in a local plane (x right, y up, z out of the surface) and then placed on a
# face with frame_matrix(). They stand a few millimetres proud, like carved relief or inlay.

def _bar(parts, mat, x, y, w, l, h, ang=0.0):
    o = rbox("g", mat, (x, y, h / 2), (w, l, h), bevel=0.0)
    o.rotation_euler = (0, 0, ang)
    parts.append(o)


def _dot(parts, mat, x, y, r, h):
    parts.append(cylinder("g", mat, (x, y, 0), (x, y, h), r, segments=10))


def _blob(parts, mat, x, y, rx, ry, h, ang=0.0):
    o = sphere("g", mat, (x, y, 0), (rx, ry, h), 10, 4)
    o.rotation_euler = (0, 0, ang)
    parts.append(o)


def _loop(parts, mat, x, y, rx, ry, t, h, seg=12):
    bm = bmesh.new()
    outer, inner, otop, itop = [], [], [], []
    for i in range(seg):
        a = TAU * i / seg
        c, s = math.cos(a), math.sin(a)
        outer.append(bm.verts.new((x + rx * c, y + ry * s, 0)))
        inner.append(bm.verts.new((x + (rx - t) * c, y + (ry - t) * s, 0)))
        otop.append(bm.verts.new((x + rx * c, y + ry * s, h)))
        itop.append(bm.verts.new((x + (rx - t) * c, y + (ry - t) * s, h)))
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((otop[i], otop[j], itop[j], itop[i]))
        bm.faces.new((outer[i], outer[j], otop[j], otop[i]))
        bm.faces.new((itop[i], itop[j], inner[j], inner[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    parts.append(bm_obj("g", bm, mat))


def glyph(parts, mat, kind, cx, cy, s, h):
    """One hieroglyph of size s centred at (cx, cy)."""
    if kind == 0:     # sun: ring with a dot
        _loop(parts, mat, cx, cy, 0.32 * s, 0.32 * s, 0.08 * s, h)
        _dot(parts, mat, cx, cy, 0.07 * s, h)
    elif kind == 1:   # water: zigzag
        for k in range(6):
            _bar(parts, mat, cx - 0.38 * s + k * 0.15 * s, cy, 0.05 * s, 0.2 * s, h, 0.8 if k % 2 else -0.8)
    elif kind == 2:   # ankh
        _loop(parts, mat, cx, cy + 0.22 * s, 0.13 * s, 0.18 * s, 0.06 * s, h)
        _bar(parts, mat, cx, cy - 0.17 * s, 0.08 * s, 0.46 * s, h)
        _bar(parts, mat, cx, cy + 0.02 * s, 0.5 * s, 0.07 * s, h)
    elif kind == 3:   # eye of Horus
        _blob(parts, mat, cx, cy + 0.08 * s, 0.32 * s, 0.13 * s, h)
        _dot(parts, mat, cx, cy + 0.08 * s, 0.07 * s, h * 1.6)
        _bar(parts, mat, cx, cy + 0.3 * s, 0.6 * s, 0.05 * s, h)
        _bar(parts, mat, cx - 0.05 * s, cy - 0.2 * s, 0.05 * s, 0.3 * s, h)
        _bar(parts, mat, cx + 0.12 * s, cy - 0.17 * s, 0.05 * s, 0.25 * s, h, 0.6)
    elif kind == 4:   # reed leaf
        _bar(parts, mat, cx, cy - 0.05 * s, 0.07 * s, 0.75 * s, h)
        _blob(parts, mat, cx + 0.08 * s, cy + 0.25 * s, 0.07 * s, 0.2 * s, h, -0.4)
    elif kind == 5:   # bird
        _blob(parts, mat, cx - 0.02 * s, cy + 0.02 * s, 0.26 * s, 0.13 * s, h, 0.35)
        _dot(parts, mat, cx + 0.2 * s, cy + 0.25 * s, 0.07 * s, h)
        _bar(parts, mat, cx + 0.31 * s, cy + 0.22 * s, 0.12 * s, 0.03 * s, h)
        _bar(parts, mat, cx - 0.05 * s, cy - 0.27 * s, 0.03 * s, 0.22 * s, h, 0.2)
        _bar(parts, mat, cx + 0.06 * s, cy - 0.27 * s, 0.03 * s, 0.22 * s, h, -0.2)
        _bar(parts, mat, cx - 0.3 * s, cy - 0.12 * s, 0.18 * s, 0.05 * s, h, 0.5)
    elif kind == 6:   # loaf
        _blob(parts, mat, cx, cy - 0.1 * s, 0.3 * s, 0.14 * s, h)
    elif kind == 7:   # djed pillar
        _bar(parts, mat, cx, cy - 0.05 * s, 0.14 * s, 0.8 * s, h)
        for k in range(4):
            _bar(parts, mat, cx, cy + 0.1 * s + k * 0.08 * s, 0.4 * s, 0.04 * s, h)
    elif kind == 8:   # cobra
        for k in range(4):
            _bar(parts, mat, cx - 0.28 * s + k * 0.13 * s, cy - 0.2 * s, 0.06 * s, 0.16 * s, h, 0.9 if k % 2 else -0.9)
        _bar(parts, mat, cx + 0.22 * s, cy + 0.02 * s, 0.06 * s, 0.42 * s, h)
        _blob(parts, mat, cx + 0.22 * s, cy + 0.26 * s, 0.1 * s, 0.07 * s, h)
    elif kind == 9:   # feather of Maat
        _blob(parts, mat, cx, cy, 0.09 * s, 0.38 * s, h, 0.15)
        _bar(parts, mat, cx - 0.04 * s, cy - 0.38 * s, 0.03 * s, 0.12 * s, h)
    elif kind == 10:  # basket
        _blob(parts, mat, cx, cy - 0.05 * s, 0.34 * s, 0.15 * s, h)
        _bar(parts, mat, cx, cy + 0.08 * s, 0.68 * s, 0.04 * s, h)
    else:             # house / enclosure
        _bar(parts, mat, cx, cy + 0.25 * s, 0.6 * s, 0.06 * s, h)
        _bar(parts, mat, cx, cy - 0.25 * s, 0.6 * s, 0.06 * s, h)
        _bar(parts, mat, cx - 0.27 * s, cy, 0.06 * s, 0.5 * s, h)
        _bar(parts, mat, cx + 0.27 * s, cy + 0.08 * s, 0.06 * s, 0.34 * s, h)


def glyph_strip(mat, origin, right, up, length, size, seed, h=0.004, vertical=True, rules=True, kinds=None):
    """A column (or row) of hieroglyphs with ruled register lines, placed on a face.
    origin is the centre of the strip; right/up give the face's axes (normal = right x up)."""
    rng = random.Random(seed)
    parts = []
    count = max(1, int(length / (size * 1.1)))
    step = length / count
    for k in range(count):
        c = -length / 2 + step * (k + 0.5)
        kind = rng.choice(kinds) if kinds else rng.randrange(12)
        if vertical:
            glyph(parts, mat, kind, 0, -c, size * 0.85, h)
        else:
            glyph(parts, mat, kind, c, 0, size * 0.85, h)
    if rules:
        if vertical:
            for x in (-size * 0.55, size * 0.55):
                _bar(parts, mat, x, 0, size * 0.04, length + size * 0.1, h)
        else:
            for y in (-size * 0.55, size * 0.55):
                _bar(parts, mat, 0, y, length + size * 0.1, size * 0.04, h)
    return place(parts, frame_matrix(origin, right, up))


def front_strip(mat, x, y, z, length, size, seed, **kw):
    """Glyph strip on a face that looks toward -Y."""
    return glyph_strip(mat, (x, y, z), (1, 0, 0), (0, 0, 1), length, size, seed, **kw)


def winged_sun(mat, center, span, height, h=0.012, mat2="lapis", up=(0, 0, 1), right=(1, 0, 0)):
    """The Behdety winged sun disc with two uraei, lying on a face."""
    parts = []
    r = height * 0.32
    parts.append(cylinder("Disc", mat, (0, 0, 0), (0, 0, h * 1.6), r, segments=24))
    parts.append(cylinder("DiscInlay", mat2, (0, 0, h * 1.6), (0, 0, h * 1.9), r * 0.7, segments=24))
    for side in (-1, 1):
        # Wing: three feathered tiers, the lower ones longer.
        for tier in range(3):
            y0 = height * (0.12 - tier * 0.16)
            reach = span / 2 * (0.75 + tier * 0.12)
            pts = [(side * r * 0.9, y0 + height * 0.06), (side * reach, y0 + height * (0.2 - tier * 0.08)),
                   (side * reach * 0.98, y0 - height * 0.05), (side * r * 0.9, y0 - height * 0.1)]
            if side < 0:
                pts = pts[::-1]
            parts.append(plate("Wing", mat if tier != 1 else mat2, pts, 0, h * (1.0 - tier * 0.15)))
            # Feather lines on each tier.
            for f in range(6):
                fx = side * (r + (reach - r) * (f + 0.5) / 6.5)
                _bar(parts, mat, fx, y0 + height * 0.02, 0.006, height * 0.1, h * 1.25, side * 0.3)
        # Uraeus hanging from the disc.
        _blob(parts, mat, side * r * 0.85, -r * 1.0, r * 0.22, r * 0.38, h * 1.4)
        _dot(parts, mat, side * r * 0.85, -r * 0.65, r * 0.12, h * 1.7)
    return place(parts, frame_matrix(center, right, up))


def lotus_petals(mat, center, radius, count, length, width, tilt, z_rot=0.0, thick=0.012):
    """A ring of pointed petals around a vertical axis, leaning out by 'tilt' radians."""
    parts = []
    for i in range(count):
        a = TAU * i / count + z_rot
        p = sphere("Petal", mat, (0, 0, length * 0.5), (width, thick, length * 0.55), 10, 6)
        bpy.context.view_layer.update()
        # Make the tip pointed: pinch the top vertices.
        for v in p.data.vertices:
            if v.co.z > 0.2:
                f = 1.0 - (v.co.z - 0.2) * 0.9
                v.co.x *= max(0.05, f)
        M = (Matrix.Translation((center[0] + radius * math.cos(a), center[1] + radius * math.sin(a), center[2])) @
             Matrix.Rotation(a - math.pi / 2, 4, "Z") @ Matrix.Rotation(-tilt, 4, "X"))
        p.matrix_world = M @ p.matrix_world
        parts.append(p)
    return parts


def ship(filename, objects):
    bpy.context.view_layer.update()
    total = 0
    for obj in objects:
        for m in obj.data.materials:
            assert m.name in ALLOWED, "material %s not allowed" % m.name
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        total += tris
        print("  %-10s pivot (%.3f, %.3f, %.3f) %6d tris  mats %s" % (
            obj.name, *obj.location, tris, sorted({m.name for m in obj.data.materials})))
    print("  %s total triangles: %d" % (filename, total))
    export(filename, objects)


# ----- 1. Bronze mirror on a papyrus-column stand -----

def build_mirror():
    body = []
    stand = []
    # Basalt foot: a stepped round base with a gold bead and a cavetto flare.
    body.append(lathe2("Foot", "basalt", [(0, 0), (0.36, 0), (0.365, 0.01), (0.365, 0.035), (0.35, 0.045),
                                          (0.335, 0.05), (0.315, 0.058), (0.3, 0.075), (0.292, 0.095), (0.27, 0.103),
                                          (0.24, 0.108), (0.21, 0.118), (0.19, 0.132), (0.17, 0.145), (0.13, 0.152),
                                          (0.11, 0.16), (0, 0.16)], 64))
    body.append(ring("FootBead", "gold", 0.362, 0.022, 0.009, 64, 6))
    body.append(ring("FootBead2", "gold", 0.13, 0.155, 0.008, 40, 6))
    # Engraved lotus rosette on the foot's top: radiating gold petals.
    body += lotus_petals("gold", (0, 0, 0.1), 0.21, 16, 0.06, 0.018, math.radians(78), thick=0.004)
    # Papyrus-bundle shaft (eight stems) with sheath leaves at its foot and five binding bands.
    stand.append(lathe2("Shaft", "bronze", [(0.0, 0.155), (0.06, 0.155), (0.075, 0.19), (0.082, 0.24), (0.08, 0.32),
                                           (0.074, 0.42), (0.067, 0.52), (0.062, 0.6), (0.06, 0.64), (0.0, 0.64)],
                       64, lobes=8, depth=0.16))
    stand += lotus_petals("bronze_bright", (0, 0, 0.16), 0.06, 8, 0.13, 0.04, math.radians(-8), math.pi / 8, 0.01)
    for k in range(5):
        stand.append(ring("Band%d" % k, "gold", 0.064, 0.585 + k * 0.012, 0.0055, 40, 6))
    # Open papyrus umbel capital.
    stand.append(lathe2("Umbel", "gold", [(0.0, 0.64), (0.06, 0.64), (0.068, 0.66), (0.085, 0.69), (0.105, 0.72),
                                         (0.125, 0.745), (0.135, 0.762), (0.128, 0.772), (0.09, 0.776), (0, 0.776)],
                       64, lobes=8, depth=0.18))
    stand += lotus_petals("gold", (0, 0, 0.64), 0.06, 8, 0.11, 0.035, math.radians(30), 0.0, 0.008)
    # Stout the stand up and shorten it so the larger head fits under the disc.
    body += place(stand, Matrix.Translation((0, 0, 0.155)) @ Matrix.Diagonal((1.3, 1.3, 0.861, 1.0)) @
                  Matrix.Translation((0, 0, -0.155)))
    # Hathor head: a broad face, cow ears and the curled lappets of her wig.
    hz = 0.86
    head_start = len(body)
    body.append(sphere("Face", "gold", (0, -0.012, hz), (0.078, 0.06, 0.095), 24, 14))
    body.append(sphere("Wig", "gold", (0, 0.008, hz + 0.05), (0.098, 0.07, 0.07), 24, 12))
    body.append(rbox("Brow", "gold", (0, -0.062, hz + 0.045), (0.12, 0.016, 0.012), 0.005, 2))
    for side in (-1, 1):
        lap = catmull([(side * 0.07, 0.0, hz + 0.06), (side * 0.085, -0.01, hz - 0.02), (side * 0.088, -0.015, hz - 0.075),
                       (side * 0.11, -0.022, hz - 0.1), (side * 0.128, -0.02, hz - 0.08), (side * 0.118, -0.018, hz - 0.06),
                       (side * 0.104, -0.02, hz - 0.072)], 6)
        rad = [0.028 - 0.016 * (i / (len(lap) - 1)) for i in range(len(lap))]
        body.append(sweep("Lappet", "gold", lap, circle_section(1.0, 10, 1.0, 0.7), up=(0, 1, 0), scales=rad))
        ear = sphere("Ear", "gold", (side * 0.105, 0.0, hz + 0.055), (0.045, 0.01, 0.022), 12, 8)
        ear.rotation_euler = (0, side * -0.5, 0)
        body.append(ear)
        body.append(sphere("Eye", "lapis", (side * 0.03, -0.063, hz + 0.022), (0.017, 0.008, 0.009), 12, 6))
        body.append(sphere("Pupil", "black", (side * 0.03, -0.069, hz + 0.022), (0.006, 0.004, 0.006), 8, 4))
    body.append(sphere("Nose", "gold", (0, -0.07, hz - 0.004), (0.012, 0.012, 0.024), 10, 6))
    body.append(rbox("Mouth", "bronze", (0, -0.064, hz - 0.045), (0.034, 0.008, 0.006), 0.003, 1))
    body.append(ring("Collar", "lapis", 0.07, hz - 0.1, 0.012, 32, 6))
    place(body[head_start:], Matrix.Translation((0, 0, 0.69)) @ Matrix.Scale(1.3, 4) @ Matrix.Translation((0, 0, -0.77)))
    # Lotus-stem brackets rising from the capital to catch the disc's lower rim.
    for side in (-1, 1):
        stem = catmull([(side * 0.15, 0.0, 0.7), (side * 0.24, 0.0, 0.76), (side * 0.32, 0.0, 0.88), (side * 0.36, 0.0, 1.06)], 6)
        body.append(sweep("Stem", "gold", stem, circle_section(0.013, 8), up=(0, 1, 0)))
        bud = lathe2("Bud", "gold", [(0, 0), (0.025, 0.02), (0.03, 0.045), (0.02, 0.07), (0, 0.09)], 16, lobes=4, depth=0.25)
        bud.location = (side * 0.36, 0.0, 1.03)
        bud.rotation_euler = (0, side * -0.45, 0)
        body.append(bud)
    # Disc frame: a moulded bronze rim with a row of gold beads and a back plate.
    cz, rx, rz = 1.6, 0.55, 0.65
    path = [(math.cos(TAU * i / 96) * (rx + 0.012), 0.0, cz + math.sin(TAU * i / 96) * (rz + 0.012)) for i in range(96)]
    rim = [(0.018, -0.03), (0.008, -0.036), (-0.006, -0.04), (-0.02, -0.038), (-0.03, -0.028), (-0.036, -0.012),
           (-0.036, 0.012), (-0.03, 0.022), (0.018, 0.022)]  # (u inward, v toward +Y)
    body.append(sweep("Rim", "bronze", path, rim, closed=True, up=(0, 1, 0)))
    for i in range(40):
        a = TAU * i / 40
        body.append(sphere("Bead", "gold", (math.cos(a) * (rx + 0.034), -0.03, cz + math.sin(a) * (rz + 0.034)),
                           (0.011, 0.011, 0.011), 8, 4))
    body.append(oval_disc("Back", "bronze", (0, 0.012, cz), rx + 0.01, rz + 0.01, 0.012, 72))
    back_ring = [(math.cos(TAU * i / 72) * rx * 0.78, 0.0, cz + math.sin(TAU * i / 72) * rz * 0.78) for i in range(72)]
    body.append(sweep("BackRing", "bronze_bright", [Vector(p) + Vector((0, 0.019, 0)) for p in back_ring],
                      circle_section(0.007, 6), closed=True, up=(0, 1, 0)))
    body += place(lotus_petals("bronze_bright", (0, 0, 0), 0.03, 12, 0.13, 0.03, math.radians(88), thick=0.005),
                  frame_matrix((0, 0.019, cz), (-1, 0, 0), (0, 0, 1)))
    # Hathor's crown on top: cow horns cradling a sun disc.
    top = cz + rz + 0.03
    for side in (-1, 1):
        horn = catmull([(0, 0, top - 0.02), (side * 0.07, 0, top + 0.0), (side * 0.12, 0, top + 0.06),
                        (side * 0.115, 0, top + 0.13), (side * 0.085, 0, top + 0.17)], 6)
        rad = [0.02 - 0.015 * (i / (len(horn) - 1)) for i in range(len(horn))]
        body.append(sweep("Horn", "gold", horn, circle_section(1.0, 8, 1.0, 0.8), up=(0, 1, 0), scales=rad))
    body.append(cylinder("SunDisc", "gold", (0, -0.015, top + 0.085), (0, 0.015, top + 0.085), 0.065, segments=32))
    body.append(cylinder("SunInlay", "amber", (0, -0.02, top + 0.085), (0, -0.014, top + 0.085), 0.045, segments=32))

    tarnish = oval_disc("Tarnish", "iron", (0, 0.0, cz), rx, rz, 0.008, 72)
    polished = oval_disc("Polished", "mirror", (0, -0.01, cz), rx, rz, 0.008, 72)
    ship("prop_mirror", [join("Body", body), join("Tarnish", [tarnish], (0, 0, cz)),
                         join("Polished", [polished], (0, -0.01, cz))])


# ----- 2. Sluice-works housing -----

def build_sluice():
    body = []
    rng = random.Random(21)
    # Core of the housing wall, then a face of dressed ashlar courses laid over it.
    body.append(rbox("Core", "basalt", (0, 0.93, 1.3), (2.9, 0.54, 2.6), 0.01, 1))
    heights = [0.34 + rng.uniform(-0.05, 0.05) for _ in range(6)]
    heights = [h * (2.41 - 0.38) / sum(heights) for h in heights]
    z = 0.38
    for course, hgt in enumerate(heights):
        x = -1.38 - (0.25 if course % 2 else 0.0)
        while x < 1.38:
            ln = rng.uniform(0.45, 0.8)
            x0, x1 = max(x, -1.38), min(x + ln, 1.38)
            if x1 - x0 > 0.08:
                body.append(rbox("Ashlar", "basalt", ((x0 + x1) / 2, 0.635, z + hgt / 2),
                                 (x1 - x0 - 0.012, 0.07, hgt - 0.012), 0.014, 2, 1, 0.009, rng.randrange(999), 3.5))
            x += ln
        z += hgt
    # Framing: pilasters with torus rolls on the outer edges, a lintel band and a cavetto cornice.
    for side in (-1, 1):
        body.append(rbox("Pilaster", "basalt", (side * 1.44, 0.89, 1.2), (0.13, 0.62, 2.4), 0.012, 2, 2, 0.004, 5 + side))
        body.append(cylinder("Roll", "stone", (side * 1.5, 0.585, 0.0), (side * 1.5, 0.585, 2.42), 0.03, segments=12))
        # Nilometer gauge: cubit ticks on each pilaster.
        for k in range(14):
            tz = 0.5 + k * 0.13
            w = 0.07 if k % 4 == 0 else 0.04
            body.append(rbox("Tick", "bronze", (side * 1.44, 0.575, tz), (w, 0.008, 0.012), 0.002, 1))
    body.append(rbox("Lintel", "basalt", (0, 0.88, 2.48), (3.0, 0.64, 0.14), 0.012, 2, 3, 0.004, 9))
    body.append(cylinder("RollTop", "stone", (-1.53, 0.57, 2.42), (1.53, 0.57, 2.42), 0.03, segments=12))
    body += front_strip("bronze", 0, 0.558, 2.48, 2.6, 0.1, 31, h=0.004, vertical=False, kinds=[1, 1, 0, 2, 4, 8])
    body.append(moulding("Cornice", "basalt", 3.0, 0.62, cavetto(2.55, 0.25, 0.1, 6), (0, 0.9)))
    # Central bearing for the wheel's axle: a carved boss with a bronze collar and rivets.
    body.append(rbox("BossBlock", "stone", (0, 0.57, 1.5), (0.44, 0.08, 0.44), 0.02, 2, 1, 0.003, 3))
    boss = lathe2("Boss", "bronze", [(0, 0), (0.15, 0), (0.15, 0.03), (0.12, 0.045), (0.08, 0.05), (0.075, 0.09),
                                     (0.0, 0.09)], 40)
    boss.rotation_euler = (math.radians(90), 0, 0)
    boss.location = (0, 0.53, 1.5)
    body.append(boss)
    body.append(cylinder("Axle", "bronze_bright", (0, 0.36, 1.5), (0, 0.46, 1.5), 0.05, segments=20))
    body += rivets("bronze", [(math.cos(TAU * k / 8) * 0.18, 0.525, 1.5 + math.sin(TAU * k / 8) * 0.18) for k in range(8)], 0.012)
    # Side bearing blocks at axle height, capped in bronze.
    for side in (-1, 1):
        x = side * 1.34
        body.append(rbox("Bearing", "stone", (x, 0.5, 1.5), (0.18, 0.2, 0.36), 0.02, 2, 1, 0.004, 40 + side))
        body.append(rbox("BearingBase", "stone", (x, 0.5, 1.29), (0.22, 0.24, 0.06), 0.015, 2))
        cap = cylinder("BearingCap", "bronze", (x - 0.09, 0.42, 1.58), (x + 0.09, 0.42, 1.58), 0.09, segments=24)
        body.append(cap)
        body.append(rbox("Strap", "bronze", (x, 0.4, 1.5), (0.2, 0.02, 0.05), 0.006, 1))
        body += rivets("bronze_bright", [(x - 0.07, 0.395, 1.5), (x + 0.07, 0.395, 1.5)], 0.01)
    # Stone water channel along the floor in front.
    body.append(rbox("ChannelFloor", "stone", (0, 0.3, 0.06), (2.6, 1.0, 0.12), 0.015, 2, 2, 0.005, 51))
    body.append(rbox("ChannelFront", "stone", (0, -0.14, 0.24), (2.6, 0.12, 0.32), 0.02, 2, 3, 0.008, 52))
    body.append(rbox("ChannelBack", "stone", (0, 0.66, 0.24), (2.6, 0.08, 0.32), 0.015, 2, 2, 0.006, 53))
    for side in (-1, 1):
        body.append(rbox("ChannelEnd", "stone", (side * 1.25, 0.26, 0.24), (0.1, 0.72, 0.32), 0.02, 2, 2, 0.008, 54 + side))
        # Bronze spout through each end wall.
        spout = lathe2("Spout", "bronze", [(0, 0), (0.07, 0), (0.07, 0.02), (0.05, 0.03), (0.05, 0.16),
                                           (0.04, 0.16), (0.04, 0.02), (0, 0.02)], 20)
        spout.rotation_euler = (0, side * math.radians(90), 0)
        spout.location = (side * 1.29, 0.26, 0.3)
        body.append(spout)
    # Coping along the front with a torus roll and carved water glyphs on its face.
    body.append(cylinder("Coping", "stone", (-1.3, -0.2, 0.37), (1.3, -0.2, 0.37), 0.028, segments=12))
    body += front_strip("bronze", 0, -0.2, 0.22, 2.2, 0.11, 77, h=0.004, vertical=False, kinds=[1])

    # Water surface inside the channel, gently rippled.
    bm = bmesh.new()
    nx, ny = 48, 16
    grid = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            x = -1.19 + 2.38 * i / nx
            y = -0.08 + 0.7 * j / ny
            zz = 0.36 + 0.006 * noise.noise(Vector((x * 3.0, y * 5.0, 0.3))) + 0.003 * math.sin(x * 14 + y * 3)
            row.append(bm.verts.new((x, y, zz)))
        grid.append(row)
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    water = bm_obj("Water", bm, "water")
    ship("prop_sluice", [join("Body", body), join("Water", [water], (0, 0.27, 0.36))])


# ----- 3. Broken bridge ledge marker -----

def build_ledge():
    body = []
    marker = rbox("Marker", "sandstone", (0, 0, 0.71), (1.2, 0.4, 1.3), 0.025, 2, 4, 0.012, 3, 3.5)
    slot = rbox("SlotCut", "sandstone", (0, -0.22, 0.75), (0.96, 0.16, 0.2), 0.0)
    body.append(cut(marker, slot))
    # Bronze lips along the slot.
    for zz in (0.645, 0.855):
        body.append(rbox("Lip", "bronze", (0, -0.2, zz), (0.98, 0.03, 0.014), 0.004, 1))
    body += rivets("bronze_bright", [(x, -0.216, zz) for x in (-0.44, -0.15, 0.15, 0.44) for zz in (0.645, 0.855)], 0.007)
    # Plinth under the marker.
    body.append(moulding("Plinth", "sandstone", 1.24, 0.44, [(0.06, 0.0), (0.06, 0.05), (0.045, 0.065), (0.03, 0.075),
                                                              (0.02, 0.09), (0.0, 0.1)]))
    # Gold cap: a moulded cornice crowned by a low pyramidion.
    body.append(moulding("Cap", "gold", 1.2, 0.4, [(-0.01, 1.36), (0.0, 1.36), (0.012, 1.368), (0.016, 1.38),
                                                    (0.012, 1.392), (0.02, 1.4), (0.045, 1.44), (0.05, 1.47),
                                                    (0.05, 1.5), (0.0, 1.5)]))
    pyr = plate("Pyr", "gold", [(-0.5, -0.17), (0.5, -0.17), (0.5, 0.17), (-0.5, 0.17)], 1.5, 0.03, 0.008)
    body.append(pyr)
    # Carved inscription: a cartouche band above the slot and two short columns below it.
    body += front_strip("sandstone", 0, -0.2, 1.1, 0.9, 0.16, 7, h=0.006, vertical=False)
    body += front_strip("sandstone", 0, -0.2, 1.26, 0.9, 0.1, 8, h=0.005, vertical=False, kinds=[1])
    for x, s in ((-0.32, 11), (0.32, 12)):
        body += front_strip("sandstone", x, -0.2, 0.36, 0.42, 0.13, s, h=0.006)
    body += winged_sun("gold", (0, -0.2, 0.36), 0.36, 0.14, 0.006)
    # Bronze mooring rings on each side, where the bridge ropes were tied.
    for side in (-1, 1):
        body.append(ring("Mooring", "bronze", 0.07, 0, 0.012, 24, 8, (0, 0)))
        body[-1].rotation_euler = (math.radians(90), 0, math.radians(90))
        body[-1].location = (side * 0.62, 0, 1.0)
        body.append(cylinder("MooringPin", "bronze", (side * 0.6, 0, 1.07), (side * 0.63, 0, 1.07), 0.022, segments=12))
    # Broken bridge: two deck stones beside the marker, the outer one snapped off, and rubble.
    rng = random.Random(5)
    body.append(rbox("Deck", "sandstone", (0.92, 0.1, 0.11), (0.6, 0.72, 0.22), 0.02, 2, 3, 0.01, 13, 4.0))
    broken = rbox("DeckBroken", "sandstone", (1.52, 0.12, 0.1), (0.58, 0.72, 0.2), 0.02, 2, 3, 0.012, 14, 4.0)
    for loc, rot in (((2.05, 0.3, 0.2), (0.0, 0.5, 0.45)), ((1.98, -0.3, 0.05), (0.3, -0.3, -0.35))):
        cutter = rbox("Break", "sandstone", loc, (0.6, 0.9, 0.7), 0.0)
        cutter.rotation_euler = rot
        cut(broken, cutter)
    broken.rotation_euler = (0.0, -0.06, 0.03)
    body.append(broken)
    for k, (x, y, s) in enumerate([(2.05, -0.3, 0.16), (1.75, 0.65, 0.13), (-0.8, -0.15, 0.2), (-0.75, 0.3, 0.13),
                                   (-1.0, 0.1, 0.1), (0.85, -0.45, 0.09), (2.15, 0.25, 0.11)]):
        chunk = rbox("Rubble", "sandstone", (x, y, s * 0.42), (s * 1.6, s * 1.2, s), s * 0.2, 2, 2, s * 0.15, 60 + k, 6.0)
        chunk.rotation_euler = (rng.uniform(-0.2, 0.2), rng.uniform(-0.2, 0.2), rng.uniform(0, 3))
        body.append(chunk)

    # Cedar plank in the slot: grained, with bronze end bands and nails.
    plank = []
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector((0.88, 0.05, 0.16)), verts=bm.verts)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=10, use_grid_fill=True)
    bm.normal_update()
    bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len(e.link_faces) == 2 and
                              e.link_faces[0].normal.dot(e.link_faces[1].normal) < 0.5],
                    offset=0.006, offset_type="OFFSET", segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
    bm.normal_update()
    for v in bm.verts:
        g = noise.noise(Vector((v.co.x * 1.5, v.co.y * 60, v.co.z * 60 + 3)))
        v.co += v.normal * 0.0025 * g
    plank.append(bm_obj("Board", bm, "wood"))
    for x in (-0.4, 0.4):
        plank.append(rbox("EndBand", "bronze", (x, 0, 0), (0.03, 0.056, 0.166), 0.004, 1))
        plank += rivets("bronze_bright", [(x, -0.029, 0.05), (x, -0.029, -0.05)], 0.006)
    plank_obj = join("Plank", place(plank, Matrix.Translation((0, -0.19, 0.75))), (0, -0.19, 0.75))
    ship("prop_ledge", [join("Body", body), plank_obj])


# ----- 4. Mirror dial -----

def build_dial():
    body = []
    body.append(rbox("Plinth", "sandstone", (0, 0, 0.03), (0.74, 0.74, 0.06), 0.012, 2, 2, 0.004, 1))
    prof = [(0, 0.06, 0), (0.35, 0.06, 0), (0.35, 0.085, 0), (0.335, 0.095, 0), (0.33, 0.1, 0), (0.34, 0.11, 0),
            (0.335, 0.125, 0), (0.31, 0.135, 0), (0.29, 0.14, 0), (0.275, 0.15, 0), (0.272, 0.17, 0.0), (0.27, 0.19, 1.0)]
    for k in range(1, 9):
        prof.append((0.27 - 0.025 * k / 8, 0.19 + 0.66 * k / 8, 1.0))
    prof += [(0.245, 0.87, 0.0), (0.245, 0.872, 0.0), (0, 0.872, 0)]
    body.append(lathe2("Pedestal", "sandstone", prof, 128, lobes=16, depth=0.07, mode="flute", default_k=0.0))
    # Open lotus capital: sixteen petal lobes flaring up to the abacus under the dial.
    body.append(lathe2("Capital", "sandstone", [(0, 0.87, 0), (0.25, 0.87, 0), (0.262, 0.885, 0.3), (0.275, 0.905, 1),
                                                (0.3, 0.935, 1), (0.33, 0.96, 1), (0.35, 0.975, 0.6), (0.352, 0.985, 0),
                                                (0.345, 0.995, 0), (0.34, 1.005, 0), (0, 1.005, 0)],
                       128, lobes=16, depth=0.09, mode="lobe"))
    body.append(ring("Astragal", "gold", 0.255, 0.873, 0.009, 64, 6))
    # Bronze compass face with engraved rings (V-grooves in its top).
    face = [(0, 1.005), (0.45, 1.005), (0.452, 1.02), (0.445, 1.033), (0.435, 1.035), (0.405, 1.035), (0.4, 1.031),
            (0.395, 1.035), (0.312, 1.035), (0.307, 1.031), (0.302, 1.035), (0.125, 1.035), (0.12, 1.031),
            (0.115, 1.035), (0, 1.035)]
    body.append(lathe2("Face", "bronze", face, 128))
    body.append(ring("FaceRim", "gold", 0.452, 1.03, 0.008, 96, 6))
    for i in range(72):
        a = TAU * i / 72
        major = i % 18 == 0
        mid = i % 6 == 0
        ln = 0.035 if major else (0.024 if mid else 0.014)
        tick = rbox("Tick", "gold" if major else "bronze_bright",
                    (math.cos(a) * (0.433 - ln / 2), math.sin(a) * (0.433 - ln / 2), 1.0365),
                    (ln, 0.005 if not major else 0.009, 0.003), 0.001, 1)
        tick.rotation_euler = (0, 0, a)
        body.append(tick)
    # Eight-pointed star engraved in the centre, plus a ring of stars between the grooves.
    star = []
    for k in range(16):
        a = TAU * k / 16 + math.pi / 2
        r = 0.27 if k % 4 == 0 else (0.16 if k % 2 == 0 else 0.045)
        star.append((math.cos(a) * r, math.sin(a) * r))
    body.append(plate("Rose", "bronze_bright", star, 1.035, 0.002))
    for k in range(12):
        a = TAU * k / 12 + TAU / 24
        body.append(cylinder("Star", "gold", (math.cos(a) * 0.36, math.sin(a) * 0.36, 1.033),
                             (math.cos(a) * 0.36, math.sin(a) * 0.36, 1.038), 0.008, segments=8))
    body.append(lathe2("Pin", "bronze", [(0, 1.035), (0.028, 1.035), (0.026, 1.045), (0.012, 1.05), (0.01, 1.062),
                                         (0, 1.062)], 24))

    # Gold needle: arrow tip toward -Y, ridged, with a lotus counterweight and a hub.
    needle = []
    out = [(0.0, -0.44), (0.04, -0.35), (0.016, -0.345), (0.012, -0.04), (0.03, 0.0), (0.012, 0.04),
           (0.012, 0.12), (0.05, 0.17), (0.02, 0.165), (0.0, 0.15)]
    outline = out + [(-x, y) for x, y in reversed(out[1:-1])]
    needle.append(plate("Needle", "gold", outline, -0.006, 0.01, 0.003))
    ridge = sweep("Ridge", "gold", [(0, -0.42, 0.004), (0, -0.05, 0.004)], [(-0.006, 0), (0, 0.004), (0.006, 0)], up=(1, 0, 0))
    needle.append(ridge)
    needle.append(lathe2("Hub", "gold", [(0, -0.012), (0.035, -0.012), (0.04, -0.004), (0.04, 0.006), (0.03, 0.012),
                                         (0.016, 0.018), (0.012, 0.03), (0.016, 0.042), (0, 0.048)], 32))
    needle.append(sphere("Gem", "lapis", (0, 0, 0.008), (0.018, 0.018, 0.01), 16, 8))
    needle.append(sphere("TipGem", "lapis", (0, -0.36, 0.005), (0.012, 0.016, 0.006), 12, 6))
    pointer = join("Pointer", place(needle, Matrix.Translation((0, 0, 1.07))), (0, 0, 1.07))
    ship("prop_dial", [join("Body", body), pointer])


# ----- 5. Carved wooden bell frame -----

def build_bell_frame():
    body = []
    for side in (-1, 1):
        x = side * 1.0
        # Stone feet: a stepped, weathered block with a bronze shoe on the post.
        body.append(rbox("Foot", "stone", (x, 0, 0.08), (0.56, 0.56, 0.16), 0.02, 2, 2, 0.008, 2 + side, 4.0))
        body.append(moulding("FootTop", "stone", 0.38, 0.38, [(0.0, 0.16), (0.0, 0.2), (-0.015, 0.215), (-0.04, 0.23),
                                                               (-0.045, 0.245), (-0.08, 0.25)], (x, 0)))
        body.append(rbox("Shoe", "bronze", (x, 0, 0.31), (0.24, 0.24, 0.12), 0.01, 2))
        body += rivets("bronze_bright", [(x + dx, -0.122, 0.31 + dz) for dx in (-0.07, 0.07) for dz in (-0.03, 0.03)], 0.008)
        # Post: chamfered cedar with sunk fluting on its front and back faces.
        body.append(rbox("Post", "wood", (x, 0, 1.47), (0.2, 0.2, 2.3), 0.025, 1))
        for dy in (-0.1, 0.1):
            for dx in (-0.04, 0.0, 0.04):
                body.append(rbox("Reed", "wood", (x + dx, dy, 1.4), (0.022, 0.012, 1.9), 0.005, 2))
        body.append(rbox("Strap", "bronze", (x, 0, 2.38), (0.215, 0.215, 0.06), 0.006, 1))
        body.append(rbox("Strap2", "bronze", (x, 0, 0.42), (0.215, 0.215, 0.05), 0.006, 1))
        # Carved lotus capital, gilded at the petal tips, under a square abacus.
        body.append(lathe2("Capital", "wood", [(0, 2.4), (0.1, 2.4), (0.1, 2.44), (0.11, 2.47), (0.14, 2.53),
                                               (0.175, 2.6), (0.19, 2.65), (0.185, 2.668), (0.0, 2.668)],
                           64, lobes=8, depth=0.2, location=(x, 0, 0)))
        body += lotus_petals("gold", (x, 0, 2.44), 0.11, 8, 0.2, 0.06, math.radians(35), math.pi / 8, 0.012)
        for k in range(4):
            body.append(ring("Band", "gold", 0.103, 2.41 + k * 0.012, 0.005, 32, 6, (x, 0)))
        body.append(rbox("Abacus", "gold", (x, 0, 2.675), (0.3, 0.3, 0.03), 0.006, 2))
        # Knee brace up to the beam.
        sec = [(0.04, 0.06), (-0.04, 0.06), (-0.045, 0.0), (-0.04, -0.06), (0.04, -0.06), (0.045, 0.0)]
        body.append(sweep("Brace", "wood", [(side * 0.92, 0, 1.95), (side * 0.42, 0, 2.71)], sec, up=(0, 1, 0)))
        body.append(rbox("BraceStrap", "bronze", (side * 0.89, 0, 2.0), (0.02, 0.13, 0.12), 0.004, 1))
    # Cross beam: carved cedar with rolled ends, a gilded glyph band and a cavetto top.
    body.append(rbox("Beam", "wood", (0, 0, 2.79), (2.36, 0.25, 0.2), 0.018, 2))
    body.append(moulding("BeamTop", "wood", 2.36, 0.25, cavetto(2.88, 0.1, 0.035, 5)))
    for side in (-1, 1):
        scroll = lathe2("Roll", "wood", [(0, 0), (0.1, 0.0), (0.115, 0.02), (0.115, 0.23), (0.1, 0.25), (0, 0.25)], 24)
        scroll.rotation_euler = (math.radians(90), 0, 0)
        scroll.location = (side * 1.22, 0.125, 2.8)
        body.append(scroll)
        body.append(ring("RollBand", "gold", 0.113, 0, 0.007, 24, 6))
        body[-1].rotation_euler = (math.radians(90), 0, 0)
        body[-1].location = (side * 1.22, 0.0, 2.8)
    body.append(rbox("BandPanel", "gold", (0, -0.128, 2.79), (1.5, 0.006, 0.13), 0.002, 1))
    body += front_strip("wood", 0, -0.131, 2.79, 1.4, 0.11, 41, h=0.004, vertical=False)
    # Bronze hanger: a riveted plate under the beam and a heavy shackle with its pin.
    body.append(rbox("HangPlate", "bronze", (0, 0, 2.68), (0.26, 0.27, 0.02), 0.005, 1))
    body += rivets("bronze_bright", [(dx, dy, 2.668) for dx in (-0.1, 0.1) for dy in (-0.1, 0.1)], 0.01)
    body.append(rbox("Lug", "bronze", (0, 0, 2.62), (0.05, 0.06, 0.12), 0.01, 2))
    shackle = [(-0.055, 0, 2.58)] + [(math.cos(math.pi + math.pi * k / 10) * 0.055, 0, 2.5 + math.sin(math.pi + math.pi * k / 10) * 0.055 * 1.2)
                                     for k in range(11)] + [(0.055, 0, 2.58)]
    body.append(sweep("Shackle", "bronze", shackle, circle_section(0.016, 10), up=(0, 1, 0)))
    body.append(cylinder("Pin", "bronze_bright", (-0.08, 0, 2.6), (0.08, 0, 2.6), 0.014, segments=12))
    for side in (-1, 1):
        body.append(sphere("PinHead", "bronze_bright", (side * 0.08, 0, 2.6), (0.02, 0.02, 0.02), 12, 6))
    ship("prop_bell_frame", [join("Body", body)])


# ----- 6. Reed recess panel -----

def build_reed():
    body = []
    panel = rbox("Panel", "basalt", (0, 0.8, 1.2), (1.8, 0.3, 2.4), 0.015, 2, 3, 0.004, 4, 3.0)
    slot = rbox("SlotCut", "basalt", (0, 0.65, 1.3), (0.2, 0.16, 1.5), 0.0)
    body.append(cut(panel, slot))
    # Gold framing: torus rolls up the sides and a gilded cavetto cornice on top.
    for side in (-1, 1):
        body.append(cylinder("Roll", "gold", (side * 0.88, 0.65, 0.15), (side * 0.88, 0.65, 2.36), 0.025, segments=12))
    body.append(cylinder("RollTop", "gold", (-0.905, 0.65, 2.36), (0.905, 0.65, 2.36), 0.025, segments=12))
    body.append(moulding("Cornice", "gold", 1.8, 0.3, cavetto(2.385, 0.16, 0.08, 6), (0, 0.8)))
    body.append(moulding("Base", "basalt", 1.8, 0.3, [(0.06, 0.0), (0.06, 0.1), (0.04, 0.12), (0.02, 0.13),
                                                       (0.0, 0.15), (-0.01, 0.15)], (0, 0.8)))
    # Gold slot surround with lotus finials.
    for zz in (0.545, 2.055):
        body.append(rbox("SlotLip", "gold", (0, 0.645, zz), (0.27, 0.025, 0.035), 0.008, 2))
    for side in (-1, 1):
        body.append(rbox("SlotJamb", "gold", (side * 0.118, 0.645, 1.3), (0.035, 0.025, 1.54), 0.008, 2))
    # Inlaid glyph columns, a cartouche-like border and the winged sun above.
    for x, s in ((-0.5, 61), (-0.3, 62), (0.3, 63), (0.5, 64)):
        body += front_strip("gold", x, 0.645, 1.25, 1.55, 0.14, s, h=0.003)
    body += winged_sun("gold", (0, 0.645, 2.2), 0.95, 0.22, 0.008)
    body += front_strip("gold", 0, 0.645, 0.34, 1.5, 0.12, 65, h=0.003, vertical=False, kinds=[4, 4, 1])
    # Small tray table with a velvet cushion, turned legs and gold tassels.
    tx, ty = 0.6, 0.45
    body.append(rbox("TableTop", "wood", (tx, ty, 0.855), (0.52, 0.32, 0.04), 0.008, 2))
    body.append(moulding("TableEdge", "gold", 0.52, 0.32, [(0.0, 0.83), (0.006, 0.834), (0.006, 0.842), (0.0, 0.846)], (tx, ty)))
    body.append(rbox("Cushion", "velvet", (tx, ty, 0.9), (0.48, 0.28, 0.06), 0.025, 3))
    for dx in (-1, 1):
        for dy in (-1, 1):
            lx, ly = tx + dx * 0.21, ty + dy * 0.12
            body.append(lathe2("Leg", "wood", [(0, 0), (0.03, 0), (0.035, 0.02), (0.022, 0.05), (0.018, 0.2),
                                               (0.026, 0.3), (0.018, 0.4), (0.016, 0.62), (0.024, 0.7), (0.02, 0.76),
                                               (0.026, 0.8), (0.026, 0.835), (0, 0.835)], 16, location=(lx, ly, 0)))
            body.append(ring("LegBand", "gold", 0.02, 0.3, 0.007, 16, 6, (lx, ly)))
            tz = 0.86
            body.append(sweep("Cord", "gold", [(tx + dx * 0.24, ty + dy * 0.14, 0.91), (tx + dx * 0.25, ty + dy * 0.15, tz)],
                              circle_section(0.004, 6), up=(1, 0, 0)))
            body.append(lathe2("Tassel", "gold", [(0, 0), (0.016, 0.005), (0.018, 0.03), (0.008, 0.05), (0, 0.055)], 12,
                               location=(tx + dx * 0.25, ty + dy * 0.15, tz - 0.055)))
    for dy in (-1, 1):
        body.append(cylinder("Stretcher", "wood", (tx - 0.21, ty + dy * 0.12, 0.2), (tx + 0.21, ty + dy * 0.12, 0.2), 0.012, segments=8))

    # The reed flute: a cane with nodes, finger holes and gold ferrules.
    reed = []
    prof = [(0, -0.7)]
    for k in range(6):
        z0 = -0.68 + k * 0.23
        prof += [(0.03, z0), (0.034, z0 + 0.008), (0.03, z0 + 0.018), (0.029, z0 + 0.12)]
    prof += [(0.03, 0.68), (0.0, 0.7)]
    reed.append(lathe2("Cane", "reed", prof, 20))
    for zz in (-0.66, 0.62):
        reed.append(lathe2("Ferrule", "gold", [(0, 0), (0.034, 0), (0.036, 0.01), (0.036, 0.05), (0.034, 0.06), (0, 0.06)], 20,
                           location=(0, 0, zz)))
    for k in range(6):
        reed.append(cylinder("Hole", "black", (0, -0.026, -0.2 + k * 0.09), (0, -0.031, -0.2 + k * 0.09), 0.009, segments=10))
    reed.append(rbox("Lip", "gold", (0, -0.025, 0.5), (0.02, 0.012, 0.05), 0.004, 1))
    reed_obj = join("Reed", place(reed, Matrix.Translation((0, 0.62, 1.3))), (0, 0.62, 1.3))
    ship("prop_reed", [join("Body", body), reed_obj])


# ----- 7. Tuning plate and fork -----

def build_tuning_plate():
    body = []
    prof = [(0, 0), (0.62, 0), (0.648, 0.006), (0.65, 0.02), (0.65, 0.08), (0.645, 0.092), (0.635, 0.1)]
    for r in (0.6, 0.5, 0.36, 0.21, 0.08):  # engraved V-grooves, outermost first
        prof += [(r + 0.008, 0.1), (r, 0.093), (r - 0.008, 0.1)]
    prof += [(0, 0.1)]
    plate_obj = lathe2("Plate", "stone", prof, 128)
    bm = bmesh.new()
    bm.from_mesh(plate_obj.data)
    wear(bm, 0.002, 6.0, 7)
    bm.to_mesh(plate_obj.data)
    bm.free()
    body.append(plate_obj)
    body.append(ring("Edge", "bronze", 0.651, 0.05, 0.012, 96, 6))
    # Glyph ring between the grooves, sound-wave zigzags on the outer band, sun rays in the centre.
    for k in range(18):
        a = TAU * k / 18
        o = (math.cos(a) * 0.43, math.sin(a) * 0.43, 0.1)
        rgt = (math.sin(a), -math.cos(a), 0)
        up = (math.cos(a), math.sin(a), 0)
        parts = []
        glyph(parts, "gold", (k * 5) % 12, 0, 0, 0.1, 0.003)
        body += place(parts, frame_matrix(o, rgt, up))
    for k in range(36):
        a = TAU * (k + 0.5) / 36
        parts = []
        for j in range(5):
            _bar(parts, "bronze_bright", 0.0, -0.035 + j * 0.0175, 0.008, 0.024, 0.0025, 0.8 if j % 2 else -0.8)
        body += place(parts, frame_matrix((math.cos(a) * 0.55, math.sin(a) * 0.55, 0.1), (math.sin(a), -math.cos(a), 0),
                                          (math.cos(a), math.sin(a), 0)))
    for k in range(24):
        a = TAU * k / 24
        ln = 0.09 if k % 2 == 0 else 0.06
        ray = rbox("Ray", "gold", (math.cos(a) * (0.09 + ln / 2), math.sin(a) * (0.09 + ln / 2), 0.1012),
                   (ln, 0.008, 0.0025), 0.001, 1)
        ray.rotation_euler = (0, 0, a)
        body.append(ray)
    body.append(cylinder("Centre", "gold", (0, 0, 0.099), (0, 0, 0.103), 0.06, segments=32))
    body.append(cylinder("CentreInlay", "lapis", (0, 0, 0.103), (0, 0, 0.104), 0.042, segments=32))

    # Tuning fork lying on the plate: a U of square-ish gold bar, a turned stem and a lotus pommel.
    fork = []
    sec = [(0.016, 0.0), (0.0135, 0.0095), (0.0, 0.012), (-0.0135, 0.0095), (-0.016, 0.0), (-0.0135, -0.0095),
           (0.0, -0.012), (0.0135, -0.0095)]
    path = [(-0.06, -0.45, 0)]
    for k in range(1, 9):
        path.append((-0.06, -0.45 + 0.43 * k / 8, 0))
    for k in range(1, 12):
        a = math.pi + math.pi * k / 12
        path.append((math.cos(a) * 0.06, 0.02 - math.sin(a) * 0.06, 0))
    for k in range(0, 9):
        path.append((0.06, -0.02 - 0.43 * k / 8, 0))
    fork.append(sweep("Prongs", "gold", path, sec, up=(0, 0, 1)))
    stem = lathe2("Stem", "gold", [(0, 0.07), (0.02, 0.07), (0.016, 0.1), (0.014, 0.3), (0.019, 0.32), (0.014, 0.34),
                                   (0.016, 0.37), (0.022, 0.4), (0.026, 0.42), (0.02, 0.44), (0.01, 0.45), (0, 0.452)],
                  24, lobes=6, depth=0.12)
    stem.rotation_euler = (math.radians(-90), 0, 0)
    fork.append(stem)
    fork.append(ring("Collar", "gold", 0.017, 0.0, 0.006, 20, 6))
    fork[-1].rotation_euler = (math.radians(90), 0, 0)
    fork[-1].location = (0, 0.32, 0)
    # It rests on its pommel and prong tips, tilted very slightly.
    fork_obj = join("Fork", place(fork, Matrix.Translation((0, 0, 0.1 + 0.022)) @ Matrix.Rotation(0.011, 4, "X")),
                    (0, 0, 0.1))
    ship("prop_tuning_plate", [join("Body", body), fork_obj])


# ----- 8. Doorway with a velvet veil -----

def build_veil_door():
    body = []
    yc = 0.8
    for side in (-1, 1):
        x = side * 0.95
        body.append(rbox("Jamb", "sandstone", (x, yc, 1.29), (0.3, 0.3, 2.22), 0.02, 2, 4, 0.008, 3 + side, 3.0))
        # Sunk panel on the jamb's face with a glyph column.
        body += front_strip("sandstone", x, yc - 0.15, 1.3, 1.6, 0.17, 20 + side, h=0.006)
        body.append(cylinder("Roll", "sandstone", (side * 1.1, yc - 0.15, 0.18), (side * 1.1, yc - 0.15, 2.4), 0.03, segments=12))
        # Bronze pivot cups at the foot of each jamb.
        body.append(rbox("Shoe", "bronze", (x, yc - 0.16, 0.24), (0.31, 0.02, 0.1), 0.004, 1))
        body += rivets("bronze_bright", [(x + dx, yc - 0.172, 0.24) for dx in (-0.1, 0.0, 0.1)], 0.008)
    body.append(rbox("Threshold", "sandstone", (0, yc, 0.09), (2.3, 0.42, 0.18), 0.02, 2, 4, 0.01, 9, 3.0))
    body.append(rbox("Lintel", "sandstone", (0, yc, 2.6), (2.2, 0.3, 0.4), 0.02, 2, 4, 0.008, 11, 3.0))
    body.append(cylinder("RollTop", "sandstone", (-1.13, yc - 0.15, 2.8), (1.13, yc - 0.15, 2.8), 0.03, segments=12))
    body.append(moulding("Cornice", "sandstone", 2.2, 0.3, cavetto(2.8, 0.22, 0.12, 6), (0, yc)))
    # Cavetto leaves: vertical ribs carved into the gorge.
    for k in range(23):
        xx = -1.1 + 2.2 * (k + 0.5) / 23
        leaf = sweep("Leaf", "sandstone", [(xx, yc - 0.152, 2.81), (xx, yc - 0.16, 2.88), (xx, yc - 0.19, 2.95),
                                            (xx, yc - 0.24, 2.98)], [(-0.012, 0), (0, 0.006), (0.012, 0)], up=(0, -1, 0))
        body.append(leaf)
    body += winged_sun("gold", (0, yc - 0.21, 2.9), 0.9, 0.17, 0.01)
    # Inner rebate around the opening, where the veil hangs.
    for side in (-1, 1):
        body.append(rbox("Rebate", "sandstone", (side * 0.81, yc + 0.02, 1.29), (0.04, 0.12, 2.22), 0.008, 1))
    body.append(cylinder("Rod", "bronze", (-0.86, 0.72, 2.37), (0.86, 0.72, 2.37), 0.018, segments=16))
    for side in (-1, 1):
        body.append(sphere("Finial", "gold", (side * 0.86, 0.72, 2.37), (0.03, 0.03, 0.03), 16, 8))

    # The veil: a heavy velvet drape gathered on rings, falling in deep folds, with a gold hem and tassels.
    W, top, bottom = 1.6, 2.36, 0.2
    nx, nz = 64, 44

    def drape(x, z):
        t = (top - z) / (top - bottom)       # 0 at the rod, 1 at the hem
        amp = 0.026 + 0.008 * noise.noise(Vector((x * 2.3, 0.7, 0.2)))
        fold = amp * math.sin(x / W * TAU * 7.0 + 0.4 + 0.5 * math.sin(x * 3.1) * t) * (1.0 - 0.35 * t)
        fold += 0.018 * math.sin(x / W * TAU * 3.0 + 1.3 + t * 1.5) * t
        fold += 0.006 * noise.noise(Vector((x * 4, z * 2, 0.5)))
        return 0.72 + fold

    def hem_z(x):
        return bottom + 0.012 * math.sin(x * 9.0) + 0.008 * noise.noise(Vector((x * 5, 1.0, 0.0)))

    bm = bmesh.new()
    grid = []
    for j in range(nz + 1):
        row = []
        for i in range(nx + 1):
            x = -W / 2 + W * i / nx
            zb = hem_z(x)
            z = top - (top - zb) * j / nz
            # Gathered at the top: the cloth bunches toward each ring.
            gx = x - 0.012 * math.sin(x / W * TAU * 7.0) * max(0.0, 1 - j / 6)
            row.append(bm.verts.new((gx, drape(x, z), z)))
        grid.append(row)
    for j in range(nz):
        for i in range(nx):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    cloth = bm_obj("Cloth", bm, "velvet")
    mod = cloth.modifiers.new("thick", "SOLIDIFY")
    mod.thickness = 0.014
    mod.offset = 0
    select_only([cloth])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    veil = [cloth]
    # Gold hem band following the folds, on the front face.
    bm = bmesh.new()
    rows = []
    for j in range(3):
        row = []
        for i in range(nx + 1):
            x = -W / 2 + W * i / nx
            z = hem_z(x) + 0.01 + 0.03 * j
            row.append(bm.verts.new((x, drape(x, z) - 0.009, z)))
        rows.append(row)
    for j in range(2):
        for i in range(nx):
            bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
    hem = bm_obj("Hem", bm, "gold")
    m2 = hem.modifiers.new("thick", "SOLIDIFY")
    m2.thickness = 0.004
    select_only([hem])
    bpy.ops.object.modifier_apply(modifier=m2.name)
    veil.append(hem)
    for k in range(9):
        x = -0.72 + k * 0.18
        z = hem_z(x)
        y = drape(x, z)
        veil.append(sweep("Cord", "gold", [(x, y, z + 0.01), (x, y, z - 0.03)], circle_section(0.004, 6), up=(1, 0, 0)))
        veil.append(lathe2("Tassel", "gold", [(0, 0), (0.014, 0.005), (0.016, 0.03), (0.008, 0.045), (0, 0.05)], 12,
                           location=(x, y, z - 0.08)))
    # Rings on the rod.
    for k in range(8):
        x = -W / 2 + W * (k + 0.5) / 8 - 0.012 * math.sin((-W / 2 + W * (k + 0.5) / 8) / W * TAU * 7.0)
        rr = ring("VeilRing", "bronze", 0.03, 0, 0.006, 16, 6)
        rr.rotation_euler = (0, math.radians(90), 0)
        rr.location = (x, 0.72, 2.37)
        veil.append(rr)
    ship("prop_veil_door", [join("Body", body), join("Veil", veil, (0, 0.72, 1.3))])


# ----- 9. Archive cabinet full of scrolls -----

def build_archive():
    body = []
    rng = random.Random(9)
    yc, x0, x1, yf, yb = 0.5, -1.5, 1.5, 0.2, 0.8
    body.append(moulding("Plinth", "wood", 3.0, 0.6, [(0.02, 0.0), (0.02, 0.1), (0.008, 0.11), (0.012, 0.12), (0.0, 0.125)], (0, yc)))
    body.append(rbox("BackBoard", "wood", (0, yb - 0.025, 1.2), (3.0, 0.05, 2.2), 0.005, 1))
    for side in (-1, 1):
        body.append(rbox("Side", "wood", (side * 1.47, yc, 1.17), (0.06, 0.6, 2.1), 0.008, 2))
        # Frame-and-panel side: raised stiles around a sunk panel.
        for zz in (0.25, 2.1):
            body.append(rbox("SideRail", "wood", (side * 1.505, yc, zz), (0.012, 0.56, 0.06), 0.004, 1))
        for yy in (yf + 0.04, yb - 0.04):
            body.append(rbox("SideStile", "wood", (side * 1.505, yy, 1.17), (0.012, 0.06, 1.9), 0.004, 1))
    # Front stiles (posts) with bronze capitals and gilded reed fluting.
    for xs in (-1.46, -0.5, 0.5, 1.46):
        body.append(rbox("Stile", "wood", (xs, yf + 0.02, 1.17), (0.09 if abs(xs) > 1 else 0.07, 0.06, 2.1), 0.01, 2))
        for dx in (-0.015, 0.015):
            body.append(rbox("Flute", "gold", (xs + dx, yf - 0.012, 1.2), (0.008, 0.006, 1.6), 0.002, 1))
        body.append(rbox("StileCap", "bronze", (xs, yf + 0.01, 2.1), (0.1, 0.08, 0.06), 0.008, 2))
        body.append(rbox("StileFoot", "bronze", (xs, yf + 0.01, 0.16), (0.1, 0.08, 0.06), 0.008, 2))
        if abs(xs) < 1:
            body.append(rbox("Divider", "wood", (xs, yc + 0.03, 1.17), (0.04, 0.52, 2.1), 0.004, 1))
    # Shelves with gilded front lips.
    for zz in (0.5, 1.2, 1.9):
        body.append(rbox("Shelf", "wood", (0, yc, zz), (2.92, 0.56, 0.05), 0.006, 2))
        body.append(rbox("ShelfLip", "wood", (0, yf + 0.03, zz + 0.01), (2.88, 0.03, 0.08), 0.008, 2))
        body.append(rbox("ShelfInlay", "gold", (0, yf + 0.014, zz + 0.01), (2.86, 0.004, 0.014), 0.001, 1))
    # Bottom cupboard: three carved drawer fronts with bronze ring pulls.
    for k, xx in enumerate((-0.98, 0.0, 0.98)):
        body.append(rbox("Drawer", "wood", (xx, yf + 0.02, 0.31), (0.86, 0.04, 0.3), 0.012, 2))
        body.append(rbox("DrawerPanel", "wood", (xx, yf - 0.002, 0.31), (0.7, 0.01, 0.18), 0.006, 2))
        body += front_strip("gold", xx, yf - 0.008, 0.31, 0.56, 0.1, 90 + k, h=0.003, vertical=False)
        pull = ring("Pull", "bronze", 0.035, 0, 0.007, 16, 6)
        pull.rotation_euler = (math.radians(90), 0, 0)
        pull.location = (xx, yf - 0.02, 0.2)
        body.append(pull)
        body.append(sphere("PullBoss", "bronze", (xx, yf - 0.006, 0.235), (0.02, 0.012, 0.02), 12, 6))
    # Frieze rail, then a torus roll and a cavetto cornice on top.
    body.append(rbox("Frieze", "wood", (0, yf + 0.03, 2.17), (3.0, 0.06, 0.1), 0.008, 2))
    body += front_strip("gold", 0, yf - 0.001, 2.17, 2.7, 0.08, 99, h=0.003, vertical=False)
    body.append(cylinder("Roll", "gold", (-1.52, yf - 0.005, 2.225), (1.52, yf - 0.005, 2.225), 0.02, segments=12))
    body.append(moulding("Cornice", "wood", 3.0, 0.6, cavetto(2.225, 0.175, 0.09, 6), (0, yc)))
    body.append(moulding("CorniceBand", "gold", 3.0, 0.6, [(0.088, 2.385), (0.094, 2.388), (0.094, 2.398), (0.0, 2.4)], (0, yc)))

    # Scrolls: most lie with their rolled ends to the front, a few lengthwise, a few in clay cases.
    def scroll(cx, cy, cz, r, ln, axis):
        parts = [lathe2("Scroll", "papyrus", [(0, -ln / 2 + 0.006), (r * 0.5, -ln / 2 + 0.004), (r * 0.92, -ln / 2 + 0.002),
                                               (r, -ln / 2), (r, ln / 2), (r * 0.92, ln / 2 - 0.002),
                                               (r * 0.5, ln / 2 - 0.004), (0, ln / 2 - 0.006)], 8)]
        if rng.random() < 0.8:
            off = rng.uniform(-0.25, 0.25) * ln
            parts.append(cylinder("Tie", "linen_cloth", (0, 0, off - 0.01), (0, 0, off + 0.01), r + 0.003, segments=8))
        if rng.random() < 0.15:
            parts.append(sphere("Seal", "clay", (r + 0.004, 0, 0), (0.008, 0.014, 0.014), 8, 4))
        rot = Matrix.Rotation(math.radians(90), 4, "X") if axis == "Y" else Matrix.Rotation(math.radians(90), 4, "Y")
        spin = Matrix.Rotation(rng.uniform(0, TAU), 4, "Z")
        tilt = Matrix.Rotation(rng.uniform(-0.04, 0.04), 4, "X")
        return place(parts, Matrix.Translation((cx, cy, cz)) @ rot @ tilt @ spin)

    for zz in (0.525, 1.225, 1.925):
        for bay in (-0.98, 0.0, 0.98):
            left, right = bay - 0.44, bay + 0.44
            if rng.random() < 0.35:
                # A lengthwise pile at one end of the bay.
                for k in range(3):
                    r = rng.uniform(0.03, 0.04)
                    body += scroll(left + 0.2, yc - 0.12 + k * 0.085, zz + r, r, rng.uniform(0.3, 0.38), "X")
                left += 0.42
                body += scroll(left - 0.21, yc - 0.08, zz + 0.115, 0.035, 0.34, "X")
            # Ends-out rack: a bottom row and a staggered second row.
            row = []
            x = left
            while True:
                r = rng.uniform(0.032, 0.055)
                if x + 2 * r > right:
                    break
                row.append((x + r, r))
                x += 2 * r + 0.004
            for cx, r in row:
                ln = rng.uniform(0.32, 0.48)
                body += scroll(cx, yc - 0.27 + ln / 2 + rng.uniform(0, 0.04), zz + r, r, ln, "Y")
            for (ax, ar), (bx, br) in zip(row, row[1:]):
                if rng.random() < 0.7:
                    r = rng.uniform(0.03, 0.045)
                    ln = rng.uniform(0.3, 0.45)
                    cz = zz + max(ar, br) + r * 1.4
                    body += scroll((ax + bx) / 2, yc - 0.27 + ln / 2 + rng.uniform(0, 0.05), cz, r, ln, "Y")
            if rng.random() < 0.4:
                jx = right - 0.06
                body.append(lathe2("Case", "clay", [(0, 0), (0.045, 0), (0.05, 0.02), (0.05, 0.24), (0.054, 0.25),
                                                    (0.054, 0.27), (0, 0.27)], 16, location=(jx, yc + 0.12, zz + 0.025)))
    ship("prop_archive", [join("Body", body)])


# ----- 10. Shrine niche -----

def build_niche():
    body = []
    # Lapis back with a field of gold stars and a winged sun at the top.
    body.append(rbox("Back", "lapis", (0, 0.35, 1.6), (1.8, 0.1, 2.9), 0.006, 1))
    star = []
    for k in range(10):
        a = math.pi / 2 + TAU * k / 10
        r = 0.035 if k % 2 == 0 else 0.014
        star.append((math.cos(a) * r, math.sin(a) * r))
    rng = random.Random(3)
    for row in range(9):
        for col in range(7):
            x = -0.63 + col * 0.21 + (0.105 if row % 2 else 0)
            z = 0.55 + row * 0.24
            if abs(x) > 0.72:
                continue
            st = plate("Star", "gold", star, 0, 0.004)
            st.rotation_euler = (math.radians(90), 0, rng.uniform(-0.1, 0.1))
            st.location = (x, 0.3, z)
            body.append(st)
    body += winged_sun("gold", (0, 0.3, 2.78), 1.3, 0.26, 0.01)
    # Gold door posts with torus-roll edges and incised glyph columns.
    for side in (-1, 1):
        x = side * 0.9
        body.append(rbox("Post", "gold", (x, 0.08, 1.6), (0.18, 0.44, 2.7), 0.012, 2))
        body.append(cylinder("Roll", "gold", (side * 0.99, -0.14, 0.25), (side * 0.99, -0.14, 2.95), 0.025, segments=12))
        body += front_strip("gold", x, -0.14, 1.6, 2.4, 0.12, 70 + side, h=0.004)
    # Lintel, roll, cavetto cornice and uraeus frieze.
    body.append(rbox("Lintel", "gold", (0, 0.035, 3.05), (2.06, 0.53, 0.2), 0.012, 2))
    body.append(cylinder("RollTop", "gold", (-1.04, -0.235, 3.15), (1.04, -0.235, 3.15), 0.025, segments=12))
    body.append(moulding("Cornice", "gold", 2.06, 0.53, cavetto(3.15, 0.27, 0.12, 6), (0, 0.035)))
    for k in range(15):
        x = -0.98 + k * 0.14
        y0 = -0.27
        path = catmull([(x, y0 + 0.07, 3.42), (x, y0 + 0.02, 3.44), (x, y0 + 0.05, 3.5), (x, y0 + 0.03, 3.56), (x, y0, 3.58)], 4)
        rad = [0.022 - 0.008 * i / (len(path) - 1) for i in range(len(path))]
        body.append(sweep("Uraeus", "gold", path, circle_section(1.0, 6), up=(1, 0, 0), scales=rad))
        body.append(sphere("Hood", "gold", (x, y0 + 0.02, 3.56), (0.036, 0.012, 0.045), 12, 8))
        body.append(sphere("HoodInlay", "lapis", (x, y0 + 0.008, 3.555), (0.022, 0.006, 0.03), 10, 6))
        body.append(sphere("Head", "gold", (x, y0 - 0.005, 3.6), (0.014, 0.02, 0.012), 10, 6))
        body.append(cylinder("Sun", "gold", (x, y0 + 0.005, 3.63), (x, y0 + 0.015, 3.63), 0.018, segments=12))
    body.append(rbox("FriezeBase", "gold", (0, -0.24, 3.43), (2.1, 0.1, 0.025), 0.005, 1))
    # Carved base: plinth with a palace-facade (serekh) panelling and a gold bead on top.
    body.append(rbox("Base", "sandstone", (0, 0.1, 0.13), (2.2, 0.6, 0.26), 0.015, 2, 3, 0.005, 7, 3.0))
    for k in range(21):
        x = -1.0 + k * 0.1
        body.append(rbox("Recess", "sandstone", (x, -0.2, 0.13), (0.045 if k % 2 else 0.03, 0.02, 0.18), 0.004, 1))
    body.append(cylinder("BaseBead", "gold", (-1.1, -0.2, 0.255), (1.1, -0.2, 0.255), 0.015, segments=10))
    body.append(moulding("BaseFoot", "sandstone", 2.2, 0.6, [(0.03, 0.0), (0.03, 0.03), (0.015, 0.04), (0.0, 0.04)], (0, 0.1)))
    ship("prop_niche", [join("Body", body)])


# ----- 11. Ankh plinth -----

def build_ankh_base():
    body = []
    body.append(moulding("Foot", "basalt", 1.6, 0.8, [(0.02, 0.0), (0.02, 0.04), (0.01, 0.05), (0.0, 0.055), (-0.02, 0.06)]))
    block = rbox("Block", "basalt", (0, 0, 0.2), (1.54, 0.74, 0.28), 0.012, 2, 3, 0.003, 4, 4.0)
    top = moulding("Top", "basalt", 1.6, 0.8, [(-0.04, 0.33), (-0.01, 0.335), (0.0, 0.35), (0.0, 0.385), (-0.006, 0.395),
                                                (-0.02, 0.4)])
    sock = cylinder("SockCut", "basalt", (0, -0.12, 0.28), (0, -0.12, 0.45), 0.062, segments=32)
    cut(top, sock)
    body += [block, top]
    body.append(lathe2("SocketCollar", "bronze", [(0.062, 0.39), (0.062, 0.405), (0.075, 0.412), (0.09, 0.408), (0.095, 0.4),
                                                  (0.095, 0.398), (0.062, 0.398)], 40, location=(0, -0.12, 0), closed=True))
    body.append(cylinder("SocketFloor", "black", (0, -0.12, 0.33), (0, -0.12, 0.336), 0.062, segments=24))
    body += rivets("bronze_bright", [(math.cos(TAU * k / 6) * 0.083, -0.12 + math.sin(TAU * k / 6) * 0.083, 0.41) for k in range(6)], 0.006)
    # Inscription bands: a recessed frame on front and back with two gold-inlaid lines of glyphs.
    for face, sign in (("front", -1), ("back", 1)):
        y = sign * 0.372
        for zz in (0.27, 0.13):
            body.append(rbox("Rule", "gold", (0, y, zz + 0.06 * (1 if zz > 0.2 else -1)), (1.3, 0.008, 0.008), 0.002, 1))
        if sign < 0:
            body += front_strip("gold", 0, y, 0.245, 1.2, 0.09, 101, h=0.003, vertical=False, rules=False)
            body += front_strip("gold", 0, y, 0.155, 1.2, 0.09, 102, h=0.003, vertical=False, rules=False)
        else:
            parts = glyph_strip("gold", (0, y, 0.2), (-1, 0, 0), (0, 0, 1), 1.2, 0.1, 103, h=0.003, vertical=False, rules=False)
            body += parts
    for sign in (-1, 1):
        body += glyph_strip("gold", (sign * 0.772, 0, 0.2), (0, sign * 1, 0), (0, 0, 1), 0.5, 0.1, 110 + sign, h=0.003, vertical=False)
    # Bronze corner fittings: angle plates up each vertical edge, riveted.
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 0.772, sy * 0.372
            body.append(rbox("CornerA", "bronze", (cx - sx * 0.04, cy, 0.2), (0.1, 0.008, 0.26), 0.003, 1))
            body.append(rbox("CornerB", "bronze", (cx, cy - sy * 0.04, 0.2), (0.008, 0.1, 0.26), 0.003, 1))
            body += rivets("bronze_bright", [(cx - sx * 0.06, cy + sy * 0.005, z) for z in (0.1, 0.2, 0.3)] +
                           [(cx + sx * 0.005, cy - sy * 0.06, z) for z in (0.1, 0.2, 0.3)], 0.007)
    # Bronze lifting rings on the ends.
    for sx in (-1, 1):
        body.append(sphere("RingBoss", "bronze", (sx * 0.775, 0, 0.3), (0.012, 0.03, 0.03), 12, 6))
        rr = ring("LiftRing", "bronze", 0.045, 0, 0.009, 20, 6)
        rr.rotation_euler = (0, math.radians(90), 0)
        rr.location = (sx * 0.79, 0, 0.26)
        body.append(rr)
    ship("prop_ankh_base", [join("Body", body)])


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    builds = (build_mirror, build_sluice, build_ledge, build_dial, build_bell_frame, build_reed,
              build_tuning_plate, build_veil_door, build_archive, build_niche, build_ankh_base)
    for build in builds:
        if only and build.__name__[6:] not in only:
            continue
        print("Building", build.__name__)
        build()
    print("Props B exported")
