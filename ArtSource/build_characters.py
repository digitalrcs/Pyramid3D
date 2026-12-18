# build_characters.py
# Detailed character models: the mummy, the Anubis boss and the player,
# Oklahoma Smith. Reuses the helpers from build_models.py. Run it from the
# Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_characters.py
#
# Conventions match build_models.py: Z up, metres, characters stand on Z = 0
# and face Blender -Y. Each character is six objects (Torso, Head, ArmL, ArmR,
# LegL, LegR) whose origins sit at the joints so the game can swing them.
# Left is the Blender -X side.
#
# How the bodies are made: a limb or torso is a "surface", a function
# surf(u, a) that returns a point on the skin. u runs along the body part
# (0 to 1) and a is the angle around it (a = 90 degrees is the front). The
# same function is used to build the skin mesh (loft), to lay bandage strips
# and clothing on top of it (strip_on, shell), so everything hugs the
# sculpted shape (ribs, muscles) underneath.

import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models
from build_models import *
from mathutils import Matrix, Vector, noise

import math
import random

import bmesh
import bpy

TAU = 2 * math.pi
FRONT = math.pi / 2

# New materials for skin and clothing (Unity's Art.Named needs matching entries).
build_models.COLOURS.update({
    "skin": (0.72, 0.52, 0.38), "mummy_skin": (0.23, 0.16, 0.10), "hair": (0.09, 0.06, 0.04),
    "khaki": (0.71, 0.64, 0.47), "olive": (0.33, 0.36, 0.20), "tan_cloth": (0.66, 0.53, 0.36),
    "leather": (0.40, 0.24, 0.13), "red_cloth": (0.62, 0.10, 0.08), "canvas": (0.56, 0.50, 0.36),
    "felt": (0.78, 0.68, 0.50), "bone": (0.80, 0.74, 0.60),
    "jackal": (0.06, 0.055, 0.05), "w_gold": (1.0, 0.78, 0.36),
})


# ----- Small maths helpers -----

def bump(x, centre, width):
    """A smooth hill: 1 at centre, fading to 0 about 'width' away."""
    return math.exp(-((x - centre) / width) ** 2)


def angle_diff(a, b):
    """Signed difference between two angles, in -pi..pi."""
    return (a - b + math.pi) % TAU - math.pi


def ellipse(rx, ry, a, n=2.0):
    """Distance from the centre to a (super)ellipse edge in direction a. n > 2 is boxier."""
    c, s = abs(math.cos(a)), abs(math.sin(a))
    return 1.0 / ((c / rx) ** n + (s / ry) ** n) ** (1.0 / n)


def table(rows, u):
    """Smoothly interpolates rows of (u, value, value, ...) at u (Catmull-Rom between rows)."""
    if u <= rows[0][0]:
        return rows[0][1:]
    if u >= rows[-1][0]:
        return rows[-1][1:]
    k = 0
    while rows[k + 1][0] < u:
        k += 1
    r0, r1, r2, r3 = rows[max(k - 1, 0)], rows[k], rows[k + 1], rows[min(k + 2, len(rows) - 1)]
    t = (u - r1[0]) / (r2[0] - r1[0])
    out = []
    for i in range(1, len(r1)):
        p0, p1, p2, p3 = r0[i], r1[i], r2[i], r3[i]
        out.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return tuple(out)


def by_height(rows, z0, z1):
    """Converts table rows keyed by height z into rows keyed by u (0 at z0, 1 at z1)."""
    return [((r[0] - z0) / (z1 - z0),) + tuple(r[1:]) for r in rows]


def nz(x, y=0.0, z=0.0):
    return noise.noise(Vector((x, y, z)))


# ----- Paths and surfaces -----

def smooth_path(points, samples=64):
    """A smooth curve through the points, resampled into evenly spaced steps."""
    pts = [Vector(p) for p in points]
    if len(pts) == 2:
        pts = [pts[0], pts[0].lerp(pts[1], 0.5), pts[1]]
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    dense = []
    for k in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[k - 1], ext[k], ext[k + 1], ext[k + 2]
        for s in range(20):
            t = s / 20
            dense.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    dense.append(pts[-1])
    lengths = [0.0]
    for a, b in zip(dense, dense[1:]):
        lengths.append(lengths[-1] + (b - a).length)
    total = lengths[-1]
    out, j = [], 0
    for i in range(samples):
        target = total * i / (samples - 1)
        while j < len(dense) - 2 and lengths[j + 1] < target:
            j += 1
        seg = lengths[j + 1] - lengths[j]
        f = (target - lengths[j]) / seg if seg > 0 else 0
        out.append(dense[j].lerp(dense[j + 1], min(1.0, max(0.0, f))))
    return out, total


def spine(points, ref=(1, 0, 0), samples=96):
    """A centre line with a frame at each step: (point, tangent, side, front).
    side is 'ref' made square to the line; front = tangent x side."""
    pts, length = smooth_path(points, samples)
    ref = Vector(ref).normalized()
    frames = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        r = ref if abs(t.dot(ref)) < 0.95 else Vector((0, 1, 0))
        side = (r - t * t.dot(r)).normalized()
        frames.append((p, t, side, t.cross(side).normalized()))
    return {"frames": frames, "length": length}


def spine_frame(sp, u):
    f = sp["frames"]
    x = max(0.0, min(1.0, u)) * (len(f) - 1)
    i = min(int(x), len(f) - 2)
    k = x - i
    a, b = f[i], f[i + 1]
    return (a[0].lerp(b[0], k), a[1].lerp(b[1], k).normalized(),
            a[2].lerp(b[2], k).normalized(), a[3].lerp(b[3], k).normalized())


def tube_surface(sp, radius):
    """A limb or torso around a spine. radius(u, a) gives the distance from the centre line."""
    def surf(u, a):
        p, t, s, f = spine_frame(sp, u)
        return p + (s * math.cos(a) + f * math.sin(a)) * radius(u, a), p
    surf.length = sp["length"]
    return surf


def head_surface(centre, rx, ry, rz, shape, phi0=-1.4, phi1=1.5):
    """An egg-shaped head. shape(z, da, cp) pushes the skin out (+) or in (-), where z is the
    height above the centre, da the angle from straight ahead and cp fades toward the poles."""
    c = Vector(centre)

    def surf(u, a):
        phi = phi0 + (phi1 - phi0) * u
        cp = math.cos(phi)
        d = Vector((-math.cos(a) * cp * rx, -math.sin(a) * cp * ry, math.sin(phi) * rz))
        radial = d.normalized() if d.length > 1e-9 else Vector((0, 0, 1))
        return c + d + radial * shape(math.sin(phi) * rz, angle_diff(a, FRONT), cp), c

    surf.length = rz * (phi1 - phi0)
    surf.u_of_z = lambda z: (math.asin(max(-1, min(1, z / rz))) - phi0) / (phi1 - phi0)
    return surf


def lathe_surface(centre, profile, sx=1.0, sy=1.0, shape=None):
    """A turned shape from (radius, height) rows, stretched by sx/sy; shape(u, a) adds to the radius."""
    def surf(u, a):
        r, z = table([(i / (len(profile) - 1),) + tuple(p) for i, p in enumerate(profile)], u)
        if shape:
            r += shape(u, a)
        cen = Vector((centre[0], centre[1], z))
        return cen + Vector((-math.cos(a) * r * sx, -math.sin(a) * r * sy, 0)), cen
    surf.length = sum(abs(profile[i + 1][1] - profile[i][1]) + abs(profile[i + 1][0] - profile[i][0]) for i in range(len(profile) - 1))
    return surf


def clamp_floor(surf, zmin):
    """Flattens a surface where it would dip below zmin (used for soles)."""
    def flat(u, a):
        p, c = surf(u, a)
        return Vector((p.x, p.y, max(p.z, zmin))), c
    flat.length = surf.length
    return flat


def surface_normal(surf, u, a, eps=1e-3):
    p, c = surf(u, a)
    du = surf(min(1.0, u + eps), a)[0] - surf(max(0.0, u - eps), a)[0]
    da = surf(u, a + eps)[0] - surf(u, a - eps)[0]
    n = du.cross(da)
    if n.length < 1e-10:
        n = p - c
    if n.length < 1e-10:
        n = Vector((0, 0, 1))
    n.normalize()
    if n.dot(p - c) < 0:
        n = -n
    return p, n


# ----- Mesh builders -----

def resmooth(obj):
    for poly in obj.data.polygons:
        poly.use_smooth = True
    obj.data.set_sharp_from_angle(angle=math.radians(50))
    return obj


def add_materials(obj, names):
    for name in names:
        obj.data.materials.append(material(name))


def subdivide(obj, levels=1):
    """Applies a subdivision-surface modifier (rounder, denser mesh)."""
    mod = obj.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = levels
    mod.render_levels = levels
    select_only([obj])
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return resmooth(obj)


def roughen(obj, amount, scale=10.0, seed=0.0):
    """Pushes each vertex in or out along its normal by smooth noise, so surfaces look organic."""
    mesh = obj.data
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    moves = [v.normal * (amount * noise.noise(v.co * scale + off)) for v in mesh.vertices]
    for v, m in zip(mesh.vertices, moves):
        v.co += m
    mesh.update()
    return obj


def fan(bm, ring, centre, mat_index=0):
    mid = bm.verts.new(centre)
    for j in range(len(ring)):
        f = bm.faces.new((ring[j], ring[(j + 1) % len(ring)], mid))
        f.material_index = mat_index


def loft(name, mat, surf, nu, na, u0=0.0, u1=1.0, caps=(True, True), subdiv=0, rough=0.0, rough_scale=10.0,
         mats=None, mat_fn=None, seed=0.0):
    """Skins a surface with a grid of nu x na quads. mat_fn(u, a) picks an index into [mat] + mats."""
    bm = bmesh.new()
    keep = bm.faces.layers.int.new("keep_material")
    rows = []
    for i in range(nu + 1):
        u = u0 + (u1 - u0) * i / nu
        rows.append([bm.verts.new(surf(u, TAU * j / na)[0]) for j in range(na)])
    for i in range(nu):
        for j in range(na):
            f = bm.faces.new((rows[i][j], rows[i][(j + 1) % na], rows[i + 1][(j + 1) % na], rows[i + 1][j]))
            if mat_fn:
                f[keep] = mat_fn(u0 + (u1 - u0) * (i + 0.5) / nu, TAU * (j + 0.5) / na)
    if caps[0]:
        fan(bm, rows[0], surf(u0, 0)[1], mat_fn(u0, 0) if mat_fn else 0)
    if caps[1]:
        fan(bm, rows[-1], surf(u1, 0)[1], mat_fn(u1, 0) if mat_fn else 0)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    obj = finish(mesh_object(name, bm), mat)
    if mats:
        add_materials(obj, mats)
    # Version 2.8: finish() clears the material list, which also reset every face to the first
    # material, so the mummy's skin, the skull's dark sockets and Anubis's mouth were lost.
    # The choice was kept in a face layer and is put back here.
    chosen = obj.data.attributes.get("keep_material")
    if chosen is not None:
        if mat_fn:
            for poly in obj.data.polygons:
                poly.material_index = chosen.data[poly.index].value
        obj.data.attributes.remove(chosen)
    if subdiv:
        subdivide(obj, subdiv)
    if rough:
        roughen(obj, rough, rough_scale, seed)
    return obj


def thick_patch(name, mat, inner, outer, wrap=False):
    """A closed slab between two matching grids of points [row][column]."""
    bm = bmesh.new()
    I = [[bm.verts.new(p) for p in row] for row in inner]
    O = [[bm.verts.new(p) for p in row] for row in outer]
    nr, nc = len(inner), len(inner[0])
    cols = nc if wrap else nc - 1
    for i in range(nr - 1):
        for j in range(cols):
            j2 = (j + 1) % nc
            bm.faces.new((O[i][j], O[i][j2], O[i + 1][j2], O[i + 1][j]))
            bm.faces.new((I[i][j], I[i + 1][j], I[i + 1][j2], I[i][j2]))
    for i in (0, nr - 1):
        for j in range(cols):
            j2 = (j + 1) % nc
            bm.faces.new((I[i][j], I[i][j2], O[i][j2], O[i][j]))
    if not wrap:
        for j in (0, nc - 1):
            for i in range(nr - 1):
                bm.faces.new((I[i][j], O[i][j], O[i + 1][j], I[i + 1][j]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), mat)


def shell(name, mat, surf, u0, u1, a0, a1, offset=0.004, thick=0.006, nu=8, na=24, rough=0.0):
    """A layer of cloth, metal or hair lying on a surface between u0..u1 and a0..a1.
    u0/u1 may be functions of a, offset may be a function of (u, a). a1 - a0 = 2*pi wraps all round."""
    wrap = abs((a1 - a0) - TAU) < 1e-6
    cols = na if wrap else na + 1
    inner, outer = [], []
    for i in range(nu + 1):
        ri, ro = [], []
        for j in range(cols):
            a = a0 + (a1 - a0) * j / na
            lo = u0(a) if callable(u0) else u0
            hi = u1(a) if callable(u1) else u1
            u = lo + (hi - lo) * i / nu
            p, n = surface_normal(surf, u, a)
            o = offset(u, a) if callable(offset) else offset
            if rough:
                o += rough * nz(p.x * 40, p.y * 40, p.z * 40)
            ri.append(p + n * o)
            ro.append(p + n * (o + thick))
        inner.append(ri)
        outer.append(ro)
    return thick_patch(name, mat, inner, outer, wrap)


def ribbon(name, mat, centres, normals, widths, thick, dome=False):
    """A flat strip through centres, lying in the plane square to normals (dome=True rounds it across)."""
    inner, outer = [], []
    n = len(centres)
    for k in range(n):
        d = centres[min(k + 1, n - 1)] - centres[max(k - 1, 0)]
        b = normals[k].cross(d)
        b = b.normalized() if b.length > 1e-9 else Vector((1, 0, 0))
        w = widths[k] / 2
        c, nn = centres[k], normals[k]
        if dome:
            inner.append([c - b * w, c, c + b * w])
            outer.append([c - b * w + nn * thick * 0.35, c + nn * thick, c + b * w + nn * thick * 0.35])
        else:
            inner.append([c - b * w, c + b * w])
            outer.append([c - b * w + nn * thick, c + b * w + nn * thick])
    return thick_patch(name, mat, inner, outer)


def strip_on(name, mat, surf, u0, u1, a0, a1, width, thick=0.005, offset=0.002, wobble=0.15, seed=0, per_turn=18, dome=False):
    """A linen strip lying on a surface along a straight line in (u, a), e.g. a spiral round a limb."""
    turns = abs(a1 - a0) / TAU
    steps = max(6, int(turns * per_turn + abs(u1 - u0) * surf.length * 40))
    centres, normals, widths = [], [], []
    for k in range(steps + 1):
        t = k / steps
        p, n = surface_normal(surf, u0 + (u1 - u0) * t, a0 + (a1 - a0) * t)
        lift = offset + 0.0015 * (1 + nz(k * 0.45, seed * 1.3, 2.0))
        centres.append(p + n * lift)
        normals.append(n)
        widths.append(width * (1 + wobble * nz(k * 0.37, seed, 0.5)))
    return ribbon(name, mat, centres, normals, widths, thick, dome)


def hanging_strip(name, mat, points, facing, width, thick=0.004, seed=0):
    """A loose, torn strip of linen hanging along a curve, its flat side toward 'facing'."""
    path, _ = smooth_path(points, 18)
    facing = Vector(facing).normalized()
    widths = []
    for k in range(len(path)):
        t = k / (len(path) - 1)
        torn = 1.0 - 0.55 * t ** 2 + 0.25 * t * nz(k * 0.9, seed, 1.0)
        widths.append(width * max(0.25, torn))
    for k in range(len(path)):
        path[k] = path[k] + facing * (0.006 * nz(k * 0.5, seed, 3.0))
    return ribbon(name, mat, path, [facing] * len(path), widths, thick, True)


def rounded_box(name, mat, centre, size, bevel=0.01, rotation=(0, 0, 0)):
    """A bevelled box built at its real size (so it can be roughened), turned by rotation (degrees)."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect="EDGES")
    rot = Matrix.Rotation(math.radians(rotation[2]), 3, "Z") @ Matrix.Rotation(math.radians(rotation[1]), 3, "Y") @ \
        Matrix.Rotation(math.radians(rotation[0]), 3, "X")
    for v in bm.verts:
        v.co = rot @ v.co + Vector(centre)
    obj = finish(mesh_object(name, bm), mat)
    return obj


def blob(name, mat, centre, radii, rotation=(0, 0, 0), rough=0.0, segments=16, rings=10):
    """An ellipsoid built at real size (so it can be roughened), turned by rotation (degrees)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    rot = Matrix.Rotation(math.radians(rotation[2]), 3, "Z") @ Matrix.Rotation(math.radians(rotation[1]), 3, "Y") @         Matrix.Rotation(math.radians(rotation[0]), 3, "X")
    for v in bm.verts:
        v.co = rot @ Vector((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2])) + Vector(centre)
    obj = finish(mesh_object(name, bm), mat)
    if rough:
        roughen(obj, rough, 40 / max(radii))
    return obj


def bone(name, mat, points, radii_rows, segments=10, nu=16, ref=(1, 0, 0), rough=0.0008):
    """A bone along points: radii_rows are (u, radius) rows, thick at the ends and thin in the shaft."""
    sp = spine(points, ref=ref, samples=48)
    surf = tube_surface(sp, lambda u, a: table(radii_rows, u)[0] * (1 + 0.08 * nz(u * 9, a, 1.0)))
    return loft(name, mat, surf, nu, segments, rough=rough, rough_scale=60)


def disc_on(name, mat, point, normal, radius, depth, segments=16):
    """A short cylinder standing out from a surface (buttons, rivets, compass case)."""
    p, n = Vector(point), Vector(normal).normalized()
    return cylinder(name, mat, p - n * depth * 0.2, p + n * depth, radius, segments=segments)


# ----- Hands and feet -----

def hand_matrix(wrist_to_elbow, dorsal, mirror=False):
    """Frame for hand(): local Z runs back up the arm, local X out of the back of the hand,
    the thumb on local -Y. Left hands are mirrored so their thumbs land on the correct side."""
    z = Vector(wrist_to_elbow).normalized()
    x = Vector(dorsal)
    x = (x - z * z.dot(x)).normalized()
    y = z.cross(x)
    if mirror:
        y = -y
    return Matrix((x, y, z)).transposed()


def hand(prefix, mat, wrist, M, size=1.0, curl=(0.3, 0.4, 0.3), thumb_curl=0.25, spread=0.07,
         length=1.0, thin=1.0, tip_mat=None, rough=0.0012):
    """A hand at 'wrist': palm, four fingers with three joints each and a thumb.
    curl bends each finger joint toward the palm (radians). Returns (parts, palm surface, grip point)."""
    W = Vector(wrist)
    sgn = 1 if M.determinant() > 0 else -1
    Y = M @ Vector((0, 1, 0))

    def w(v):
        return W + M @ (Vector(v) * size)

    parts = []
    palm_sp = spine([w((0.0, 0, 0.015)), w((0.003, 0, -0.045)), w((0.0, 0.002, -0.088))], ref=Y)

    def palm_r(u, a):
        r = ellipse((0.033 + 0.009 * u) * size * thin, (0.0165 - 0.004 * u) * size * min(1.0, thin * 1.15), a, 2.6)
        dorsal = max(0.0, math.sin(a) * sgn)
        palmar = max(0.0, -math.sin(a) * sgn)
        r += 0.003 * size * dorsal * bump(u, 0.95, 0.1)                                   # knuckles
        r += 0.006 * size * palmar * bump(u, 0.35, 0.25) * max(0.0, -math.cos(a))        # thumb pad
        return r

    palm = tube_surface(palm_sp, palm_r)
    parts.append(loft(prefix + "Palm", mat, palm, 10, 16, rough=rough, rough_scale=60))

    fingers = [(-0.025, -0.086, (0.043, 0.026, 0.021), 0.0088),   # index (thumb side)
               (-0.008, -0.090, (0.048, 0.029, 0.022), 0.0091),   # middle
               (0.009, -0.087, (0.045, 0.027, 0.021), 0.0085),    # ring
               (0.025, -0.080, (0.035, 0.021, 0.018), 0.0075)]    # little
    grip_pts = []
    for k, (fy, fz, lens, rad) in enumerate(fingers):
        d = Vector((0, (k - 1.5) * spread, -1)).normalized()
        p = Vector((0.0, fy, fz))
        pts = [p + Vector((0, 0, 0.02)), p]
        for L, c in zip(lens, curl):
            d = Matrix.Rotation(c, 3, "Y") @ d
            p = p + d * L * length
            pts.append(p)
        if k == 1:
            grip_pts = pts[1:4]

        def finger_r(u, a, rad=rad):
            f = 1.0 - 0.22 * u + 0.06 * (bump(u, 0.45, 0.05) + bump(u, 0.75, 0.05))   # knuckles
            if u > 0.88:
                f *= 0.4 + 0.6 * math.sqrt(max(0.0, 1 - ((u - 0.88) / 0.12) ** 2))      # rounded tip
            return ellipse(rad * size * thin, rad * size * 0.88 * min(1.0, thin * 1.15), a) * f

        sp = spine([w(q) for q in pts], ref=Y, samples=40)
        fn = (lambda u, a: 1 if u > 0.55 else 0) if tip_mat else None
        surf = tube_surface(sp, finger_r)
        parts.append(loft(prefix + "Finger%d" % k, mat, surf, 12, 8, mats=[tip_mat] if tip_mat else None, mat_fn=fn))

    # Thumb: from the heel of the palm, angled forward and across.
    tb = Vector((-0.004, -0.028, -0.022))
    d = Vector((-0.35, -0.6, -0.72)).normalized()
    axis = d.cross(Vector((-0.8, 0.5, 0))).normalized()
    pts = [tb + Vector((0.004, 0.012, 0.02)), tb]
    p = tb
    for L in (0.036, 0.03, 0.025):
        d = Matrix.Rotation(thumb_curl, 3, axis) @ d
        p = p + d * L * length
        pts.append(p)
    sp = spine([w(q) for q in pts], ref=Y, samples=40)
    surf = tube_surface(sp, lambda u, a: 0.0105 * size * thin * (1 - 0.2 * u) *
                        ((0.4 + 0.6 * math.sqrt(max(0.0, 1 - ((u - 0.88) / 0.12) ** 2))) if u > 0.88 else 1.0))
    parts.append(loft(prefix + "Thumb", mat, surf, 12, 8, mats=[tip_mat] if tip_mat else None,
                      mat_fn=(lambda u, a: 1 if u > 0.6 else 0) if tip_mat else None))

    # The grip point: middle of the space the curled middle finger wraps around.
    g = (grip_pts[0] + grip_pts[1] + grip_pts[2]) / 3
    g = Vector((g.x - 0.012, g.y, g.z))
    return parts, palm, w(g)


def foot_surface(heel, toe, rx_rows, ry_rows, floor):
    """A foot running from heel to toe (pointing -Y), flattened underneath at 'floor'."""
    mid = Vector(heel).lerp(Vector(toe), 0.5)
    mid.z += 0.012
    sp = spine([heel, mid, toe], ref=(1, 0, 0), samples=40)

    def r(u, a):
        rx, = table(rx_rows, u)
        ry, = table(ry_rows, u)
        return ellipse(rx, ry, a, 2.4)
    return clamp_floor(tube_surface(sp, r), floor)


# ----- Version 2.8: texture wrapping for skin, bone and fur -----

# Metres covered by one repeat of each creature texture. Faces of other materials keep
# the UVs they already have.
CREATURE_TILE = {"bone": 0.16, "mummy_skin": 0.14, "jackal": 0.22, "bandage_dark": 0.14, "w_gold": 0.2}
# Fur strands run down the body, so jackal's texture runs vertically; the others run across.
UPRIGHT = {"jackal"}


def creature_uv(obj):
    """Projects each skin, bone or fur face from the side it faces most, in metres, so the
    pores and wrinkles are the same size all over the body."""
    bpy.context.view_layer.update()
    matrix = obj.matrix_world.copy()
    normal_matrix = matrix.inverted_safe().transposed().to_3x3()
    names = [slot.material.name.split(".")[0] if slot.material else "" for slot in obj.material_slots]
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        name = names[face.material_index] if face.material_index < len(names) else ""
        if name not in CREATURE_TILE:
            continue
        n = normal_matrix @ face.normal
        facing = max(range(3), key=lambda k: abs(n[k]))
        plane = [k for k in range(3) if k != facing]
        if name in UPRIGHT:
            u_axis = 2 if 2 in plane else plane[0]
        else:
            u_axis = plane[0] if plane[0] != 2 else plane[1]
        v_axis = plane[1] if u_axis == plane[0] else plane[0]
        scale = 1.0 / CREATURE_TILE[name]
        for loop in face.loops:
            p = matrix @ loop.vert.co
            loop[layer].uv = (p[u_axis] * scale, p[v_axis] * scale)
    bm.to_mesh(obj.data)
    bm.free()


# ----- Faces -----

def face_shape(gaunt=0.0, nose=1.0, chin=1.0, brow=1.0):
    """Sculpts a face onto head_surface: brow, eye sockets, nose, cheekbones, mouth, jaw and chin.
    gaunt (0..1) sinks the cheeks, temples and eyes for the mummy."""
    def shape(z, da, cp):
        ad = abs(da)
        s = 0.0
        s += 0.010 * brow * bump(z, 0.026, 0.012) * bump(da, 0, 0.55)                                 # brow ridge
        s -= (0.010 + 0.012 * gaunt) * bump(z, 0.002, 0.016) * bump(ad, 0.36, 0.13)                    # eye sockets
        t = max(0.0, min(1.0, (0.004 - z) / 0.05))
        s += nose * (0.006 + 0.022 * t) * bump(da, 0, 0.075 + 0.04 * t) * bump(z, -0.022, 0.03)          # nose
        s += 0.006 * nose * bump(z, -0.044, 0.008) * (bump(da, 0.1, 0.05) + bump(da, -0.1, 0.05))        # nostrils
        s += 0.009 * bump(z, -0.016, 0.014) * bump(ad, 0.72, 0.2)                                       # cheekbones
        s -= 0.016 * gaunt * bump(z, -0.05, 0.025) * bump(ad, 0.78, 0.25)                               # sunken cheeks
        s -= 0.009 * gaunt * bump(z, 0.03, 0.02) * bump(ad, 1.2, 0.2)                                   # temples
        s += (0.005 - 0.004 * gaunt) * bump(z, -0.062, 0.008) * bump(da, 0, 0.3)                        # upper lip
        s -= 0.003 * bump(z, -0.069, 0.003) * bump(da, 0, 0.3)                                          # mouth line
        s += (0.004 - 0.003 * gaunt) * bump(z, -0.076, 0.007) * bump(da, 0, 0.26)                       # lower lip
        s += 0.012 * chin * bump(z, -0.098, 0.016) * bump(da, 0, 0.32)                                  # chin
        s += 0.007 * chin * bump(z, -0.085, 0.02) * bump(ad, 1.25, 0.25)                                # jaw angle
        s -= 0.010 * bump(z, -0.1, 0.03) * bump(ad, 0.8, 0.3)                                           # under the jaw line
        s += 0.012 * bump(ad, math.pi, 0.9) * bump(z, 0.03, 0.06)                                       # back of the skull
        return s * min(1.0, cp * 2.5)
    return shape


# ----- Body part generators shared by the characters -----

def wrap_limb(prefix, surf, u0, u1, count, width=(0.04, 0.055), turns=(0.9, 1.5), mats=("bandage", "bandage", "bandage", "bandage_dark"),
              thick=0.0045, offset=0.002, overlap=1.25):
    """Many overlapping linen strips spiralling round a limb, each with its own tilt and start angle."""
    parts = []
    span = u1 - u0
    for i in range(count):
        w = random.uniform(*width)
        tr = random.uniform(*turns)
        du = tr * w * random.uniform(0.95, 1.35) / surf.length
        c = u0 + span * (i + 0.5) / count + random.uniform(-0.35, 0.35) * span / count
        lo, hi = max(u0, c - du * overlap / 2), min(u1, c + du * overlap / 2)
        a0 = random.uniform(0, TAU)
        direction = random.choice((-1, 1))
        parts.append(strip_on("%s%d" % (prefix, i), random.choice(mats), surf, lo, hi, a0, a0 + direction * tr * TAU, w,
                              thick, offset + 0.0022 * (i % 3), seed=i * 7.3 + len(prefix)))
    return parts


def triangles(objects):
    return sum(len(p.vertices) - 2 for obj in objects for p in obj.data.polygons)


def report(filename, objects, grip=None):
    print("  %s: %d triangles" % (filename, triangles(objects)))
    for obj in objects:
        print("    %-6s origin (%.3f, %.3f, %.3f)  %6d tris" % (obj.name, obj.location.x, obj.location.y, obj.location.z, triangles([obj])))
    if grip:
        for label, (g, pivot, axis) in grip.items():
            off = Vector(g) - Vector(pivot)
            print("    GRIP %s: world (%.3f, %.3f, %.3f), offset from pivot (%.3f, %.3f, %.3f), grip axis (%.2f, %.2f, %.2f)" %
                  (label, g[0], g[1], g[2], off.x, off.y, off.z, axis[0], axis[1], axis[2]))


# ----- Egyptian regalia shared by the characters -----

def usekh(prefix, surf, low, top, bands=None, beads=40, offset=0.008, thick=0.012, na=48):
    """A broad collar: rings of gold and lapis lying on a torso surface between low(a) and top (u values),
    with a fringe of teardrop beads along the bottom edge."""
    bands = bands or [("gold", 0.0, 0.16), ("lapis", 0.16, 0.3), ("gold", 0.3, 0.44), ("lapis", 0.44, 0.58),
                      ("gold", 0.58, 0.72), ("jade", 0.72, 0.84), ("gold", 0.84, 1.0)]
    parts = []
    for i, (mat, f0, f1) in enumerate(bands):
        lo = lambda a, f=f0: low(a) + (top - low(a)) * f
        hi = lambda a, f=f1: low(a) + (top - low(a)) * f
        parts.append(shell("%sBand%d" % (prefix, i), mat, surf, lo, hi, 0, TAU, offset=offset + 0.002 * (i % 2), thick=thick, nu=1, na=na))
    for k in range(beads):
        a = TAU * k / beads
        p, n = surface_normal(surf, low(a) - 0.01, a)
        size = surf.length * 0.011
        parts.append(blob("%sBead%d" % (prefix, k), "gold" if k % 2 else "lapis", p + n * (offset + 0.006), (size * 0.6, size * 0.6, size), segments=6, rings=4))
    return parts


def striped_lappet(prefix, centre_top, centre_bottom, facing, across, width_top, width_bottom, stripes=8, thick=0.016, mats=("lapis", "gold")):
    """A striped cloth flap (nemes lappet, apron panel) hanging between two points."""
    parts = []
    facing, across = Vector(facing).normalized(), Vector(across).normalized()
    a, b = Vector(centre_top), Vector(centre_bottom)
    steps = (-1, -0.5, 0, 0.5, 1)
    for i in range(stripes):
        inner, outer = [], []
        for t in (i / stripes, (i + 1) / stripes):
            c = a.lerp(b, t) + facing * 0.012 * math.sin(t * math.pi)
            w = width_top + (width_bottom - width_top) * t
            row = [c + across * (w * s) for s in steps]
            inner.append(row)
            outer.append([p + facing * thick * (0.7 + 0.3 * math.cos(s * 1.2)) for p, s in zip(row, steps)])
        parts.append(thick_patch("%s%d" % (prefix, i), mats[i % len(mats)], inner, outer))
    return parts


# ----- The mummy -----

def build_mummy():
    """A tall, lean pharaoh's mummy: fully wrapped in linen, gold usekh collar, gold belt with a long front
    panel, a scarab circlet and glowing eyes. Arms hang a little away from the body (A-pose)."""
    random.seed(41)
    waist, neck = (0, 0, 1.0), (0, 0, 1.72)

    # Torso: an emaciated body (ribs, collarbones, sunken belly, knobbly spine), slightly hunched.
    z0, z1 = 0.86, 1.80
    rows = by_height([(0.86, 0.09, 0.07), (0.9, 0.14, 0.095), (0.95, 0.158, 0.102), (1.02, 0.148, 0.094),
                      (1.08, 0.125, 0.076), (1.15, 0.134, 0.086), (1.25, 0.152, 0.103), (1.35, 0.163, 0.108),
                      (1.44, 0.178, 0.108), (1.50, 0.233, 0.108), (1.55, 0.224, 0.096), (1.60, 0.125, 0.072),
                      (1.65, 0.062, 0.054), (1.70, 0.047, 0.048), (1.80, 0.045, 0.048)], z0, z1)
    torso_sp = spine([(0, 0.005, z0), (0, 0.01, 1.0), (0, 0.016, 1.2), (0, 0.0, 1.42), (0, -0.025, 1.6), (0, -0.045, 1.7),
                      (0, -0.055, z1)], ref=(-1, 0, 0))

    def torso_r(u, a):
        rx, ry = table(rows, u)
        r = ellipse(rx, ry, a, 2.3)
        z = z0 + u * (z1 - z0)
        fr = max(0.0, math.sin(a))
        da = angle_diff(a, FRONT)
        side = abs(math.cos(a))
        zz = z + 0.05 * fr
        ridge = (0.5 + 0.5 * math.cos(TAU * zz / 0.043)) ** 3
        r += 0.0075 * ridge * bump(z, 1.29, 0.12) * (side + 0.7 * fr) * (1 - bump(da, 0, 0.16)) * (1 if math.sin(a) > -0.4 else 0.3)   # ribs
        r -= 0.02 * fr * bump(z, 1.08, 0.045) * bump(da, 0, 0.8)                           # sunken belly
        r += 0.009 * bump(z, 1.505 + 0.02 * side, 0.011) * bump(abs(da), 0.55, 0.38) * fr   # collarbones
        back = angle_diff(a, -FRONT)
        r += 0.006 * bump(back, 0, 0.12) * (0.5 + 0.5 * math.cos(TAU * z / 0.036)) * bump(z, 1.3, 0.25)   # spine
        r += 0.014 * bump(abs(back), 0.55, 0.25) * bump(z, 1.42, 0.06)                     # shoulder blades
        r += 0.010 * bump(abs(da), 1.0, 0.25) * bump(z, 0.98, 0.03)                         # hip bones
        return r

    torso_surf = tube_surface(torso_sp, torso_r)
    uz = lambda z: (z - z0) / (z1 - z0)
    t = [loft("TorsoBody", "bandage_dark", torso_surf, 38, 26, rough=0.0025, rough_scale=35)]
    t += wrap_limb("TW", torso_surf, 0.02, 0.72, 14, width=(0.035, 0.070), turns=(0.8, 1.2), thick=0.005)
    t += wrap_limb("TN", torso_surf, 0.82, 0.99, 5, width=(0.03, 0.04), turns=(0.9, 1.3), thick=0.004)
    for i, (ua, ub, aa, ab) in enumerate(((0.72, 0.25, 0.2, FRONT + 1.3), (0.72, 0.24, math.pi - 0.2, FRONT - 1.4),
                                          (0.74, 0.3, -0.2, -FRONT - 1.2), (0.74, 0.28, math.pi + 0.2, -FRONT + 1.2))):
        t.append(strip_on("TX%d" % i, "bandage", torso_surf, ua, ub, aa, ab, 0.05, 0.005, 0.011, seed=50 + i))
    # Worn overlapping wrappings trail across the rib cage and shoulder girdle.
    for side in (-1, 1):
        t.append(blob("Clavicle", "bandage_dark", (.228 * side, 0, 1.53),
                      (.103, .069, .068), (0, side * 8, 0), segments=14, rings=8, rough=.002))
        for k in range(3):
            t.append(hanging_strip("Sling", "bandage" if k != 1 else "bandage_dark",
                [(.31 * side, -.019, 1.540 - .021 * k), (.22 * side, -.070, 1.548 - .029 * k),
                 (.142 * side, -.107, 1.512 - .035 * k), (.04 * side, -.133, 1.452 - .032 * k)],
                (.2 * side, -1, .21), .048, seed=15 * side + k))
    t.append(hanging_strip("ChestFray", "bandage", [(-.112, -.119, 1.43), (-.071, -.146, 1.35),
        (.042, -.155, 1.331), (.144, -.090, 1.37)], (0, -1, 0), .037, seed=94))
    t.append(hanging_strip("RibFray", "bandage_dark", [(.14, -.071, 1.35), (.138, -.095, 1.28),
        (.125, -.078, 1.19), (.167, -.053, 1.10)], (.53, -1, 0), .037, seed=86))
    # Gold usekh collar with lapis inlay.
    low = lambda a: uz(1.501 + 0.061 * abs(math.cos(a)) ** 2)
    t += usekh("Usekh", torso_surf, low, uz(1.63), beads=26, offset=0.017, thick=0.008, na=32,
               bands=[("gold", 0, 0.2), ("lapis", 0.2, 0.34), ("gold", 0.34, 0.52), ("lapis", 0.52, 0.66), ("gold", 0.66, 1.0)])
    # Gold belt with lapis studs, and the long front panel hanging from it.
    t.append(shell("Belt", "gold", torso_surf, uz(0.985), uz(1.045), 0, TAU, offset=0.014, thick=0.012, nu=2, na=48))
    for k in range(12):
        a = TAU * (k + 0.5) / 12
        t.append(shell("BeltStud%d" % k, "lapis", torso_surf, uz(1.0), uz(1.03), a - 0.1, a + 0.1, offset=0.026, thick=0.004, nu=1, na=2))
    p, n = surface_normal(torso_surf, uz(0.99), FRONT)
    top_c = p + n * 0.03
    bottom_c = Vector((0, top_c.y - 0.04, 0.52))
    t += striped_lappet("Panel", top_c, bottom_c, (0, -1, 0.05), (1, 0, 0), 0.055, 0.065, stripes=8, thick=0.009, mats=("bandage_dark", "lapis", "bandage_dark", "gold"))
    t.append(blob("PanelTip", "gold", bottom_c + Vector((0, -0.006, 0)), (0.07, 0.012, 0.018)))
    t.append(hanging_strip("LooseW1", "bandage", [(-0.15, -0.06, 1.0), (-0.17, -0.08, 0.88), (-0.16, -0.07, 0.76), (-0.18, -0.09, 0.66)],
                           (-0.4, -1, 0), 0.04, seed=1))
    t.append(hanging_strip("LooseW2", "bandage_dark", [(0.13, 0.08, 1.0), (0.15, 0.1, 0.9), (0.14, 0.12, 0.8)], (0.3, 1, 0), 0.035, seed=2))
    torso = join("Torso", t, waist)

    # The linen has slipped off a broad lower jaw. Sample rings by height so
    # the cheekbones, orbital rims and dental arch stay distinct in profile.
    head_rows = [(-.119, .023, .038, -.083), (-.109, .044, .057, -.088),
                 (-.094, .057, .067, -.082), (-.067, .067, .078, -.075),
                 (-.041, .073, .086, -.067), (-.014, .084, .093, -.064),
                 (.018, .084, .099, -.062), (.059, .087, .100, -.057),
                 (.095, .079, .084, -.055), (.123, .051, .061, -.053),
                 (.138, .009, .011, -.052)]
    u_of = lambda z: (z + .119) / .257

    def head_surf(u, a):
        z, d = .257 * u - .119, angle_diff(a, FRONT)
        x, y, shift = table(head_rows, z)
        j = abs(d)
        # Scaphoid temples and hollows below the high cheekbones.
        r = ellipse(x, y, a, 2.22)
        r -= .011 * bump(j, 1.14, .22) * bump(z, .02, .037)
        r += .012 * bump(j, .65, .25) * bump(z, -.018, .012)
        r -= .021 * bump(j, .77, .24) * bump(z, -.052, .027)
        r += .008 * bump(j, 1.20, .23) * bump(z, -.077, .017)
        r += .006 * bump(j, 0, .34) * bump(z, -.101, .010)
        # A furrowed brow over asymmetric eye sockets and a collapsed nose.
        r += .013 * bump(j, .35, .30) * bump(z, .016 + j * .020, .011)
        r -= .021 * bump(j, .37, .217) * bump(z, .001 + d * .003, .015)
        r += .016 * bump(d, -.014, .10) * bump(z, -.013, .029)
        r += .009 * bump(j, .125, .062) * bump(z, -.038, .009)
        r -= .010 * bump(j, .060, .050) * bump(z, -.041, .009)
        r += .004 * bump(j, .22 + max(0, -.035 - z) * 5.0, .042) * bump(z, -.052, .019)
        r -= .012 * bump(j, 0, .30) * bump(z, -.070, .010)
        c = Vector((0, shift, 1.87 + z))
        return c + Vector((-math.cos(a), -math.sin(a), 0)) * r, c

    head_surf.length = .257

    def face_window(u, a):
        z, d = .257 * u - .119, abs(angle_diff(a, FRONT))
        return 1 if d < 1.33 and -.11 < z < .062 else 0

    h = [loft("Skull", "bandage_dark", head_surf, 46, 64, mats=["mummy_skin"],
              mat_fn=face_window, rough=.0022, rough_scale=76)]
    # Use recessed, curved shadows instead of angular dark polygons around the eyes.
    h.append(blob("Mouth", "black", (0, -.143, 1.801), (.031, .008, .012),
                  (0, -4, 0), segments=14, rings=7))
    for k, sign in enumerate((-1, 1)):
        h.append(blob("Nostril", "black", (.0047 * sign, -.153, 1.829),
                      (.0049, .0049, .0087), (0, -17 * sign, 0), segments=9, rings=6))
        p = head_surf(u_of(.001), FRONT + sign * .37)[0]
        h.append(blob("Socket", "black", p + Vector((.001 * sign, -.001, 0)),
                      (.022, .009, .012), (0, -8 * sign, 15 * sign), segments=14, rings=7))
        h.append(blob("Eye%d" % k, "eye_glow", p + Vector((.001 * sign, -.0095, 0)),
                      (.0068, .0051, .0045), segments=10, rings=6))
        # The thin folded rims follow the eyelids instead of crossing the eyes.
        for rim in (-1, 1):
            points = []
            for i in range(10):
                f = i / 9
                z = .004 * f + rim * (.003 + .0075 * math.sin(f * math.pi))
                points.append(head_surf(u_of(z), FRONT + sign * (.163 + .412 * f))[0])
            h.append(ribbon("Lid", "mummy_skin", points, [Vector((0, -1, 0))] * 10,
                            [.004] * 10, .003, True))
    for k in range(9):
        if k in (1, 6):
            continue
        x = (k - 4) * .0065
        h.append(blob("Tooth", "ivory", (x, -.151 + 7 * x * x, 1.804 + .0015 * math.sin(k) - 7 * x * x),
                      (.0033, .0034, .0073 - .0012 * (k % 3)), (0, 7 * math.sin(k), 0), segments=7, rings=5))

    # Loose band below the torn cheek, tangled back on itself by the neck.
    h.append(hanging_strip("JawFray", "bandage_dark", [(-.084, -.089, 1.85), (-.067, -.129, 1.79),
        (-.019, -.148, 1.749), (.049, -.128, 1.748), (.079, -.105, 1.78)],
        (0, -1, -.17), .023, seed=83))
    # Uneven bindings below the jaw, connecting back to the crown behind the ears.
    for i in range(5):
        d = .84 + .14 * math.sin(i * 3.4)
        z = -.095 + .026 * i
        h.append(strip_on("Temple%d" % i, "bandage", head_surf, u_of(z), u_of(z + .025),
                          FRONT + d, FRONT + TAU - d, .036, .004, .003 + .002 * (i % 2),
                          wobble=.28, seed=24 + i, per_turn=24))
    h.append(strip_on("JawWrap", "bandage_dark", head_surf, u_of(-.114), u_of(-.103),
                      FRONT - 1.45, FRONT + TAU - 1.45, .020, .005, .005, seed=33, per_turn=28))
    for i in range(6):
        # Folded strips slope over one eyebrow and fray around the rear of the head.
        def lower(a):
            return u_of(.043 + .015 * i + (.013 - .0018 * i) * math.cos(a + 1.31 * i)
                        + .0028 * math.cos(5 * a + i))
        h.append(shell("CrownLinen%d" % i, "bandage_dark" if i == 2 else "bandage", head_surf,
                       lower, lambda a: min(.996, lower(a) + .097), 0, TAU,
                       offset=.004 + .002 * (i % 2), thick=.0038, nu=2, na=24, rough=.002))
    # A surviving funerary circlet, with lapis wings set into a gold scarab mount.
    h.append(shell("Fillet", "gold", head_surf, u_of(.061), u_of(.072), 0, TAU,
                   offset=.013, thick=.003, nu=1, na=32, rough=.0008))
    h.append(blob("ScarabMount", "gold", (0, -.171, 1.937), (.022, .008, .024), segments=12, rings=7))
    for sign in (-1, 1):
        h.append(blob("ScarabWing", "lapis", (sign * .008, -.177, 1.934),
                      (.007, .004, .015), (0, 5 * sign, 0), segments=9, rings=6))
        side = .088 * sign
        h.append(hanging_strip("HeadFray", "bandage", [(side * .90, -.121, 1.93), (side, -.094, 1.86),
                             (side * .97, -.09, 1.77), (side * .80, -.068, 1.687 + .045 * sign)],
                             (sign, -.88, .04), .032 - .007 * sign, seed=56 + sign))
    head = join("Head", h, neck)


    limbs, grips = [], {}
    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.31 * x, 0, 1.53)
        elbow = Vector((0.355 * x, 0.02, 1.25))
        wrist = Vector((0.41 * x, -0.015, 1.0))
        arm_sp = spine([(0.231 * x, 0.0, 1.547), (0.315 * x, 0.0, 1.51), elbow, wrist], ref=(1, 0, 0))
        arm_rows = [(0.0, 0.05, 0.05), (0.1, 0.070, 0.065), (0.3, 0.050, 0.045), (0.5, 0.036, 0.034), (0.58, 0.038, 0.035),
                    (0.75, 0.035, 0.031), (0.97, 0.026, 0.02), (1.0, 0.025, 0.019)]

        def arm_r(u, a, rows=arm_rows):
            rx, ry = table(rows, u)
            return ellipse(rx, ry, a) + 0.008 * bump(u, 0.5, 0.05) * max(0.0, -math.sin(a))   # bony elbow

        arm_surf = tube_surface(arm_sp, arm_r)
        arm = [loft("Arm" + side + "Base", "bandage_dark", arm_surf, 30, 16, rough=0.002, rough_scale=40)]
        arm += wrap_limb("AW" + side, arm_surf, 0.02, 0.98, 11, width=(0.030, 0.056), turns=(0.8, 1.25))
        M = hand_matrix(elbow - wrist, (x, 0, 0), mirror=(x < 0))
        hp, palm, grip = hand("H" + side, "bandage_dark", wrist, M, size=1.05, curl=(0.25, 0.4, 0.3), thumb_curl=0.25,
                              spread=0.08, length=1.2, thin=0.85, tip_mat="mummy_skin")
        arm += hp
        arm += wrap_limb("HW" + side, palm, 0.05, 0.9, 3, width=(0.03, 0.04), turns=(1.0, 1.3), thick=0.0035, offset=0.0015)
        arm.append(hanging_strip("Strip" + side, "bandage", [(0.36 * x, -0.035, 1.22), (0.37 * x, -0.045, 1.12), (0.36 * x, -0.04, 1.02),
                                                              (0.375 * x, -0.05, 0.94)], (0.2 * x, -1, 0), 0.03, seed=10 + x))
        if side == "R":
            grips["ArmR hand"] = (tuple(grip), shoulder, tuple(M @ Vector((0, 1, 0))))
        limbs.append(join("Arm" + side, arm, shoulder))

        hip = (0.12 * x, 0, 0.95)
        knee = (0.13 * x, -0.02, 0.5)
        ankle = (0.13 * x, 0.012, 0.085)
        leg_sp = spine([(0.112 * x, 0.0, 1.0), hip, knee, ankle], ref=(1, 0, 0))
        leg_rows = [(0.0, 0.068, 0.068), (0.1, 0.072, 0.075), (0.35, 0.058, 0.06), (0.5, 0.046, 0.049), (0.56, 0.049, 0.051),
                    (0.7, 0.048, 0.053), (0.92, 0.033, 0.035), (1.0, 0.032, 0.034)]

        def leg_r(u, a, rows=leg_rows):
            rx, ry = table(rows, u)
            return ellipse(rx, ry, a) + 0.012 * bump(u, 0.53, 0.04) * max(0.0, math.sin(a))   # kneecap

        leg_surf = tube_surface(leg_sp, leg_r)
        leg = [loft("Leg" + side + "Base", "bandage_dark", leg_surf, 34, 16, rough=0.002, rough_scale=40)]
        leg += wrap_limb("LW" + side, leg_surf, 0.03, 0.98, 12, width=(0.038, 0.069), turns=(0.9, 1.38))
        foot_surf = foot_surface((0.13 * x, 0.05, 0.05), (0.135 * x, -0.2, 0.03),
                                 [(0, 0.03), (0.2, 0.038), (0.6, 0.043), (0.85, 0.042), (1, 0.022)],
                                 [(0, 0.035), (0.2, 0.05), (0.6, 0.033), (0.85, 0.022), (1, 0.014)], 0.004)
        leg.append(loft("Foot" + side, "bandage_dark", foot_surf, 18, 14, rough=0.0015, rough_scale=40))
        leg += wrap_limb("FW" + side, foot_surf, 0.1, 0.95, 5, width=(0.04, 0.05), turns=(1.0, 1.2), thick=0.004)
        leg.append(hanging_strip("KneeStrip" + side, "bandage_dark", [(0.15 * x, -0.065, 0.55), (0.16 * x, -0.075, 0.45), (0.15 * x, -0.07, 0.36)],
                                 (0.3 * x, -1, 0), 0.03, seed=20 + x))
        limbs.append(join("Leg" + side, leg, hip))

    arm_l, leg_l, arm_r, leg_r = limbs
    objects = [torso, head, arm_l, arm_r, leg_l, leg_r]
    for obj in objects:
        creature_uv(obj)
    report("mummy", objects, grips)
    export("mummy", objects)


# ----- The skeleton warrior -----

def place_on_grip(name, parts, grip_local, grip_world, z_dir, x_hint, scale=1.0):
    """Joins a held item (built with its grip at grip_local, pointing up +Z) and turns it so that
    its +Z runs along z_dir and the grip lands on grip_world."""
    obj = join(name, parts, grip_local)
    z = Vector(z_dir).normalized()
    x = Vector(x_hint)
    x = (x - z * z.dot(x)).normalized()
    y = z.cross(x)
    rot = Matrix((x, y, z)).transposed().to_4x4()
    obj.matrix_world = Matrix.Translation(Vector(grip_world)) @ rot @ Matrix.Scale(scale, 4)
    return obj


def build_skeleton(remains=False):
    """An ancient Egyptian skeleton warrior: bones, rags of a linen kilt, a leather and bronze harness,
    a bronze khopesh in the right hand and a round shield on the left forearm."""
    import build_models_v2
    random.seed(71)
    waist, neck = (0, 0, 0.98), (0, 0, 1.58)
    B = "bone"

    t = []
    # Spine: a curved column of vertebrae from the sacrum to the skull.
    sp = spine([(0, 0.035, 0.95), (0, 0.005, 1.1), (0, 0.025, 1.25), (0, 0.06, 1.4), (0, 0.045, 1.52), (0, 0.015, 1.64)], ref=(-1, 0, 0), samples=80)
    for k in range(22):
        u = k / 21
        p, tn, s_, f = spine_frame(sp, u)
        size = 0.024 - 0.01 * u
        t.append(cylinder("Vert%d" % k, B, p - tn * 0.009, p + tn * 0.009, size, size * 0.95, segments=10))
        t.append(cylinder("Spine%d" % k, B, p - f * 0.01, p - f * (0.03 + 0.012 * (1 - u)) - tn * 0.012, 0.006, 0.003, segments=5))
    # Ribs: ten pairs curving from the spine round to the breastbone (the lowest pairs float free).
    for k in range(10):
        z = 1.47 - k * 0.028
        w = 0.085 + 0.07 * math.sin(min(1.0, (k + 1) / 7) * math.pi / 2)
        drop = 0.06 + 0.01 * k
        reach = 1.0 if k < 7 else 0.55 - 0.1 * (k - 7)
        for sx in (-1, 1):
            p0 = spine_frame(sp, (z - 0.95) / 0.69)[0]
            pts = [(sx * 0.022, p0.y + 0.005, z), (sx * w * 0.8, p0.y + 0.01, z - 0.012), (sx * w, -0.02, z - 0.03 * reach)]
            if reach > 0.9:
                pts += [(sx * w * 0.75, -0.1, z - drop * 0.75), (sx * 0.03, -0.125, z - drop)]
            else:
                pts += [(sx * w * 0.9, -0.06 * reach * 2, z - drop * 0.6)]
            surf = tube_surface(spine(pts, ref=(0, 0, 1), samples=40), lambda u, a: ellipse(0.0055, 0.0085, a) * (1 - 0.3 * u))
            t.append(loft("Rib%d_%d" % (k, sx), B, surf, 18, 6, rough=0.0006, rough_scale=60))
    t.append(blob("Sternum", B, (0, -0.128, 1.38), (0.022, 0.009, 0.085), (8, 0, 0), rough=0.001))
    for sx in (-1, 1):
        t.append(bone("Clavicle%d" % sx, B, [(sx * 0.02, -0.12, 1.47), (sx * 0.09, -0.1, 1.48), (sx * 0.17, -0.03, 1.49)],
                      [(0, 0.009), (0.5, 0.006), (1, 0.01)], 8, 12))
        t.append(blob("Scapula%d" % sx, B, (sx * 0.1, 0.105, 1.38), (0.06, 0.01, 0.075), (0, 0, sx * 20), rough=0.0015))
        # Pelvis: the two flaring hip blades, the hip sockets and the pubic arch.
        t.append(blob("Ilium%d" % sx, B, (sx * 0.088, 0.01, 0.99), (0.065, 0.012, 0.052), (10, 0, sx * -40), rough=0.002))
        t.append(blob("HipSocket%d" % sx, B, (sx * 0.09, -0.01, 0.92), (0.03, 0.03, 0.03), segments=10, rings=6))
        t.append(bone("Pubis%d" % sx, B, [(sx * 0.09, -0.02, 0.92), (sx * 0.04, -0.06, 0.88), (0, -0.065, 0.875)], [(0, 0.012), (1, 0.01)], 8, 10))
    t.append(blob("Sacrum", B, (0, 0.05, 0.95), (0.045, 0.02, 0.06), (-15, 0, 0), rough=0.0015))
    if not remains:
        # Rags of a linen kilt with torn hems, held by a rope belt.
        kilt = lathe_surface((0, 0.0, 0), [(0.13, 0.99), (0.16, 0.9), (0.19, 0.78), (0.21, 0.68)], 1.0, 0.8)
        torn = lambda a: 0.45 + 0.5 * abs(nz(a * 2.3, 1.0, 5.0)) + 0.15 * abs(math.sin(a * 7))
        t.append(shell("Kilt", "linen_cloth", kilt, 0.0, lambda a: min(1.0, torn(a)), 0.2, TAU - 0.2, offset=0.0, thick=0.004, nu=8, na=48, rough=0.003))
        t.append(shell("Rope", "rope", kilt, 0.0, 0.06, 0, TAU, offset=0.004, thick=0.01, nu=1, na=32))
        for k in range(4):
            a = random.uniform(0, TAU)
            p, n = surface_normal(kilt, 0.5, a)
            t.append(hanging_strip("Rag%d" % k, "linen_cloth", [p, p + Vector((0, 0, -0.1)), p + Vector((0.01, 0, -0.2))], n, 0.035, seed=k))
        # Harness: two leather straps crossing the ribs, a bronze disc where they meet.
        for k, sx in enumerate((-1, 1)):
            pts, nrm = [], []
            for i in range(12):
                tt = i / 11
                ang = FRONT + sx * (1.3 - 2.6 * tt)
                z = 1.49 - 0.27 * tt
                pts.append(Vector((-math.cos(ang) * 0.17, -math.sin(ang) * 0.14, z)))
                nrm.append(Vector((-math.cos(ang), -math.sin(ang), 0)))
            t.append(ribbon("Strap%d" % k, "leather", pts, nrm, [0.03] * 12, 0.005))
        t.append(disc_on("Boss", "bronze", (0, -0.142, 1.355), (0, -1, 0), 0.04, 0.008, 20))
        t.append(torus("BossRim", "bronze", (0, -0.152, 1.355), 0.04, 0.005, rotation=(90, 0, 0), segments=20))
    torso = join("Torso", t, waist)

    # Skull: deep dark sockets with faint glowing points, nasal cavity, teeth and a separate jaw.
    hc = Vector((0, -0.01, 1.71))

    def skull_shape(z, da, cp):
        ad = abs(da)
        s = 0.008 * bump(z, 0.028, 0.012) * bump(da, 0, 0.6)                 # brow
        s -= 0.04 * bump(z, 0.0, 0.022) * bump(ad, 0.39, 0.19)                # eye sockets (2.8: larger and deeper)
        s -= 0.018 * bump(z, -0.035, 0.014) * bump(da, 0, 0.09)               # nasal cavity
        s += 0.014 * bump(z, -0.027, 0.012) * bump(ad, 0.78, 0.22)            # cheekbones
        s -= 0.018 * bump(z, -0.06, 0.02) * bump(ad, 1.0, 0.35)               # hollow below them
        s += 0.016 * bump(ad, math.pi, 1.0) * bump(z, 0.03, 0.05)             # back of the skull
        # Version 2.8: sharper bone: a rim round the top of each socket, the hollow of the
        # temples, the ridge between the eyes, and the brow bulging over the forehead.
        s += 0.007 * bump(z, 0.026, 0.006) * bump(ad, 0.39, 0.2)             # socket rims
        s += 0.005 * bump(z, 0.0, 0.02) * bump(da, 0, 0.06)                   # bridge of the nose
        s -= 0.009 * bump(z, 0.012, 0.02) * bump(ad, 1.3, 0.22)               # temples
        s += 0.006 * bump(z, 0.06, 0.03) * bump(ad, 0.35, 0.4)                # forehead
        return s * min(1.0, cp * 2.5)
    skull = head_surface(hc, 0.074, 0.094, 0.095, skull_shape, phi0=-0.9)
    u_of = skull.u_of_z

    def dark(u, a):
        z = math.sin(-0.9 + 2.4 * u) * 0.095
        da = angle_diff(a, FRONT)
        return 1 if (abs(z) < 0.02 and abs(abs(da) - 0.39) < 0.19) or (abs(z + 0.035) < 0.013 and abs(da) < 0.08) else 0
    h = [loft("Cranium", B, skull, 46, 64, mats=["black"], mat_fn=dark, rough=0.0008, rough_scale=30)]
    if not remains:
        for k, sx in enumerate((-1, 1)):
            p, n = surface_normal(skull, u_of(0.0), FRONT + sx * 0.37)
            h.append(blob("Glow%d" % k, "eye_glow", p + n * 0.002, (0.005, 0.003, 0.005), segments=8, rings=4))
    jaw_pts = [(-0.062, 0.0, 1.69), (-0.06, -0.02, 1.645), (-0.04, -0.07, 1.632), (0, -0.088, 1.628), (0.04, -0.07, 1.632), (0.06, -0.02, 1.645), (0.062, 0.0, 1.69)]
    h.append(bone("Jaw", B, jaw_pts, [(0, 0.008), (0.25, 0.009), (0.5, 0.012), (0.75, 0.009), (1, 0.008)], 10, 32, ref=(0, 0, 1)))
    h.append(blob("Chin", B, (0, hc.y - 0.083, 1.626), (0.02, 0.01, 0.012)))                 # The point of the chin.
    for sx in (-1, 1):                                                                       # The jaw's upright back edge.
        h.append(bone("Ramus%d" % sx, B, [(sx * 0.062, 0.0, 1.69), (sx * 0.063, -0.008, 1.665), (sx * 0.06, -0.022, 1.643)],
                      [(0, 0.008), (0.5, 0.011), (1, 0.012)], 8, 8, ref=(1, 0, 0)))
    # Teeth: each a little different in size and lean, a few lost or broken.
    rnd = random.Random(789)
    for k in range(10):
        ang = FRONT + (k - 4.5) * 0.16
        for row, (zz, r) in enumerate(((1.668, 0.07), (1.652, 0.066))):
            if (row, k) in ((0, 1), (1, 7), (0, 8)):
                continue
            x, y = -math.cos(ang) * r * 0.78, -math.sin(ang) * r + hc.y + 0.005
            tall = 0.013 * (0.55 if (row, k) in ((0, 6), (1, 2)) else rnd.uniform(0.85, 1.05))
            wide = 0.0075 if abs(k - 4.5) < 2 else 0.0085                                     # Front teeth narrower.
            h.append(rounded_box("Tooth%d_%d" % (row, k), "ivory", (x, y, zz + (tall - 0.013) * (0.5 if row else -0.5)),
                                 (wide, 0.006, tall), 0.002, (rnd.uniform(-4, 4), 0, math.degrees(ang - FRONT))))
    head = join("Head", h, neck)

    if remains:
        return torso, head

    limbs, grips = [], {}
    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.19 * x, 0, 1.47)
        elbow = Vector((0.22 * x, 0.02, 1.19))
        wrist = Vector((0.25 * x, -0.06, 0.95)) if side == "R" else Vector((0.24 * x, -0.02, 0.94))
        arm = [blob("ShoulderBall" + side, B, (0.19 * x, 0, 1.465), (0.026, 0.026, 0.026), segments=10, rings=6),
               bone("Humerus" + side, B, [(0.19 * x, 0, 1.47), (0.205 * x, 0.01, 1.33), elbow],
                    [(0, 0.024), (0.12, 0.016), (0.5, 0.011), (0.88, 0.014), (1, 0.022)]),
               bone("Radius" + side, B, [elbow + Vector((0.01 * x, -0.012, 0)), (elbow + wrist) / 2 + Vector((0.008 * x, -0.012, 0)), wrist + Vector((0.008 * x, -0.008, 0))],
                    [(0, 0.012), (0.2, 0.008), (0.8, 0.008), (1, 0.014)]),
               bone("Ulna" + side, B, [elbow + Vector((-0.004 * x, 0.012, 0.02)), (elbow + wrist) / 2 + Vector((-0.006 * x, 0.012, 0)), wrist + Vector((-0.006 * x, 0.008, 0))],
                    [(0, 0.015), (0.2, 0.009), (0.8, 0.007), (1, 0.011)])]
        M = hand_matrix(elbow - wrist, (x, 0, 0), mirror=(x < 0))
        if side == "R":
            M = Matrix.Rotation(math.radians(30), 3, "X") @ M     # wrist cocked so the blade points forward and down
            hp, palm, grip = hand("HR", B, wrist, M, size=1.0, curl=(1.4, 1.5, 1.0), thumb_curl=0.55, spread=0.0, thin=0.5)
            axis = M @ Vector((0, 1, 0))
            grips["ArmR khopesh grip"] = (tuple(grip), shoulder, tuple(axis))
            arm.append(place_on_grip("Khopesh", build_models_v2.khopesh_parts("K"), (0, -0.012, 0.1), grip, -axis, M @ Vector((1, 0, 0)), 1.25))
        else:
            hp, palm, grip = hand("HL", B, wrist, M, size=1.0, curl=(0.6, 0.8, 0.5), thumb_curl=0.4, thin=0.5)
            # Round shield strapped to the outside of the forearm.
            mid = elbow.lerp(wrist, 0.55)
            n = Vector((-1, -0.35, 0)).normalized()
            c = mid + n * 0.05
            rim = torus("ShieldRim", "bronze", c + n * 0.0125, 0.21, 0.012, segments=36)
            rim.rotation_mode = "QUATERNION"
            q = Vector((0, 0, 1)).rotation_difference(n)
            rim.rotation_quaternion = q
            arm += [cylinder("ShieldBoard", "wood", c, c + n * 0.025, 0.21, segments=32), rim,
                    disc_on("ShieldBoss", "bronze", c + n * 0.025, n, 0.055, 0.02, 20),
                    cylinder("ShieldStrapA", "leather", mid + Vector((0, 0.0, 0.06)), c + Vector((0, 0.0, 0.06)), 0.008, segments=6),
                    cylinder("ShieldStrapB", "leather", mid + Vector((0, 0.0, -0.06)), c + Vector((0, 0.0, -0.06)), 0.008, segments=6)]
            for k in range(8):
                a = TAU * k / 8
                off = (q @ Vector((math.cos(a), math.sin(a), 0))) * 0.16
                arm.append(disc_on("Rivet%d" % k, "bronze", c + n * 0.025 + off, n, 0.008, 0.006, 8))
        arm += hp
        limbs.append(join("Arm" + side, arm, shoulder))

        hip = (0.095 * x, 0, 0.92)
        knee = Vector((0.105 * x, -0.01, 0.5))
        ankle = Vector((0.11 * x, 0.01, 0.08))
        leg = [blob("FemurHead" + side, B, (0.088 * x, -0.005, 0.925), (0.027, 0.027, 0.027), segments=10, rings=6),
               bone("Femur" + side, B, [(0.088 * x, 0, 0.925), (0.13 * x, 0.0, 0.88), (0.115 * x, -0.01, 0.7), knee + Vector((0, 0, 0.02))],
                    [(0, 0.016), (0.12, 0.022), (0.25, 0.015), (0.8, 0.014), (1, 0.03)], 10, 20),
               blob("Kneecap" + side, B, knee + Vector((0, -0.032, 0.005)), (0.02, 0.01, 0.024)),
               bone("Tibia" + side, B, [knee + Vector((0, 0, -0.01)), knee.lerp(ankle, 0.5), ankle], [(0, 0.028), (0.15, 0.016), (0.8, 0.012), (1, 0.02)]),
               bone("Fibula" + side, B, [knee + Vector((0.022 * x, 0.012, -0.03)), knee.lerp(ankle, 0.5) + Vector((0.022 * x, 0.012, 0)), ankle + Vector((0.022 * x, 0.008, 0))],
                    [(0, 0.01), (0.2, 0.006), (1, 0.01)], 6, 12),
               blob("Heel" + side, B, (0.11 * x, 0.035, 0.035), (0.022, 0.04, 0.03), rough=0.001),
               blob("Ankle" + side, B, (0.11 * x, 0.0, 0.07), (0.024, 0.03, 0.022))]
        for k in range(5):
            dx = (-0.03 + k * 0.015) * x
            leg.append(bone("Toe%s%d" % (side, k), B, [(0.11 * x + dx * 0.5, -0.01, 0.06), (0.11 * x + dx, -0.1, 0.02), (0.11 * x + dx * 1.1, -0.15 + 0.005 * k, 0.008)],
                            [(0, 0.008), (0.5, 0.005), (0.6, 0.007), (1, 0.005)], 6, 12))
        limbs.append(join("Leg" + side, leg, hip))

    arm_l, leg_l, arm_r, leg_r = limbs
    objects = [torso, head, arm_l, arm_r, leg_l, leg_r]
    report("enemy_skeleton", objects, grips)
    export("enemy_skeleton", objects)


# ----- Anubis -----

def build_anubis():
    random.seed(51)
    waist, neck = (0, 0, 1.25), (0, 0, 2.2)

    # Torso: powerful chest, abdominal muscles, lats and a groove down the spine.
    z0, z1 = 1.10, 2.28
    rows = by_height([(1.10, 0.15, 0.12), (1.18, 0.235, 0.16), (1.28, 0.235, 0.155), (1.40, 0.215, 0.145),
                      (1.52, 0.235, 0.152), (1.65, 0.285, 0.172), (1.78, 0.33, 0.185), (1.90, 0.36, 0.182),
                      (1.97, 0.38, 0.165), (2.04, 0.33, 0.15), (2.10, 0.2, 0.135), (2.15, 0.13, 0.12), (2.28, 0.095, 0.095)], z0, z1)
    torso_sp = spine([(0, 0, z0), (0, 0, 1.4), (0, 0.005, 1.7), (0, 0, 2.0), (0, -0.02, z1)], ref=(-1, 0, 0))

    def torso_r(u, a):
        rx, ry = table(rows, u)
        r = ellipse(rx, ry, a, 2.4)
        z = z0 + u * (z1 - z0)
        da = angle_diff(a, FRONT)
        ad = abs(da)
        back = abs(angle_diff(a, -FRONT))
        pec = bump(z, 1.86, 0.055 if z > 1.86 else 0.035)
        r += 0.04 * pec * (bump(da, 0.48, 0.32) + bump(da, -0.48, 0.32))           # pectorals
        r -= 0.012 * bump(da, 0, 0.07) * bump(z, 1.84, 0.1)                         # breastbone groove
        abs_rows = sum(bump(z, zc, 0.028) for zc in (1.47, 1.56, 1.65))
        r += 0.016 * abs_rows * (bump(da, 0.17, 0.1) + bump(da, -0.17, 0.1))        # abdominal muscles
        r -= 0.006 * bump(da, 0, 0.05) * bump(z, 1.56, 0.14)                        # centre line
        r += 0.014 * bump(ad, 0.85, 0.22) * bump(z, 1.42, 0.07)                     # obliques
        serr = (0.5 + 0.5 * math.cos(TAU * z / 0.045)) ** 2
        r += 0.008 * serr * bump(ad, 1.05, 0.15) * bump(z, 1.72, 0.05)              # serratus
        r += 0.025 * bump(back, 0.95, 0.35) * bump(z, 1.76, 0.1)                    # lats
        r -= 0.016 * bump(back, 0, 0.1) * bump(z, 1.65, 0.3)                        # spine groove
        r += 0.016 * bump(back, 0.5, 0.2) * bump(z, 1.9, 0.06)                      # shoulder blades
        r += 0.02 * bump(ad, math.pi / 2, 0.5) * bump(z, 2.06, 0.03)                # trapezius
        return r

    torso_surf = tube_surface(torso_sp, torso_r)
    t = [loft("TorsoBody", "jackal", torso_surf, 50, 36, rough=0.002, rough_scale=12)]

    # Usekh: the broad collar, rings of gold, lapis and jade lying on the chest and shoulders.
    uz = lambda z: (z - z0) / (z1 - z0)
    t += usekh("Usekh", torso_surf, lambda a: uz(1.885 + 0.1 * abs(math.cos(a)) ** 2), uz(2.13), beads=32)

    # Shendyt: a pleated white kilt flaring from a gold belt, with a gold and lapis front panel.
    pleats = 52

    def pleat(u, a):
        saw = (a * pleats / TAU) % 1.0
        return 0.012 * (0.3 + 0.7 * u) * (abs(saw - 0.5) - 0.25)     # zig-zag folds
    kilt_prof = [(0.26, 1.34), (0.29, 1.24), (0.32, 1.12), (0.345, 1.0), (0.365, 0.9), (0.375, 0.86)]
    kilt = lathe_surface((0, 0.005, 0), kilt_prof, 1.0, 0.72, pleat)
    nu, na = 6, pleats * 2
    outer = [[kilt(i / nu, TAU * j / na)[0] for j in range(na)] for i in range(nu + 1)]
    inner = []
    for i in range(nu + 1):
        row = []
        for j in range(na):
            p, c = kilt(i / nu, TAU * j / na)
            d = p - c
            row.append(c + d * (1 - 0.014 / max(d.length, 0.01)))
        inner.append(row)
    t.append(thick_patch("Kilt", "white", inner, outer, wrap=True))
    t.append(shell("KiltHem", "gold", kilt, 0.94, 1.0, 0, TAU, offset=0.002, thick=0.004, nu=1, na=96))
    t.append(shell("Belt", "gold", kilt, 0.0, 0.11, 0, TAU, offset=0.006, thick=0.014, nu=2, na=64))
    for k in range(14):
        a = TAU * (k + 0.5) / 14
        t.append(shell("BeltInlay%d" % k, "lapis", kilt, 0.025, 0.085, a - 0.12, a + 0.12, offset=0.02, thick=0.004, nu=1, na=3))
    t.append(shell("Apron", "gold", kilt, 0.1, 0.9, FRONT - 0.3, FRONT + 0.3, offset=lambda u, a: 0.012, thick=0.008, nu=8, na=6))
    for k in range(5):
        t.append(shell("ApronStripe%d" % k, "lapis", kilt, 0.16 + k * 0.15, 0.22 + k * 0.15, FRONT - 0.22, FRONT + 0.22, offset=0.02, thick=0.004, nu=1, na=4))
    torso = join("Torso", t, waist)

    # Head: a jackal's skull, long snout, tall ears, gold-lined glowing eyes and a striped lapis wig.
    hc = Vector((0, 0.02, 2.37))

    def skull_shape(z, da, cp):
        s = 0.018 * bump(z, 0.045, 0.025) * bump(abs(da), 0.45, 0.25)            # brow over the eyes
        s -= 0.015 * bump(z, -0.03, 0.03) * bump(abs(da), 0.9, 0.35)               # cheeks taper to the snout
        s += 0.02 * bump(abs(da), math.pi, 0.9) * bump(z, 0.02, 0.06)              # back of the skull
        return s * min(1.0, cp * 3)
    skull = head_surface(hc, 0.115, 0.15, 0.125, skull_shape)
    h = [loft("Skull", "jackal", skull, 30, 36, rough=0.0015, rough_scale=15)]
    snout_sp = spine([(0, -0.05, 2.38), (0, -0.2, 2.345), (0, -0.33, 2.3), (0, -0.42, 2.265)], ref=(1, 0, 0))

    def snout_r(u, a):
        rx, ry = table([(0, 0.092, 0.105), (0.3, 0.072, 0.082), (0.7, 0.052, 0.058), (0.95, 0.04, 0.042), (1, 0.02, 0.02)], u)
        r = ellipse(rx, ry, a, 2.5)
        down = max(0.0, -math.sin(a))
        r -= 0.007 * bump(abs(angle_diff(a, -FRONT)), 0.95, 0.07) * (u < 0.97)   # mouth line
        r -= 0.01 * down * bump(u, 0.15, 0.2)                                      # throat under the jaw
        r += 0.008 * max(0.0, math.sin(a)) * bump(u, 0.12, 0.12)                  # brow-to-snout step
        return r

    snout = tube_surface(snout_sp, snout_r)
    mouth = lambda u, a: 1 if abs(abs(angle_diff(a, -FRONT)) - 0.95) < 0.07 and u > 0.25 else 0
    h.append(loft("Snout", "jackal", snout, 28, 24, mats=["black"], mat_fn=mouth, rough=0.001, rough_scale=20))
    h.append(sphere("Nose", "black", (0, -0.43, 2.29), (0.03, 0.03, 0.024), 14, 8))
    # Version 2.8: teeth along the lip line, long fangs near the front, and the lower jaw's
    # fangs rising past the lip. The head is covered in short black fur (the jackal texture).
    for sx in (-1, 1):
        a_m = -FRONT + sx * 0.95
        for k in range(9):
            u = 0.34 + k * 0.07
            p, c = snout(u, a_m)
            out = (p - c).normalized()
            fang = k == 7
            size = (0.008, 0.008, 0.026) if fang else (0.006, 0.0065, 0.013)
            h.append(rounded_box("Tooth%d_%d" % (sx, k), "ivory", p - out * 0.004 + Vector((0, 0, -size[2] * 0.4)), size, 0.0025))
        p, c = snout(0.8, a_m)  # The lower fang.
        out = (p - c).normalized()
        h.append(rounded_box("LowFang%d" % sx, "ivory", p - out * 0.004 + Vector((0, 0, -0.004)), (0.007, 0.007, 0.022), 0.0025, (8, 0, 0)))
    # Ears: tall cupped points with gold inside.
    for k, sx in enumerate((-1, 1)):
        ear_sp = spine([(0.07 * sx, 0.07, 2.44), (0.085 * sx, 0.075, 2.55), (0.1 * sx, 0.085, 2.67), (0.11 * sx, 0.09, 2.75)], ref=(-1, 0, 0), samples=40)

        def ear_r(u, a):
            w = 0.058 * (1 - u) ** 0.8 + 0.003
            d = 0.028 * (1 - u) ** 0.8 + 0.003
            r = ellipse(w, d, a, 2.2)
            return r * (1 - 0.6 * bump(angle_diff(a, FRONT), 0, 0.7) * (1 - u * 0.5))
        ear = tube_surface(ear_sp, ear_r)
        h.append(loft("Ear%d" % k, "jackal", ear, 16, 18, rough=0.001, rough_scale=20))
        h.append(shell("EarIn%d" % k, "gold", ear, 0.05, 0.88, FRONT - 0.7, FRONT + 0.7, offset=0.001, thick=0.002, nu=8, na=6))
    # Eyes: glowing almonds outlined in gold, with the kohl line sweeping back.
    for k, sx in enumerate((-1, 1)):
        p, n = surface_normal(skull, skull.u_of_z(0.03), FRONT + sx * 0.62)
        eye = sphere("Eye%d" % k, "eye_glow", p + n * 0.004, (0.026, 0.014, 0.011), 14, 8)
        eye.rotation_euler = (0, 0, sx * math.radians(35))
        ring = torus("EyeLine%d" % k, "gold", p + n * 0.005, 0.027, 0.0045, segments=16)
        ring.scale = (1, 0.5, 0.42)
        ring.rotation_mode = "QUATERNION"
        ring.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(n)
        h += [eye, ring]
        h.append(strip_on("Kohl%d" % k, "gold", skull, skull.u_of_z(0.026), skull.u_of_z(0.02), FRONT + sx * 0.82, FRONT + sx * 1.15, 0.008, 0.003, 0.003, wobble=0.0))
    # Wig: lapis with gold stripes over the back of the skull, and two striped lappets.
    for i in range(7):
        mat = "lapis" if i % 2 == 0 else "gold"
        z_lo, z_hi = -0.11 + i * 0.03, -0.11 + (i + 1) * 0.03
        h.append(shell("Wig%d" % i, mat, skull, skull.u_of_z(z_lo), skull.u_of_z(z_hi), FRONT + 1.25, FRONT + TAU - 1.25, offset=0.006, thick=0.012, nu=1, na=24))
    h.append(shell("WigTop", "lapis", skull, skull.u_of_z(0.1), 0.99, FRONT + 1.0, FRONT + TAU - 1.0, offset=0.006, thick=0.012, nu=3, na=20))
    for sx in (-1, 1):
        for i in range(8):
            mat = "lapis" if i % 2 == 0 else "gold"
            ts = [i / 8, (i + 1) / 8]
            inner, outer = [], []
            for t_ in ts:
                cx = sx * (0.13 + 0.03 * t_)
                cy = 0.03 - 0.12 * t_
                cz = 2.33 - 0.3 * t_
                n = Vector((sx * 0.25, -1, 0.2)).normalized()
                across = Vector((1, 0.25 * sx, 0)).normalized()
                w = 0.055 - 0.01 * t_
                row_i = [Vector((cx, cy, cz)) + across * (w * s) for s in (-1, 0, 1)]
                inner.append(row_i)
                outer.append([p + n * (0.018 if s == 0 else 0.012) for p, s in zip(row_i, (-1, 0, 1))])
            h.append(thick_patch("Lappet%d_%d" % (sx, i), mat, inner, outer))
    head = join("Head", h, neck)

    limbs, grips = [], {}
    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.44 * x, 0, 1.98)
        if side == "R":
            # Right forearm held forward, the fist gripping the upright was-sceptre.
            elbow = Vector((0.5, 0.05, 1.53))
            wrist = Vector((0.53, -0.36, 1.49))
        else:
            elbow = Vector((-0.5, 0.03, 1.5))
            wrist = Vector((-0.53, -0.05, 1.1))
        arm_sp = spine([(0.36 * x, 0.0, 2.03), (0.45 * x, 0.0, 1.95), elbow, wrist], ref=(1, 0, 0))
        arm_rows = [(0.0, 0.085, 0.085), (0.1, 0.1, 0.104), (0.22, 0.092, 0.094), (0.42, 0.08, 0.085), (0.52, 0.075, 0.078),
                    (0.62, 0.085, 0.08), (0.8, 0.065, 0.058), (0.97, 0.05, 0.04), (1.0, 0.048, 0.038)]

        def arm_r(u, a, rows=arm_rows):
            rx, ry = table(rows, u)
            r = ellipse(rx, ry, a)
            fr = math.sin(a)
            r += 0.012 * bump(u, 0.12, 0.08) * (0.6 + 0.4 * abs(math.cos(a)))       # deltoid
            r += 0.022 * bump(u, 0.32, 0.1) * max(0.0, fr)                          # biceps
            r += 0.02 * bump(u, 0.3, 0.12) * max(0.0, -fr)                          # triceps
            r += 0.014 * bump(u, 0.63, 0.08) * bump(abs(a), 0.6, 0.6)               # forearm muscle
            return r

        arm_surf = tube_surface(arm_sp, arm_r)
        arm = [loft("Arm" + side + "Body", "jackal", arm_surf, 40, 20, rough=0.0015, rough_scale=14)]
        arm.append(shell("Armband" + side, "gold", arm_surf, 0.27, 0.33, 0, TAU, offset=0.003, thick=0.014, nu=2, na=32))
        arm.append(shell("ArmbandLapis" + side, "lapis", arm_surf, 0.287, 0.313, 0, TAU, offset=0.017, thick=0.004, nu=1, na=32))
        arm.append(shell("Cuff" + side, "gold", arm_surf, 0.78, 0.95, 0, TAU, offset=0.003, thick=0.014, nu=3, na=32))
        for k, uu in enumerate((0.81, 0.865, 0.92)):
            arm.append(shell("CuffLapis%s%d" % (side, k), "lapis", arm_surf, uu - 0.008, uu + 0.008, 0, TAU, offset=0.017, thick=0.004, nu=1, na=32))
        if side == "R":
            M = hand_matrix(Vector((0, 1, 0)), (1, 0, 0))
            hp, palm, grip = hand("HR", "jackal", wrist, M, size=1.45, curl=(1.45, 1.55, 1.1), thumb_curl=0.55, spread=0.0)
            axis = M @ Vector((0, 1, 0))
            grips["ArmR sceptre grip"] = (tuple(grip), shoulder, tuple(axis))
            # Was-sceptre: straight shaft, forked foot, the Set-animal head on top.
            g = Vector(grip)
            bottom, top = Vector((g.x, g.y, 0.06)), Vector((g.x, g.y, 2.7))
            staff = [cylinder("Shaft", "gold", bottom, top, 0.021, segments=14),
                     cylinder("ForkA", "gold", bottom + Vector((0, 0, 0.02)), Vector((g.x - 0.055, g.y, 0.0)), 0.016, 0.012, segments=10),
                     cylinder("ForkB", "gold", bottom + Vector((0, 0, 0.02)), Vector((g.x + 0.055, g.y, 0.0)), 0.016, 0.012, segments=10),
                     tube("Beast", "gold", [top - Vector((0, 0, 0.02)), top + Vector((0, -0.04, 0.05)), top + Vector((0, -0.14, 0.07)),
                                            top + Vector((0, -0.2, 0.04))], 0.03, [1.0, 1.1, 0.8, 0.45]),
                     cylinder("BeastEarA", "gold", top + Vector((-0.012, 0.0, 0.07)), top + Vector((-0.016, 0.03, 0.15)), 0.012, 0.004, segments=8),
                     cylinder("BeastEarB", "gold", top + Vector((0.012, 0.0, 0.07)), top + Vector((0.016, 0.03, 0.15)), 0.012, 0.004, segments=8)]
            for k, zz in enumerate((0.3, 1.2, 1.75, 2.45, 2.55)):
                staff.append(torus("StaffRing%d" % k, "lapis" if k % 2 == 0 else "gold", (g.x, g.y, zz), 0.023, 0.007, segments=16))
            arm += staff
        else:
            M = hand_matrix(elbow - wrist, (-1, 0, 0), mirror=True)
            hp, palm, grip = hand("HL", "jackal", wrist, M, size=1.45, curl=(0.35, 0.5, 0.35), thumb_curl=0.25)
        arm += hp
        limbs.append(join("Arm" + side, arm, shoulder))

        hip = (0.17 * x, 0, 1.25)
        knee = (0.18 * x, -0.025, 0.69)
        ankle = (0.18 * x, 0.01, 0.1)
        leg_sp = spine([(0.15 * x, 0.0, 1.29), hip, knee, ankle], ref=(1, 0, 0))
        leg_rows = [(0.0, 0.1, 0.1), (0.15, 0.128, 0.135), (0.4, 0.105, 0.11), (0.53, 0.08, 0.085), (0.6, 0.085, 0.09),
                    (0.72, 0.085, 0.095), (0.93, 0.05, 0.05), (1.0, 0.048, 0.048)]

        def leg_r(u, a, rows=leg_rows):
            rx, ry = table(rows, u)
            r = ellipse(rx, ry, a)
            fr = math.sin(a)
            r += 0.022 * bump(u, 0.3, 0.12) * max(0.0, fr)                         # quadriceps
            r += 0.012 * bump(u, 0.46, 0.05) * bump(angle_diff(a, FRONT), -0.5 * x, 0.5)   # teardrop above the knee
            r += 0.014 * bump(u, 0.55, 0.035) * max(0.0, fr)                        # kneecap
            r += 0.025 * bump(u, 0.68, 0.08) * max(0.0, -fr)                        # calf
            return r

        leg_surf = tube_surface(leg_sp, leg_r)
        leg = [loft("Leg" + side + "Body", "jackal", leg_surf, 40, 20, rough=0.0015, rough_scale=14)]
        leg.append(shell("Anklet" + side, "gold", leg_surf, 0.9, 0.95, 0, TAU, offset=0.003, thick=0.012, nu=1, na=28))
        foot_surf = foot_surface((0.18 * x, 0.08, 0.07), (0.185 * x, -0.2, 0.045),
                                 [(0, 0.042), (0.2, 0.052), (0.6, 0.06), (0.9, 0.06), (1, 0.05)],
                                 [(0, 0.05), (0.2, 0.07), (0.6, 0.045), (0.9, 0.03), (1, 0.022)], 0.02)
        leg.append(loft("Foot" + side, "jackal", foot_surf, 20, 16, rough=0.001, rough_scale=20))
        for k in range(5):
            tx = 0.185 * x + (-0.04 + k * 0.02) * x
            big = 1.35 if k == 0 else 1.0 - 0.06 * k
            ln = (0.075 if k == 0 else 0.068 - 0.007 * k)
            toe_sp = spine([(tx, -0.17, 0.045), (tx, -0.2 - ln * 0.5, 0.038), (tx * 1.0, -0.2 - ln, 0.03)], ref=(1, 0, 0), samples=24)
            toe = tube_surface(toe_sp, lambda u, a, big=big: 0.012 * big * (1 - 0.25 * u) * (0.5 + 0.5 * math.sqrt(max(0.0, 1 - ((u - 0.8) / 0.2) ** 2)) if u > 0.8 else 1.0))
            leg.append(loft("Toe%s%d" % (side, k), "jackal", clamp_floor(toe, 0.02), 8, 8))
        leg.append(rounded_box("Sole" + side, "gold", (0.18 * x, -0.07, 0.01), (0.15, 0.42, 0.02), 0.006))
        leg.append(strip_on("SandalStrap" + side, "gold", foot_surf, 0.62, 0.62, -0.3, math.pi + 0.3, 0.02, 0.004, 0.002, wobble=0.0, per_turn=40))
        leg.append(strip_on("SandalAnkle" + side, "gold", foot_surf, 0.2, 0.2, -0.2, math.pi + 0.2, 0.016, 0.004, 0.002, wobble=0.0, per_turn=40))
        limbs.append(join("Leg" + side, leg, hip))

    arm_l, leg_l, arm_r, leg_r = limbs
    objects = [torso, head, arm_l, arm_r, leg_l, leg_r]
    report("enemy_anubis", objects, grips)
    export("enemy_anubis", objects)


# ----- Oklahoma Smith, the player -----

def build_oklahoma():
    random.seed(61)
    waist, neck = (0, 0, 1.0), (0, 0, 1.6)

    # Torso: khaki shirt over the chest, tan jodhpurs below the belt, skin at the neck.
    z0, z1 = 0.9, 1.67
    rows = by_height([(0.9, 0.05, 0.04), (0.925, 0.1, 0.062), (0.96, 0.145, 0.08), (1.0, 0.158, 0.092), (1.08, 0.15, 0.1),
                      (1.18, 0.155, 0.104), (1.3, 0.17, 0.115), (1.4, 0.18, 0.12), (1.47, 0.198, 0.11), (1.52, 0.185, 0.094),
                      (1.56, 0.115, 0.07), (1.59, 0.064, 0.058), (1.67, 0.057, 0.057)], z0, z1)
    torso_sp = spine([(0, 0, z0), (0, 0, 1.1), (0, 0.006, 1.35), (0, 0, 1.55), (0, -0.012, z1)], ref=(-1, 0, 0))

    def torso_r(u, a):
        rx, ry = table(rows, u)
        r = ellipse(rx, ry, a, 2.3)
        z = z0 + u * (z1 - z0)
        da = angle_diff(a, FRONT)
        back = abs(angle_diff(a, -FRONT))
        r += 0.014 * bump(z, 1.37, 0.05) * (bump(da, 0.45, 0.3) + bump(da, -0.45, 0.3))   # chest
        r += 0.01 * bump(back, 0.5, 0.25) * bump(z, 1.4, 0.06)                            # shoulder blades
        r += 0.004 * nz(a * 3, z * 12, 1.0) * bump(z, 1.25, 0.2)                           # shirt folds
        return r

    torso_surf = tube_surface(torso_sp, torso_r)
    uz = lambda z: (z - z0) / (z1 - z0)

    def torso_mat(u, a):
        z = z0 + u * (z1 - z0)
        return 2 if z > 1.565 else (1 if z > 1.0 else 0)
    t = [loft("TorsoBody", "tan_cloth", torso_surf, 48, 36, mats=["khaki", "skin"], mat_fn=torso_mat, rough=0.0015, rough_scale=18)]

    # Shirt: button placket, buttons and two chest pockets with flaps.
    t.append(strip_on("Placket", "khaki", torso_surf, uz(1.02), uz(1.53), FRONT, FRONT, 0.026, 0.003, 0.001, wobble=0.0))
    for k in range(6):
        p, n = surface_normal(torso_surf, uz(1.08 + k * 0.08), FRONT)
        t.append(disc_on("Button%d" % k, "ivory", p + n * 0.004, n, 0.006, 0.003, 10))
    for k, sx in enumerate((-1, 1)):
        ac = FRONT + sx * 0.3
        t.append(shell("ShirtPocket%d" % k, "khaki", torso_surf, uz(1.3), uz(1.39), ac - 0.17, ac + 0.17, offset=0.003, thick=0.004, nu=2, na=4))
        t.append(shell("ShirtFlap%d" % k, "khaki", torso_surf, uz(1.375), uz(1.405), ac - 0.18, ac + 0.18, offset=0.007, thick=0.003, nu=1, na=4))
        p, n = surface_normal(torso_surf, uz(1.38), ac)
        t.append(disc_on("PocketButton%d" % k, "ivory", p + n * 0.01, n, 0.005, 0.003, 8))

    # Olive canvas vest: open at the front, armholes at the sides, lots of pockets.
    def vest_top(a):
        side = abs(math.cos(a))
        return uz(1.515 - 0.13 * side ** 4)
    vest_lo = uz(1.02)
    t.append(shell("Vest", "olive", torso_surf, vest_lo, vest_top, FRONT + 0.52, FRONT + TAU - 0.52, offset=0.006, thick=0.007, nu=14, na=40, rough=0.0012))
    vest_off = 0.013
    for k, sx in enumerate((-1, 1)):
        for j, (zl, zh, w) in enumerate(((1.06, 1.17, 0.36), (1.26, 1.34, 0.26))):
            ac = FRONT + sx * (0.95 if j == 0 else 0.82)
            t.append(shell("VestPocket%d%d" % (k, j), "olive", torso_surf, uz(zl), uz(zh), ac - w / 2, ac + w / 2, offset=vest_off, thick=0.009, nu=2, na=4))
            t.append(shell("VestFlap%d%d" % (k, j), "olive", torso_surf, uz(zh - 0.025), uz(zh + 0.006), ac - w / 2 - 0.02, ac + w / 2 + 0.02, offset=vest_off + 0.009, thick=0.004, nu=1, na=4))
            p, n = surface_normal(torso_surf, uz(zh - 0.012), ac)
            t.append(disc_on("VestButton%d%d" % (k, j), "brass", p + n * (vest_off + 0.012), n, 0.005, 0.003, 8))
        # Pencil pocket loops above the upper pockets.
        for m in range(3):
            ac = FRONT + sx * (0.66 + m * 0.07)
            t.append(shell("Loop%d%d" % (k, m), "olive", torso_surf, uz(1.36), uz(1.41), ac - 0.025, ac + 0.025, offset=vest_off, thick=0.006, nu=1, na=2))
    t.append(shell("VestBackPanel", "olive", torso_surf, uz(1.2), uz(1.38), -FRONT - 0.5, -FRONT + 0.5, offset=vest_off, thick=0.004, nu=2, na=8))

    # Leather belt, brass buckle and the brass compass clipped to it.
    t.append(shell("Belt", "leather", torso_surf, uz(0.975), uz(1.025), 0, TAU, offset=0.009, thick=0.008, nu=2, na=48))
    p, n = surface_normal(torso_surf, uz(1.0), FRONT)
    t.append(rounded_box("Buckle", "brass", p + n * 0.02, (0.05, 0.012, 0.04), 0.004))
    t.append(rounded_box("BuckleHole", "leather", p + n * 0.027, (0.03, 0.006, 0.022), 0.002))
    ac = FRONT + 0.75
    p, n = surface_normal(torso_surf, uz(0.985), ac)
    centre = p + n * 0.022
    t.append(shell("CompassLoop", "leather", torso_surf, uz(0.955), uz(1.035), ac - 0.12, ac + 0.12, offset=0.018, thick=0.005, nu=1, na=3))
    t.append(disc_on("Compass", "brass", centre, n, 0.032, 0.014, 24))
    t.append(disc_on("CompassFace", "ivory", centre + n * 0.012, n, 0.026, 0.004, 20))
    t.append(disc_on("CompassNeedle", "red_cloth", centre + n * 0.0165, n, 0.004, 0.002, 6))
    needle = rounded_box("Needle", "black", centre + n * 0.017, (0.003, 0.002, 0.036), 0.0008)
    t.append(needle)
    ring = torus("CompassRing", "brass", centre + Vector((0, 0, 0.038)), 0.008, 0.0025, rotation=(0, 90, 0), segments=12)
    t.append(ring)

    # Red neckerchief: a band round the neck, a knot and a triangle over the chest.
    t.append(shell("Neckerchief", "red_cloth", torso_surf, uz(1.572), uz(1.615), 0, TAU, offset=0.006, thick=0.012, nu=2, na=36, rough=0.001))
    tri_lo = lambda a: uz(1.47 + 0.1 * min(1.0, abs(angle_diff(a, FRONT)) / 0.42))
    t.append(shell("KerchiefTip", "red_cloth", torso_surf, tri_lo, uz(1.585), FRONT - 0.45, FRONT + 0.45, offset=0.012, thick=0.006, nu=6, na=10, rough=0.0008))
    p, n = surface_normal(torso_surf, uz(1.585), FRONT + 0.3)
    t.append(sphere("Knot", "red_cloth", p + n * 0.022, (0.018, 0.015, 0.016), 12, 6))

    # Canvas satchel on the left hip on a cross-body strap from the right shoulder.
    t.append(strip_on("StrapFront", "leather", torso_surf, uz(1.53), uz(1.02), math.pi - 0.25, 0.25, 0.04, 0.005, 0.024, wobble=0.0, per_turn=60))
    t.append(strip_on("StrapBack", "leather", torso_surf, uz(1.53), uz(1.02), math.pi + 0.25, TAU - 0.25, 0.04, 0.005, 0.024, wobble=0.0, per_turn=60))
    # The bag hangs behind the left hip, its flat face turned out and back, clear of the swinging hand.
    bag = Vector((-0.2, 0.115, 0.93))
    turn = -35
    out = Matrix.Rotation(math.radians(turn), 3, "Z") @ Vector((-1, 0, 0))
    along = Matrix.Rotation(math.radians(turn), 3, "Z") @ Vector((0, 1, 0))
    t.append(roughen(subdivide(rounded_box("Satchel", "canvas", bag, (0.085, 0.27, 0.21), 0.025, (0, 0, turn))), 0.002, 25))
    t.append(roughen(rounded_box("SatchelFlap", "canvas", bag + out * 0.045 + Vector((0, 0, 0.035)), (0.012, 0.28, 0.15), 0.006, (0, 0, turn)), 0.0015, 25))
    for k, yy in enumerate((-0.07, 0.07)):
        t.append(rounded_box("SatchelTab%d" % k, "leather", bag + out * 0.053 + along * yy, (0.006, 0.025, 0.09), 0.002, (0, 0, turn)))
        t.append(rounded_box("SatchelBuckle%d" % k, "brass", bag + out * 0.057 + along * yy - Vector((0, 0, 0.03)), (0.004, 0.03, 0.022), 0.002, (0, 0, turn)))
    p_front, _ = surface_normal(torso_surf, uz(1.02), 0.25)
    p_back, _ = surface_normal(torso_surf, uz(1.02), TAU - 0.25)
    t.append(cylinder("StrapDrop0", "leather", bag - along * 0.12 + Vector((0, 0, 0.1)), p_front + Vector((-0.02, 0, 0)), 0.009, segments=6))
    t.append(cylinder("StrapDrop1", "leather", bag + along * 0.12 + Vector((0, 0, 0.1)), p_back + Vector((-0.02, 0, 0)), 0.009, segments=6))
    torso = join("Torso", t, waist)

    # Head: sculpted face, short dark hair, trimmed beard, and the bush hat.
    hc = Vector((0, -0.008, 1.715))
    head_surf = head_surface(hc, 0.078, 0.097, 0.118, face_shape(gaunt=0.0, nose=1.1, chin=1.0, brow=1.1))
    u_of = head_surf.u_of_z
    h = [loft("HeadSkin", "skin", head_surf, 36, 48, rough=0.0007, rough_scale=30)]
    for k, sx in enumerate((-1, 1)):
        p, n = surface_normal(head_surf, u_of(0.003), FRONT + sx * 0.36)
        eye_c = p - n * 0.0075
        h.append(sphere("Eye%d" % k, "white", eye_c, (0.0125, 0.0125, 0.0125), 16, 8))
        h.append(sphere("Iris%d" % k, "hair", eye_c + n * 0.0108, (0.0055, 0.0055, 0.0035), 12, 6))
        h.append(strip_on("Lid%d" % k, "skin", head_surf, u_of(0.012), u_of(0.012), FRONT + sx * 0.2, FRONT + sx * 0.52, 0.007, 0.003, -0.001, wobble=0.0))
        h.append(strip_on("Brow%d" % k, "hair", head_surf, u_of(0.026), u_of(0.03), FRONT + sx * 0.14, FRONT + sx * 0.62, 0.009, 0.003, 0.0015, wobble=0.2))
        # Ear
        ear_c = hc + Vector((sx * 0.08, 0.012, -0.008))
        ear = sphere("Ear%d" % k, "skin", ear_c, (0.012, 0.024, 0.031), 14, 8)
        ear.rotation_euler = (math.radians(-8), 0, math.radians(-sx * 12))
        h.append(ear)
    # Short hair at the back and sides, under the hat.
    hair_lo = lambda a: u_of(-0.045 + 0.035 * bump(abs(angle_diff(a, FRONT)), 1.25, 0.3))
    h.append(shell("Hair", "hair", head_surf, hair_lo, u_of(0.1), FRONT + 1.22, FRONT + TAU - 1.22, offset=0.002, thick=0.006, nu=6, na=24, rough=0.0015))
    # Trimmed beard along the jaw and chin, and a moustache.
    beard_hi = lambda a: u_of(-0.079 + 0.04 * min(1.0, abs(angle_diff(a, FRONT)) / 0.75) + 0.045 * max(0.0, abs(angle_diff(a, FRONT)) - 1.0))
    h.append(shell("Beard", "hair", head_surf, u_of(-0.117), beard_hi, FRONT - 1.42, FRONT + 1.42, offset=0.001, thick=0.007, nu=6, na=28, rough=0.0015))
    h.append(shell("Moustache", "hair", head_surf, u_of(-0.064), u_of(-0.052), FRONT - 0.42, FRONT + 0.42, offset=0.001, thick=0.005, nu=2, na=8, rough=0.001))

    # Bush hat: a creased crown, a red band, a wide brim pinned up on the left side.
    brim_z = 1.792
    crown_prof = [(0.095, brim_z - 0.01), (0.094, brim_z + 0.04), (0.09, brim_z + 0.08), (0.078, brim_z + 0.105),
                  (0.05, brim_z + 0.117), (0.02, brim_z + 0.11), (0.0, brim_z + 0.105)]

    def crown_dent(u, a):
        da = angle_diff(a, FRONT)
        return -0.012 * u ** 2 * (bump(da, 0.55, 0.3) + bump(da, -0.55, 0.3)) + 0.002 * nz(a * 2, u * 3, 7.0)
    crown = lathe_surface((0, 0.0, 0), crown_prof, 1.0, 1.16, crown_dent)
    h.append(loft("HatCrown", "felt", crown, 14, 40, caps=(False, True), rough=0.0012, rough_scale=12))
    h.append(shell("HatBand", "red_cloth", crown, 0.03, 0.27, 0, TAU, offset=0.001, thick=0.005, nu=2, na=48))
    rows_n, cols = 7, 64
    inner, outer = [], []
    for i in range(rows_n):
        t_ = i / (rows_n - 1)
        r = 0.092 + 0.08 * t_
        ri, ro = [], []
        for j in range(cols):
            a = TAU * j / cols
            fold = bump(angle_diff(a, 0), 0, 0.5)            # left side (a = 0 is Blender -X) pinned up
            radial = Vector((-math.cos(a), -math.sin(a) * 1.16, 0))
            droop = -0.02 * t_ ** 2 * abs(math.sin(a)) + 0.003 * nz(a * 3, t_ * 2, 4.0)
            flat = Vector((-math.cos(a) * r, -math.sin(a) * r * 1.16, brim_z + droop))
            up = Vector((-math.cos(a) * (0.1 + 0.012 * t_), -math.sin(a) * (0.1 + 0.012 * t_) * 1.16, brim_z + (r - 0.092) * 0.95))
            p = flat.lerp(up, fold)
            n = Vector((0, 0, 1)).lerp(radial.normalized(), fold).normalized()
            ri.append(p)
            ro.append(p + n * 0.006)
        inner.append(ri)
        outer.append(ro)
    h.append(thick_patch("HatBrim", "felt", inner, outer, wrap=True))
    h.append(disc_on("HatPin", "brass", (-0.112, -0.005, brim_z + 0.04), (-1, 0, 0), 0.012, 0.004, 14))
    head = join("Head", h, neck)

    limbs, grips = [], {}
    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.22 * x, 0, 1.5)
        elbow = Vector((0.245 * x, 0.015, 1.2))
        wrist = Vector((0.26 * x, -0.035, 0.94))
        arm_sp = spine([(0.18 * x, 0.0, 1.535), (0.225 * x, 0.0, 1.48), elbow, wrist], ref=(1, 0, 0))
        arm_rows = [(0.0, 0.042, 0.042), (0.08, 0.05, 0.052), (0.3, 0.045, 0.048), (0.5, 0.038, 0.04), (0.62, 0.043, 0.041),
                    (0.8, 0.034, 0.03), (0.97, 0.027, 0.021), (1.0, 0.026, 0.02)]

        def arm_r(u, a, rows=arm_rows):
            rx, ry = table(rows, u)
            r = ellipse(rx, ry, a)
            r += 0.008 * bump(u, 0.3, 0.1) * max(0.0, math.sin(a))      # biceps
            r += 0.007 * bump(u, 0.64, 0.08) * bump(abs(a), 0.6, 0.6)    # forearm
            return r

        arm_surf = tube_surface(arm_sp, arm_r)
        arm = [loft("Arm" + side + "Skin", "skin", arm_surf, 40, 20, rough=0.0008, rough_scale=25)]
        # Short sleeve with a rolled cuff.
        arm.append(shell("Sleeve" + side, "khaki", arm_surf, 0.0, 0.33, 0, TAU, offset=lambda u, a: 0.003 + 0.006 * u, thick=0.004, nu=6, na=24, rough=0.0015))
        arm.append(shell("Cuff" + side, "khaki", arm_surf, 0.3, 0.37, 0, TAU, offset=0.008, thick=0.01, nu=2, na=24, rough=0.001))
        if side == "L":
            arm.append(shell("WatchStrap", "leather", arm_surf, 0.9, 0.935, 0, TAU, offset=0.002, thick=0.004, nu=1, na=24))
            p, n = surface_normal(arm_surf, 0.917, FRONT - 1.2)
            arm.append(disc_on("Watch", "brass", p + n * 0.004, n, 0.014, 0.006, 16))
            arm.append(disc_on("WatchFace", "ivory", p + n * 0.009, n, 0.011, 0.002, 16))
        M = hand_matrix(elbow - wrist, (x, 0, 0), mirror=(x < 0))
        hp, palm, grip = hand("H" + side, "skin", wrist, M, size=1.05, curl=(0.55, 0.7, 0.45), thumb_curl=0.35)
        arm += hp
        if side == "R":
            grips["ArmR hand grip"] = (tuple(grip), shoulder, tuple(M @ Vector((0, 1, 0))))
        limbs.append(join("Arm" + side, arm, shoulder))

        hip = (0.1 * x, 0, 0.95)
        knee = (0.105 * x, -0.015, 0.52)
        ankle = (0.11 * x, 0.005, 0.095)
        leg_sp = spine([(0.09 * x, 0.0, 1.0), hip, knee, ankle], ref=(1, 0, 0))
        leg_rows = [(0.0, 0.074, 0.076), (0.12, 0.078, 0.082), (0.4, 0.06, 0.062), (0.52, 0.048, 0.05), (0.58, 0.05, 0.052),
                    (0.7, 0.052, 0.058), (0.92, 0.035, 0.037), (1.0, 0.034, 0.036)]

        def leg_r(u, a, rows=leg_rows):
            rx, ry = table(rows, u)
            r = ellipse(rx, ry, a)
            r += 0.042 * bump(u, 0.27, 0.11) * max(0.0, math.cos(a) * x) ** 1.3                   # jodhpur flare (outside of the thigh)
            r += 0.006 * bump(u, 0.55, 0.04) * max(0.0, math.sin(a))                                # knee
            r += 0.003 * nz(a * 2, u * 14, 3.0 + x)                                                 # creases
            return r

        leg_surf = tube_surface(leg_sp, leg_r)
        boot_top = 0.6
        leg = [loft("Leg" + side + "Cloth", "tan_cloth", leg_surf, 36, 24, u1=boot_top + 0.06, caps=(True, False), rough=0.0015, rough_scale=18)]
        # Tall lace-up boots.
        leg.append(shell("BootShaft" + side, "leather", leg_surf, boot_top, 1.0, 0, TAU, offset=lambda u, a: 0.004 + 0.004 * (1 - u), thick=0.006, nu=10, na=24, rough=0.001))
        leg.append(shell("BootCuff" + side, "leather", leg_surf, boot_top - 0.01, boot_top + 0.025, 0, TAU, offset=0.009, thick=0.006, nu=1, na=24))
        foot_surf = foot_surface((0.11 * x, 0.05, 0.065), (0.115 * x, -0.205, 0.042),
                                 [(0, 0.038), (0.2, 0.046), (0.55, 0.048), (0.8, 0.05), (0.95, 0.042), (1, 0.025)],
                                 [(0, 0.045), (0.2, 0.06), (0.55, 0.045), (0.8, 0.032), (0.95, 0.026), (1, 0.017)], 0.014)
        leg.append(loft("Boot" + side, "leather", foot_surf, 22, 18, rough=0.0008, rough_scale=20))
        leg.append(shell("Sole" + side, "black", foot_surf, 0.0, 1.0, math.pi + 0.15, TAU - 0.15, offset=-0.002, thick=0.014, nu=12, na=8))
        leg.append(shell("Heel" + side, "black", foot_surf, 0.0, 0.25, math.pi + 0.3, TAU - 0.3, offset=0.01, thick=0.012, nu=3, na=6))
        # Laces criss-crossing up the front of the boot.
        prev = None
        for k in range(9):
            u = boot_top + 0.04 + k * 0.042
            pl, nl = surface_normal(leg_surf, u, FRONT - 0.32)
            pr, nr = surface_normal(leg_surf, u, FRONT + 0.32)
            off = 0.004 + 0.004 * (1 - u) + 0.0075
            pl, pr = pl + nl * off, pr + nr * off
            leg.append(sphere("EyeletL%s%d" % (side, k), "brass", pl, (0.004, 0.004, 0.004), 8, 4))
            leg.append(sphere("EyeletR%s%d" % (side, k), "brass", pr, (0.004, 0.004, 0.004), 8, 4))
            if prev:
                leg.append(cylinder("LaceA%s%d" % (side, k), "rope", prev[0], pr, 0.0025, segments=5))
                leg.append(cylinder("LaceB%s%d" % (side, k), "rope", prev[1], pl, 0.0025, segments=5))
            prev = (pl, pr)
        limbs.append(join("Leg" + side, leg, hip))

    arm_l, leg_l, arm_r, leg_r = limbs
    objects = [torso, head, arm_l, arm_r, leg_l, leg_r]
    report("player_oklahoma", objects, grips)
    export("player_oklahoma", objects)


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for build in (build_mummy, build_anubis, build_oklahoma, build_skeleton):
        if which and build.__name__ not in which:
            continue
        build()
    print("All characters exported to", OUT)
