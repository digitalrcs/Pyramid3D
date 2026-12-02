# build_collectibles.py
# Small treasures that the player finds inside broken clay pots: deben weights,
# amulets, a signet ring, an ushabti, a broad collar and a bundle of herbs.
# Hieroglyphs are real glyphs from the Noto Sans Egyptian Hieroglyphs font in
# ArtSource/Fonts (see build_treasures.py). Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_collectibles.py
#
# Each model is built at real size in metres, +Z up, front facing Blender -Y,
# resting with its base at z = 0, and exported as ONE joined object named
# "Item" to Assets/Resources/Models/<name>.fbx. Materials are matched by name
# in the game, which swaps in its own materials.

import math
import os
import random
import sys
import unicodedata

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import (cylinder, export, finish, join, lathe, link, mesh_object,  # noqa: E402
                          select_only, sphere, torus)

FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf")


def G(*codes):
    """Hieroglyphs by Gardiner code, e.g. G("Q001", "D004") for Osiris."""
    return "".join(unicodedata.lookup("EGYPTIAN HIEROGLYPH " + c) for c in codes)


# ----- Geometry helpers -----

def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def bake(obj, matrix):
    """Applies a matrix straight to an object's mesh data (object stays at identity)."""
    obj.data.transform(matrix)
    obj.data.update()
    return obj


def catmull(points, per_seg=6, closed=False):
    """Catmull-Rom interpolation of a list of equal-length tuples (points, radii, sections)."""
    pts = [list(p) for p in points]
    n = len(pts)

    def at(i):
        return pts[i % n] if closed else pts[max(0, min(n - 1, i))]

    out = []
    for i in range(n if closed else n - 1):
        p0, p1, p2, p3 = at(i - 1), at(i), at(i + 1), at(i + 2)
        for k in range(per_seg):
            t = k / per_seg
            t2, t3 = t * t, t * t * t
            out.append([0.5 * (2 * b + (-a + c) * t + (2 * a - 5 * b + 4 * c - d) * t2 + (-a + 3 * b - 3 * c + d) * t3)
                        for a, b, c, d in zip(p0, p1, p2, p3)])
    if not closed:
        out.append(pts[-1])
    return out


def path_tube(name, mat, points, radius, radii=None, sides=8, closed=False, per_seg=0):
    """A watertight tube along a path (parallel-transport frames, capped ends). per_seg > 0 smooths the path."""
    radii = list(radii) if radii else [radius] * len(points)
    data = [list(p) + [r] for p, r in zip(points, radii)]
    if per_seg:
        data = catmull(data, per_seg, closed)
    pts = [Vector(d[:3]) for d in data]
    rs = [d[3] for d in data]
    n = len(pts)
    tang = []
    for i in range(n):
        t = (pts[(i + 1) % n] - pts[i - 1]) if closed else (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
        tang.append(t.normalized())
    ref = Vector((0, 0, 1)) if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = [(ref - tang[0] * ref.dot(tang[0])).normalized()]
    for i in range(1, n):
        v = tang[i - 1].rotation_difference(tang[i]) @ nrm[-1]
        nrm.append((v - tang[i] * v.dot(tang[i])).normalized())
    twist = 0.0
    if closed:
        v = tang[-1].rotation_difference(tang[0]) @ nrm[-1]
        b0 = tang[0].cross(nrm[0])
        twist = math.atan2(v.dot(b0), v.dot(nrm[0]))
    bm = bmesh.new()
    rings = []
    for i in range(n):
        nv = Matrix.Rotation(-twist * i / n, 3, tang[i]) @ nrm[i] if closed else nrm[i]
        bv = tang[i].cross(nv)
        rings.append([bm.verts.new(pts[i] + rs[i] * (math.cos(2 * math.pi * k / sides) * nv +
                                                     math.sin(2 * math.pi * k / sides) * bv)) for k in range(sides)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(sides):
            bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    if not closed:
        for ring, p in ((rings[0], pts[0]), (rings[-1], pts[-1])):
            c = bm.verts.new(p)
            for k in range(sides):
                bm.faces.new((ring[k], ring[(k + 1) % sides], c))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), mat)


def flat_shape(name, mat, loops, extrude, bevel=0.0, per_seg=4, smooth=True, bevel_res=2):
    """A flat plate in the XY plane (thickness along Z) from closed outlines; inner loops become holes."""
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "2D"
    cu.fill_mode = "BOTH"
    cu.extrude = extrude
    cu.bevel_depth = bevel
    cu.bevel_resolution = bevel_res
    for loop in loops:
        pts = catmull(loop, per_seg, closed=True) if smooth else [list(p) for p in loop]
        sp = cu.splines.new("POLY")
        sp.points.add(len(pts) - 1)
        for p, (x, y) in zip(sp.points, pts):
            p.co = (x, y, 0.0, 1.0)
        sp.use_cyclic_u = True
    obj = link(bpy.data.objects.new(name, cu))
    select_only([obj])
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.view_layer.objects.active
    return finish(obj, mat)


def glyph_mesh(text, height, depth, mat, bevel=0.0, res=2, max_width=None):
    """Hieroglyph text as a mesh lying in the XY plane, centred on the origin, relief along +-Z."""
    font = bpy.data.fonts.load(FONT, check_existing=True)
    cu = bpy.data.curves.new("Glyph", "FONT")
    cu.font = font
    cu.body = text
    cu.size = 1.0
    cu.resolution_u = res
    obj = link(bpy.data.objects.new("Glyph", cu))
    bpy.context.view_layer.update()
    w, h = obj.dimensions.x, obj.dimensions.y
    k = height / h
    if max_width and w * k > max_width:
        k = max_width / w
    cu.size = k
    cu.extrude = depth
    cu.bevel_depth = bevel
    cu.bevel_resolution = 0
    select_only([obj])
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.view_layer.objects.active
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    bake(obj, Matrix.Translation((-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, 0)))
    return finish(obj, mat, smooth=False)


def carve(obj, cutters):
    """Engraves: subtracts each cutter from obj with an exact boolean, then deletes the cutters."""
    for cutter in cutters:
        mod = obj.modifiers.new("Carve", "BOOLEAN")
        mod.operation = "DIFFERENCE"
        mod.solver = "EXACT"
        mod.object = cutter
        select_only([obj])
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for cutter in cutters:
        bpy.data.objects.remove(cutter, do_unlink=True)
    mat = obj.data.materials[0].name
    return finish(obj, mat)


def place(obj, location=(0, 0, 0), rotation=(0, 0, 0), scale=1.0):
    """Bakes a scale, then XYZ rotation (degrees), then translation into the mesh."""
    rot = Matrix.Rotation(math.radians(rotation[2]), 4, "Z") @ Matrix.Rotation(math.radians(rotation[1]), 4, "Y") @ \
        Matrix.Rotation(math.radians(rotation[0]), 4, "X")
    return bake(obj, Matrix.Translation(location) @ rot @ Matrix.Scale(scale, 4))


def bounds(obj):
    vs = [v.co for v in obj.data.vertices]
    return (Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))),
            Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs))))


def settle(obj):
    """Centres the item over the origin in X and Y and rests its lowest point on z = 0."""
    lo, hi = bounds(obj)
    return bake(obj, Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))


def ship(filename, parts, post=None):
    if os.environ.get("COLLECT_DEBUG"):  # per-part triangle budget
        tally = {}
        for part in parts:
            key = part.name.split(".")[0]
            tally[key] = tally.get(key, 0) + tri_count(part)
        print("  parts:", sorted(tally.items(), key=lambda kv: -kv[1])[:12])
    obj = join("Item", parts)
    if post:
        post(obj)
    settle(obj)
    lo, hi = bounds(obj)
    size = hi - lo
    print("ITEM %-14s tris=%5d size=%.1f x %.1f x %.1f cm" % (filename, tri_count(obj), size.x * 100, size.y * 100, size.z * 100))
    export(filename, [obj])
    for data in (bpy.data.meshes, bpy.data.curves):
        for block in list(data):
            if block.users == 0:
                data.remove(block)


# ----- Deben weights -----

def deben(metal, radius, profile, front_text, back_text, glyph_h, beads):
    zc = radius
    disc = lathe("Disc", metal, profile, 72)
    disc.rotation_euler = (math.pi / 2, 0, 0)
    disc.location = (0, 0, zc)
    field = profile[0][1]
    parts = [disc]
    for side, text in ((-1, front_text), (1, back_text)):
        g = glyph_mesh(text, glyph_h, 0.00035, metal, bevel=0.00012, res=3, max_width=2 * radius * 0.7)
        m = Matrix.Translation((0, side * field, zc))
        if side > 0:
            m = m @ Matrix.Rotation(math.pi, 4, "Z")
        bake(g, m @ Matrix.Rotation(math.pi / 2, 4, "X"))
        parts.append(g)
        if beads:
            ring_r = radius * 0.738
            for i in range(beads):
                a = 2 * math.pi * i / beads
                parts.append(sphere("Bead", metal, (ring_r * math.cos(a), side * (field + 0.0001), zc + ring_r * math.sin(a)),
                                    (0.00065, 0.00045, 0.00065), segments=6, rings=4))
    return parts


def build_silver_deben():
    # 5 cm across, 6 mm thick: a recessed field inside a raised rim, with a beaded border.
    profile = [(0, 0.0022), (0.0195, 0.0022), (0.0202, 0.0025), (0.0210, 0.0030), (0.0238, 0.0030),
               (0.0247, 0.0025), (0.0250, 0.0015), (0.0250, -0.0015), (0.0247, -0.0025), (0.0238, -0.0030),
               (0.0210, -0.0030), (0.0202, -0.0025), (0.0195, -0.0022), (0, -0.0022)]
    # Nefer ("good, perfect") on the front; the netjer god-flag on the back.
    ship("silver_deben", deben("silver", 0.025, profile, G("F035"), G("R008"), 0.026, 30))


def build_copper_deben():
    # Thicker (8 mm) and plainer, soft cast edges: the was-sceptre, and three tally strokes on the back.
    profile = [(0, 0.0031), (0.0188, 0.0031), (0.0200, 0.0035), (0.0210, 0.0040), (0.0230, 0.0040),
               (0.0244, 0.0034), (0.0250, 0.0022), (0.0251, 0.0), (0.0250, -0.0022), (0.0244, -0.0034),
               (0.0230, -0.0040), (0.0210, -0.0040), (0.0200, -0.0035), (0.0188, -0.0031), (0, -0.0031)]
    ship("copper_deben", deben("copper", 0.025, profile, G("S040"), G("Z001", "Z001", "Z001"), 0.03, 0))


# ----- Scarab (shared by the amulet and the ring bezel) -----

SCARAB = (0.0, -0.0010, 0.0136, 0.0192, 0.0098, 2.3)  # centre x, y, half-width, half-length, height, superellipse exponent
BASE_TOP = 0.0018


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def back_z(x, y):
    """Height of the carved scarab back at (x, y): one smooth oval, the head sloping down at the front."""
    cx, cy, rx, ry, h, n = SCARAB
    d = math.hypot((x - cx) / rx, (y - cy) / ry)
    if d >= 1:
        return BASE_TOP
    shape = (1 - d ** n) ** (1 / n)
    shape *= 1 - 0.55 * smoothstep(-0.0105, -0.0200, y)  # the head
    shape *= 1 - 0.06 * smoothstep(-0.0020, -0.0080, y)  # thorax a little lower than the wing cases
    return BASE_TOP + h * shape


def surface_path(points_xy, lift):
    return [(x, y, back_z(x, y) + lift) for x, y in points_xy]


def outline_point(theta_deg, frac, lift):
    cx, cy, rx, ry, h, n = SCARAB
    x = cx + frac * rx * math.cos(math.radians(theta_deg))
    y = cy + frac * ry * math.sin(math.radians(theta_deg))
    return (x, y, back_z(x, y) + lift)


def scarab(body="lapis", trim="gold", base="gold", legs_mat="gold", signet=None, lite=False):
    """A carved scarab 4 cm long (head toward -Y) on a thin oval base, returned as one object.
    The back is one smooth oval with incised divisions (head, thorax, wing cases), as real scarabs
    are carved. lite=True drops the legs and finer lines for tiny uses such as a ring bezel."""
    cx, cy, rx, ry, h, n = SCARAB
    step = 10 if lite else 7.5
    prof = [(0, 0)]
    a = 0.0
    while a < 90:
        prof.append((math.cos(math.radians(a)) ** (2 / n), math.sin(math.radians(a)) ** (2 / n)))
        a += step
    prof.append((0, 1))
    back = lathe("Back", body, prof, 28 if lite else 48)
    bake(back, Matrix.Translation((cx, cy, BASE_TOP)) @ Matrix.Diagonal((rx, ry, h, 1)))
    for v in back.data.vertices:
        if v.co.z > BASE_TOP + 1e-6:
            v.co.z = back_z(v.co.x, v.co.y)
    back.data.update()

    # Incised lines: head from thorax, thorax from wing cases, the line between the wing cases,
    # shoulder notches, a line along each wing case, the clypeus divisions; then the serrated
    # front edge and the notches that set the head off from the thorax corners.
    g = 0.00045
    cuts = [path_tube("HeadLine", body, surface_path([(-0.0092, -0.0140), (-0.0046, -0.0154), (0, -0.0158), (0.0046, -0.0154), (0.0092, -0.0140)], 0), g, sides=6, per_seg=3),
            path_tube("Thorax", body, surface_path([(-0.0136, -0.0024), (-0.0068, -0.0031), (0, -0.0033), (0.0068, -0.0031), (0.0136, -0.0024)], 0), g, sides=6, per_seg=3),
            path_tube("Median", body, surface_path([(0, -0.0033 + i * 0.0021) for i in range(10)], 0), g, sides=6)]
    for s in (-1, 1):
        cuts.append(path_tube("Shoulder", body, surface_path([(s * 0.0088, -0.0030), (s * 0.0100, -0.0010), (s * 0.0112, -0.0029)], 0), g * 0.85, sides=6))
        cuts.append(cylinder("Notch", body, (s * 0.0128, -0.0150, 0.0), (s * 0.0128, -0.0150, 0.012), 0.0019, segments=12))
        if not lite:
            cuts.append(path_tube("Stria", body, surface_path([(s * 0.0108, 0.0002), (s * 0.0110, 0.0060), (s * 0.0095, 0.0120), (s * 0.0058, 0.0158)], 0), g * 0.9,
                                  sides=6, per_seg=3))
            cuts.append(path_tube("Clypeus", body, surface_path([(s * 0.0032, -0.0157), (s * 0.0038, -0.0188)], 0), g * 0.8, sides=6))
    for a in (-34, -17, 0, 17, 34):
        px, py, _ = outline_point(-90 + a, 1.0, 0)
        cuts.append(cylinder("Tooth", body, (px, py, 0.0), (px, py, 0.012), 0.0006, segments=8))
    carve(back, cuts)

    # Oval base plate with a softly rounded edge, and a gold band round the foot of the carving.
    plate = lathe("Base", base, [(0, 0), (0.96, 0), (1.0, 0.0004), (1.0, 0.0014), (0.97, BASE_TOP), (0, BASE_TOP)], 32 if lite else 48, (cx, cy, 0))
    plate.scale = (rx + 0.0012, ry + 0.0012, 1)
    parts = [back, plate]
    steps = 48 if lite else 72
    band = [outline_point(360 * i / steps, 1.0, 0.0) for i in range(steps)]
    band = [(x + 0.0003 * math.cos(2 * math.pi * i / steps), y + 0.0003 * math.sin(2 * math.pi * i / steps), BASE_TOP + 0.0005) for i, (x, y, z) in enumerate(band)]
    parts.append(path_tube("Band", trim, band, 0.00075, sides=5 if lite else 6, closed=True))

    # Legs carved against the sides (thigh high on the body, foot down on the band), and eyes.
    for s in (-1, 1):
        for a0, a1, a2 in (() if lite else ((-46, -57, -72), (-12, -4, 8), (24, 36, 50))):
            # Interpolate in (angle, distance) and drop every point onto the carving so the leg hugs it.
            ctrl = catmull([(a0, 0.87, 0.0006), (a1, 0.95, 0.00048), (a2, 1.01, 0.00036)], 4)
            pts = [outline_point(a, f, r * 0.35) for a, f, r in ctrl]
            if s < 0:
                pts = [(-x, y, z) for x, y, z in pts]
            parts.append(path_tube("Leg", legs_mat, pts, 0.0005, radii=[r for a, f, r in ctrl], sides=6))
        ex, ey = s * 0.0086, -0.0150
        parts.append(sphere("Eye", trim, (ex, ey, back_z(ex, ey) + 0.0002), (0.0011, 0.0011, 0.0009), segments=8 if lite else 10, rings=6))

    if signet:
        g = glyph_mesh(signet, 0.026, 0.0, trim, res=2, max_width=0.017)
        place(g, (0, cy, -0.00005), (180, 0, 90))  # gold inlay face down, along the length of the base
        parts.append(g)
    return join("Scarab", parts)


def build_scarab_amulet():
    obj = scarab()
    ship("scarab_amulet", [obj], post=lambda o: fit_size(o, 1, 0.040))


def fit_size(obj, axis, size):
    lo, hi = bounds(obj)
    bake(obj, Matrix.Scale(size / (hi - lo)[axis], 4))


# ----- Signet ring -----

def build_gold_ring():
    # A swivel ring: a gold hoop, thicker at the bottom, whose tapered ends pass through a jade
    # scarab on a gold axle; the scarab is turned toward the front to show its back.
    R, zc = 0.0108, 0.0123
    axle_z, axle_x = 0.0236, 0.0084
    arc = []
    for i in range(41):
        t = math.radians(-146 + 292 * i / 40)
        arc.append((R * math.sin(t), 0.0, zc - R * math.cos(t)))
    radii = [0.0007 + 0.00085 * math.cos(math.radians(-146 + 292 * i / 40) / 2) ** 2 for i in range(41)]
    pts = [(-axle_x, 0, axle_z), (-0.0078, 0, axle_z - 0.0018)] + arc + [(0.0078, 0, axle_z - 0.0018), (axle_x, 0, axle_z)]
    rads = [0.0006, 0.00065] + radii + [0.00065, 0.0006]
    parts = [path_tube("Hoop", "gold", pts, 0.001, radii=rads, sides=10, per_seg=2)]
    # Wire wound around each end of the hoop, knobs and axle.
    for s in (-1, 1):
        a = Vector(arc[0] if s < 0 else arc[-1])
        b = Vector((s * 0.0078, 0, axle_z - 0.0018))
        axis = (b - a)
        side = axis.cross(Vector((0, 1, 0))).normalized()
        up = Vector((0, 1, 0))
        coil = []
        for k in range(31):
            f = 0.15 + 0.7 * k / 30
            ang = 2 * math.pi * k / 8
            coil.append(a + axis * f + 0.00095 * (math.cos(ang) * side + math.sin(ang) * up))
        parts.append(path_tube("Coil", "gold", coil, 0.00028, sides=5))
        parts.append(sphere("Knob", "gold", (s * (axle_x + 0.0003), 0, axle_z), (0.0010, 0.0010, 0.0010), segments=12, rings=8))
        parts.append(cylinder("Collet", "gold", (s * 0.0058, 0, axle_z), (s * 0.0068, 0, axle_z), 0.0012, segments=14))
    parts.append(cylinder("Axle", "gold", (-axle_x, 0, axle_z), (axle_x, 0, axle_z), 0.00045, segments=8))

    # Menkheperre (the throne name of Thutmose III, the commonest name on scarabs) as the seal.
    bezel = scarab(body="jade", trim="gold", base="jade", legs_mat="gold", signet=G("N005", "Y005", "L001"), lite=True)
    lo, hi = bounds(bezel)
    k = 0.0118 / (hi.y - lo.y)
    # Centre its thickness on the axle, lay its length along X, then swivel it to face the front.
    bake(bezel, Matrix.Translation((0, -(lo.y + hi.y) / 2, -0.0045)))
    bake(bezel, Matrix.Translation((0, 0, axle_z)) @ Matrix.Rotation(math.radians(55), 4, "X") @
         Matrix.Rotation(math.radians(90), 4, "Z") @ Matrix.Scale(k, 4))
    parts.append(bezel)
    ship("gold_ring", parts)


# ----- Ushabti -----

def spow(v, e):
    return math.copysign(abs(v) ** e, v)


class Body:
    """A mummiform body: superellipse cross-sections (z, rx, ry, yoff) smoothly lofted, front toward -Y."""

    def __init__(self, sections, expo=2.6, per_seg=3):
        self.secs = catmull(sections, per_seg)
        self.e = 2.0 / expo
        self._tables = {}

    def dims(self, z):
        s = self.secs
        if z <= s[0][0]:
            return s[0][1:]
        for a, b in zip(s, s[1:]):
            if a[0] <= z <= b[0]:
                f = (z - a[0]) / (b[0] - a[0]) if b[0] > a[0] else 0
                return [a[i] + (b[i] - a[i]) * f for i in (1, 2, 3)]
        return s[-1][1:]

    def curve(self, t, rx, ry, yoff):
        return Vector((rx * spow(math.sin(t), self.e), yoff - ry * spow(math.cos(t), self.e), 0.0))

    def point(self, s, z, off=0.0):
        """Point on the surface at arc length s from the front centre line, height z, pushed out by off."""
        rx, ry, yoff = self.dims(z)
        steps = 400
        ts = [math.pi * i / steps for i in range(steps + 1)]
        prev = self.curve(0, rx, ry, yoff)
        acc = 0.0
        t_hit = math.pi
        target = abs(s)
        for t in ts[1:]:
            p = self.curve(t, rx, ry, yoff)
            seg = (p - prev).length
            if acc + seg >= target:
                f = (target - acc) / seg if seg > 0 else 0
                t_hit = t - (1 - f) * (math.pi / steps)
                break
            acc += seg
            prev = p
        t = math.copysign(t_hit, s)
        p = self.curve(t, rx, ry, yoff)
        tan = self.curve(t + 0.002, rx, ry, yoff) - self.curve(t - 0.002, rx, ry, yoff)
        n = Vector((tan.y, -tan.x, 0)).normalized()
        if n.dot(p - Vector((0, yoff, 0))) < 0:
            n = -n
        return Vector((p.x, p.y, z)) + n * off

    def mesh(self, name, mat, segments=36):
        bm = bmesh.new()
        rings = []
        for z, rx, ry, yoff in self.secs:
            rings.append([bm.verts.new(self.curve(2 * math.pi * i / segments, rx, ry, yoff) + Vector((0, 0, z)))
                          for i in range(segments)])
        for a, b in zip(rings, rings[1:]):
            for i in range(segments):
                bm.faces.new((a[i], a[(i + 1) % segments], b[(i + 1) % segments], b[i]))
        for ring, sec in ((rings[0], self.secs[0]), (rings[-1], self.secs[-1])):
            c = bm.verts.new((0, sec[3], sec[0]))
            for i in range(segments):
                bm.faces.new((ring[i], ring[(i + 1) % segments], c))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        return finish(mesh_object(name, bm), mat)

    def wrap(self, obj, s0, z0, off):
        """Bends a mesh drawn in the XZ plane (relief along -Y) onto the surface, centred at (s0, z0)."""
        for v in obj.data.vertices:
            v.co = self.point(s0 + v.co.x, z0 + v.co.z, off - v.co.y)
        obj.data.update()
        return obj

    def patch(self, name, mat, s_range, z_range, off_in, off_out, ns=12, nz=2, s_top=None):
        """A thin painted band lying on the surface (a trapezoid when s_top gives the top edge's range)."""
        s_top = s_top or s_range
        bm = bmesh.new()
        grid = {}
        for layer, off in ((0, off_in), (1, off_out)):
            for i in range(ns + 1):
                for j in range(nz + 1):
                    lo_s = s_range[0] + (s_top[0] - s_range[0]) * j / nz
                    hi_s = s_range[1] + (s_top[1] - s_range[1]) * j / nz
                    s = lo_s + (hi_s - lo_s) * i / ns
                    z = z_range[0] + (z_range[1] - z_range[0]) * j / nz
                    grid[layer, i, j] = bm.verts.new(self.point(s, z, off))
        for layer in (0, 1):
            for i in range(ns):
                for j in range(nz):
                    f = [grid[layer, i, j], grid[layer, i + 1, j], grid[layer, i + 1, j + 1], grid[layer, i, j + 1]]
                    bm.faces.new(f if layer else f[::-1])
        for i in range(ns):
            for j, flip in ((0, False), (nz, True)):
                f = [grid[0, i, j], grid[0, i + 1, j], grid[1, i + 1, j], grid[1, i, j]]
                bm.faces.new(f[::-1] if flip else f)
        for j in range(nz):
            for i, flip in ((0, True), (ns, False)):
                f = [grid[0, i, j], grid[0, i, j + 1], grid[1, i, j + 1], grid[1, i, j]]
                bm.faces.new(f[::-1] if flip else f)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        return finish(mesh_object(name, bm), mat, smooth=False)


def build_ushabti():
    body = Body([(0.000, 0.0112, 0.0082, 0.0000), (0.004, 0.0117, 0.0087, -0.0003), (0.012, 0.0114, 0.0090, -0.0008),
                 (0.021, 0.0110, 0.0084, -0.0004), (0.035, 0.0119, 0.0086, 0.0), (0.050, 0.0129, 0.0089, 0.0),
                 (0.062, 0.0138, 0.0092, 0.0), (0.072, 0.0150, 0.0097, 0.0), (0.080, 0.0162, 0.0103, 0.0),
                 (0.087, 0.0171, 0.0106, 0.0003), (0.092, 0.0166, 0.0101, 0.0005), (0.096, 0.0130, 0.0086, 0.0008),
                 (0.099, 0.0075, 0.0062, 0.0010), (0.1005, 0.0030, 0.0030, 0.0010)], per_seg=2)
    parts = [body.mesh("Body", "jade", 28)]

    # Tripartite wig, its two front lappets, and the face.
    wig = Body([(0.0865, 0.0128, 0.0098, 0.0024), (0.091, 0.0138, 0.0108, 0.0014), (0.100, 0.0142, 0.0112, 0.0008),
                (0.108, 0.0138, 0.0108, 0.0008), (0.1135, 0.0121, 0.0095, 0.0010), (0.1175, 0.0088, 0.0072, 0.0012),
                (0.1196, 0.0040, 0.0034, 0.0012)], expo=2.2, per_seg=3)
    parts.append(wig.mesh("Wig", "jade", 24))
    for s in (-1, 1):
        lap = Body([(0.0852, 0.0028, 0.0018, 0.0), (0.0870, 0.0036, 0.0026, 0.0), (0.0960, 0.0037, 0.0028, 0.0),
                    (0.1030, 0.0034, 0.0024, 0.0005), (0.1080, 0.0030, 0.0014, 0.0012), (0.1110, 0.0018, 0.0008, 0.0016)], expo=2.4, per_seg=2)
        lappet = lap.mesh("Lappet", "jade", 16)
        bake(lappet, Matrix.Translation((s * 0.0090, -0.0094, 0.095)) @ Matrix.Rotation(math.radians(-s * 4), 4, "Y") @
             Matrix.Translation((0, 0, -0.095)))
        parts.append(lappet)
        for z in (0.0885, 0.0915, 0.0945, 0.0975, 0.1005):  # painted wig striations across each lappet
            row = [(s * 0.0090 + x, -0.0094 - 0.00295 * max(0.0, 1 - abs(x / 0.0037) ** 2.4) ** (1 / 2.4), z)
                   for x in (-0.0030, -0.0018, 0.0, 0.0018, 0.0030)]
            parts.append(path_tube("Stripe", "black", row, 0.00028, sides=5))
    parts.append(sphere("Face", "jade", (0, -0.0098, 0.1035), (0.0062, 0.0036, 0.0080), segments=16, rings=10))
    parts.append(sphere("Nose", "jade", (0, -0.0132, 0.1026), (0.0010, 0.0011, 0.0019), segments=8, rings=6))
    for s in (-1, 1):
        parts.append(sphere("Eye", "black", (s * 0.0024, -0.0128, 0.1048), (0.0013, 0.0004, 0.00055), segments=10, rings=6))
        parts.append(path_tube("Brow", "black", [(s * 0.0010, -0.0131, 0.1066), (s * 0.0025, -0.0132, 0.1070), (s * 0.0040, -0.0127, 0.1064)],
                               0.00025, sides=5, per_seg=3))
    parts.append(path_tube("Mouth", "black", [(-0.0012, -0.0131, 0.0994), (0, -0.0133, 0.0993), (0.0012, -0.0131, 0.0994)], 0.0002, sides=5))

    # Arms crossed on the chest, fists holding hoes whose blades rest on the shoulders.
    arm_off = 0.0013
    for s, lift in ((1, 0.0), (-1, 0.0009)):
        elbow, wrist, fist = (s * 0.0148, 0.0702), (-s * 0.0018, 0.0812), (-s * 0.0060, 0.0834)
        path = [body.point(s * 0.0190, 0.0760, 0.0), body.point(*elbow, arm_off),
                body.point(s * 0.0068, 0.0752, arm_off + lift), body.point(*wrist, arm_off + lift)]
        parts.append(path_tube("Arm", "jade", path, 0.002, radii=[0.0010, 0.0021, 0.0019, 0.0016], sides=10, per_seg=4))
        parts.append(sphere("Fist", "jade", body.point(fist[0], fist[1], arm_off + lift + 0.0004), (0.0024, 0.0019, 0.0023), segments=12, rings=8))
        # The hoe handle rises from the fist over the shoulder on the fist's own side.
        hs = -s
        handle = [body.point(hs * 0.0064, 0.0810, arm_off + lift + 0.0014), body.point(hs * 0.0122, 0.0850, 0.0010),
                  body.point(hs * 0.0156, 0.0900, 0.0007)]
        parts.append(path_tube("Hoe", "black", handle, 0.0005, sides=6, per_seg=3))
        # Blade hanging from the top of the handle: wide cutting edge below, narrow at the haft.
        parts.append(body.patch("HoeBlade", "black", sorted((hs * 0.0136, hs * 0.0178)), (0.0866, 0.0904), 0.0001, 0.0005, ns=4, nz=2,
                                s_top=sorted((hs * 0.0150, hs * 0.0162))))

    # Painted inscription: a column naming "the Osiris" and four bands of the shabti spell.
    paint_in, paint_out = -0.0001, 0.00022
    for z in (0.0140, 0.0245, 0.0350, 0.0455, 0.0560):
        parts.append(body.patch("Line", "black", (-0.0150, 0.0150), (z - 0.00045, z + 0.00045), paint_in, paint_out, ns=12, nz=1))
    for s in (-1, 1):
        parts.append(body.patch("Column", "black", (s * 0.0046 - 0.00045, s * 0.0046 + 0.00045), (0.0560, 0.0712), paint_in, paint_out, ns=1, nz=8))
    parts.append(body.patch("ColumnTop", "black", (-0.0046, 0.0046), (0.0708, 0.0716), paint_in, paint_out, ns=6, nz=1))
    rows = [G("M017", "M017", "G001", "X001", "N035"), G("Q003", "N035", "D021", "X001", "A001"),
            G("G017", "Z001", "N035", "S029", "F035"), G("I009", "D046", "N035", "G043", "X001")]
    for i, text in enumerate(rows):
        zc = 0.0560 - 0.0105 * (i + 0.5)
        g = glyph_mesh(text, 0.0068, 0.0, "black", res=2, max_width=0.0270)
        place(g, rotation=(90, 0, 0))
        parts.append(body.wrap(g, 0.0, zc, 0.00016))
    for code, zc in (("A040", 0.0598), ("D004", 0.0642), ("Q001", 0.0680)):
        g = glyph_mesh(G(code), 0.0034, 0.0, "black", res=2, max_width=0.0072)
        place(g, rotation=(90, 0, 0))
        parts.append(body.wrap(g, 0.0, zc, 0.00016))

    # Seed basket painted on the back.
    lo_y = body.dims(0.083)[1] + body.dims(0.083)[2]
    parts.append(body_box("Basket", "black", (0, lo_y + 0.0002, 0.0820), (0.0075, 0.0012, 0.0062)))
    ship("ushabti", parts)


def body_box(name, mat, location, size):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.15, segments=2, affect="EDGES")
    obj = mesh_object(name, bm)
    bake(obj, Matrix.Translation(location) @ Matrix.Diagonal((*size, 1.0)))
    return finish(obj, mat)


# ----- Broad collar -----

def arc_tube(name, mat, radius, minor, a0=180, a1=360, steps=48, sides=5):
    pts = [(radius * math.cos(math.radians(a0 + (a1 - a0) * i / steps)), radius * math.sin(math.radians(a0 + (a1 - a0) * i / steps)), 0)
           for i in range(steps + 1)]
    return path_tube(name, mat, pts, minor, sides=sides)


def build_broad_collar():
    # Built lying flat (face up +Z) with the open neck side toward +Y, then tilted 30 degrees
    # so it faces the viewer.
    parts = [arc_tube("InnerCord", "gold", 0.0532, 0.0011, steps=40, sides=5)]
    rows = [(0.0575, ["lapis"]), (0.0655, ["jade", "jade", "gold"]), (0.0735, ["amber"]), (0.0815, ["lapis", "gold"])]
    bead_r = 0.0021
    for r, pattern in rows:
        count = int(math.pi * r / (2 * bead_r + 0.0004))
        step = 180.0 / count
        for i in range(count):
            a = math.radians(180 + step * (i + 0.5))
            d = Vector((math.cos(a), math.sin(a), 0))
            parts.append(cylinder("Bead", pattern[i % len(pattern)], d * (r - 0.0031), d * (r + 0.0031), bead_r, segments=5))
    for r in (0.0615, 0.0695, 0.0775, 0.0857):
        parts.append(arc_tube("Divider", "gold", r, 0.0007, steps=32, sides=3))
    # Outer row of drop beads hanging from the last cord.
    drop_prof = [(0, 0), (0.0013, 0.0010), (0.0026, 0.0054), (0.0018, 0.0090), (0, 0.0106)]
    count = int(math.pi * 0.0885 / 0.0062)
    step = 180.0 / count
    colours = ["lapis", "amber", "jade", "amber"]
    for i in range(count):
        a = 180 + step * (i + 0.5)
        d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        drop = lathe("Drop", colours[i % 4], drop_prof, 5)
        drop.rotation_euler = (-math.pi / 2, 0, math.radians(a) - math.pi / 2)
        drop.location = d * 0.0862
        parts.append(drop)
    # Falcon-head terminals.
    for s in (-1, 1):
        cx = s * 0.0735
        outer = [(cx + 0.0235 * math.cos(math.radians(a)), 0.0235 * math.sin(math.radians(a))) for a in range(0, 181, 15)]
        plate = flat_shape("Terminal", "gold", [outer], 0.0011, bevel=0.0005, per_seg=2, bevel_res=1)
        bake(plate, Matrix.Translation((0, -0.0004, 0.0)))
        parts.append(plate)
        inlay = [(cx + 0.0195 * math.cos(math.radians(a)), 0.0012 + 0.0185 * math.sin(math.radians(a))) for a in range(0, 181, 15)]
        inl = flat_shape("Inlay", "lapis", [inlay], 0.0004, per_seg=2)
        bake(inl, Matrix.Translation((0, 0, 0.0014)))
        parts.append(inl)
        for a in range(15, 180, 22):
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            parts.append(path_tube("Cloison", "gold", [(cx + 0.004 * ca, 0.0012 + 0.004 * sa, 0.0020), (cx + 0.0195 * ca, 0.0012 + 0.0185 * sa, 0.0020)],
                                   0.00035, sides=4))
        # Falcon head in profile filling the terminal, beak facing outward.
        parts.append(sphere("Hood", "lapis", (cx - s * 0.0030, 0.0112, 0.0030), (0.0120, 0.0100, 0.0036), segments=16, rings=6))
        parts.append(sphere("Head", "gold", (cx + s * 0.0035, 0.0110, 0.0042), (0.0090, 0.0078, 0.0040), segments=16, rings=8))
        parts.append(path_tube("Beak", "gold", [(cx + s * 0.0100, 0.0120, 0.0046), (cx + s * 0.0140, 0.0112, 0.0044),
                                               (cx + s * 0.0163, 0.0088, 0.0040), (cx + s * 0.0156, 0.0068, 0.0036)],
                               0.001, radii=[0.0030, 0.0021, 0.0011, 0.0004], sides=8, per_seg=3))
        eye = (cx + s * 0.0062, 0.0132, 0.0077)
        parts.append(sphere("Eye", "obsidian", eye, (0.0021, 0.0021, 0.0010), segments=12, rings=6))
        parts.append(path_tube("EyeRim", "gold", [(eye[0] + 0.0023 * math.cos(2 * math.pi * k / 14), eye[1] + 0.0023 * math.sin(2 * math.pi * k / 14), eye[2] - 0.0002)
                                                  for k in range(14)], 0.0004, sides=5, closed=True))
        parts.append(path_tube("Brow", "lapis", [(eye[0] - s * 0.0042, eye[1] + 0.0018, 0.0066), (eye[0], eye[1] + 0.0033, 0.0072),
                                                 (eye[0] + s * 0.0040, eye[1] + 0.0020, 0.0064)], 0.0006, sides=6, per_seg=3))
        parts.append(path_tube("Malar", "lapis", [(eye[0] - s * 0.0002, eye[1] - 0.0024, 0.0076), (eye[0] - s * 0.0006, eye[1] - 0.0050, 0.0068),
                                                  (eye[0], eye[1] - 0.0075, 0.0054)], 0.0008, radii=[0.0009, 0.0008, 0.0005], sides=6, per_seg=3))
        parts.append(path_tube("TieLoop", "gold", [(cx - s * 0.0120, 0.0205 + 0.0020 * math.sin(2 * math.pi * k / 12), 0.0020 * math.cos(2 * math.pi * k / 12))
                                                   for k in range(12)], 0.0005, sides=5, closed=True))

    def tilt(obj):
        bake(obj, Matrix.Rotation(math.radians(30), 4, "X"))
    ship("broad_collar", parts, post=tilt)


# ----- Tyet amulet -----

def build_tyet_amulet():
    right = [(0.0070, 0.0), (0.0075, 0.0012), (0.0052, 0.0060), (0.0037, 0.0120), (0.0034, 0.0185), (0.0040, 0.0222),
             (0.0056, 0.0200), (0.0072, 0.0160), (0.0096, 0.0138), (0.0118, 0.0150), (0.0128, 0.0190), (0.0126, 0.0240),
             (0.0108, 0.0280), (0.0060, 0.0302), (0.0042, 0.0322), (0.0066, 0.0360), (0.0078, 0.0408), (0.0068, 0.0455), (0.0040, 0.0486)]
    outline = [(0.0, -0.0001)] + right + [(0.0, 0.0496)] + [(-x, z) for x, z in reversed(right)]
    hole = [(0.0034 * math.cos(math.radians(a)), 0.0408 + 0.0049 * math.sin(math.radians(a))) for a in range(0, 360, 30)]
    body = flat_shape("Tyet", "amber", [outline, hole], 0.0024, bevel=0.0011, per_seg=4, bevel_res=3)
    place(body, rotation=(90, 0, 0))
    # Engraved folds: the hanging loops of the knot, the band across the arms, and the arm creases.
    front = -0.0035
    g = 0.00045
    cuts = []
    for s in (-1, 1):
        cuts.append(path_tube("Fold", "amber", [(s * 0.0014, front, 0.0030), (s * 0.0012, front, 0.0120), (s * 0.0013, front, 0.0212)], g, sides=6, per_seg=3))
        cuts.append(path_tube("Arm", "amber", [(s * 0.0050, front, 0.0272), (s * 0.0088, front, 0.0262), (s * 0.0106, front, 0.0222), (s * 0.0104, front, 0.0168)],
                              g, sides=6, per_seg=3))
    cuts.append(path_tube("Band", "amber", [(-0.0042, front, 0.0300), (0.0042, front, 0.0300)], g, sides=6))
    cuts.append(path_tube("Band2", "amber", [(-0.0034, front, 0.0232), (0.0034, front, 0.0232)], g, sides=6))
    body = carve(body, cuts)
    parts = [body]
    # Gold cap over the top of the loop, with a suspension ring.
    cap_outer = [(0.0091 * math.cos(math.radians(a)), 0.0408 + 0.0101 * math.sin(math.radians(a))) for a in range(30, 151, 10)]
    cap_inner = [(0.0050 * math.cos(math.radians(a)), 0.0408 + 0.0066 * math.sin(math.radians(a))) for a in range(150, 29, -10)]
    cap = flat_shape("Cap", "gold", [cap_outer + cap_inner], 0.0031, bevel=0.0006, per_seg=2)
    place(cap, rotation=(90, 0, 0))
    parts.append(cap)
    for y in (-0.0040, 0.0040):  # beaded wire along both faces of the cap
        parts.append(path_tube("CapBead", "gold", [(0.0071 * math.cos(math.radians(a)), y, 0.0408 + 0.0084 * math.sin(math.radians(a)))
                                                   for a in range(36, 145, 6)], 0.00042, sides=6))
    parts.append(torus("Bail", "gold", (0, 0, 0.0525), 0.0019, 0.00055, rotation=(0, 90, 0), segments=20))
    ship("tyet_amulet", parts, post=lambda o: fit_size(o, 2, 0.050))


# ----- Eye of Horus -----

def build_eye_of_horus():
    almond = [(-0.0118, 0.0136), (-0.0062, 0.0184), (0.0000, 0.0201), (0.0062, 0.0188), (0.0106, 0.0146),
              (0.0050, 0.0106), (-0.0020, 0.0097), (-0.0080, 0.0110)]
    brow = [(-0.0135, 0.0218), (-0.0065, 0.0256), (0.0030, 0.0264), (0.0120, 0.0247), (0.0188, 0.0222)]
    liner = [(0.0100, 0.0146), (0.0150, 0.0143), (0.0196, 0.0145)]
    drop = [(-0.0030, 0.0095), (-0.0036, 0.0060), (-0.0042, 0.0030)]
    spiral = [(0.0012, 0.0094), (0.0042, 0.0062), (0.0076, 0.0032), (0.0112, 0.0016), (0.0142, 0.0030),
              (0.0148, 0.0060), (0.0124, 0.0076), (0.0103, 0.0060), (0.0112, 0.0044)]

    def xz(pts, y=0.0):
        return [(x, y, z) for x, z in pts]

    def squash(obj, k, y):
        bake(obj, Matrix.Translation((0, y, 0)) @ Matrix.Diagonal((1, k, 1, 1)))
        return obj

    parts = []
    # Gold back: cloisons for each stroke and a plate behind the eye.
    plate = flat_shape("Plate", "gold", [[(x * 1.12 + 0.0001, (z - 0.0148) * 1.25 + 0.0148) for x, z in almond]], 0.0009, bevel=0.0004, per_seg=4)
    place(plate, rotation=(90, 0, 0))
    parts.append(plate)
    parts.append(squash(path_tube("BrowG", "gold", xz(brow), 0.0019, radii=[0.0014, 0.0021, 0.0021, 0.0018, 0.0014], sides=10, per_seg=5), 0.62, 0))
    parts.append(squash(path_tube("LinerG", "gold", xz(liner), 0.0017, sides=10, per_seg=4), 0.62, 0))
    parts.append(squash(path_tube("DropG", "gold", xz(drop), 0.0016, sides=10, per_seg=4), 0.62, 0))
    parts.append(sphere("DropEndG", "gold", (-0.0043, 0, 0.0024), (0.0030, 0.0012, 0.0030), segments=14, rings=8))
    parts.append(squash(path_tube("SpiralG", "gold", xz(spiral), 0.0016, radii=[0.0017, 0.0017, 0.0016, 0.0016, 0.0015, 0.0015, 0.0014, 0.0013, 0.0012],
                                  sides=10, per_seg=5), 0.62, 0))
    # Lapis inlays set into the gold.
    yi = -0.00085
    parts.append(squash(path_tube("Brow", "lapis", xz(brow), 0.0012, radii=[0.0008, 0.0014, 0.0014, 0.0011, 0.0008], sides=10, per_seg=5), 0.7, yi))
    parts.append(squash(path_tube("Liner", "lapis", xz(liner), 0.0010, sides=10, per_seg=4), 0.7, yi))
    parts.append(squash(path_tube("Rim", "lapis", xz(almond), 0.00085, sides=8, closed=True, per_seg=5), 0.7, yi))
    parts.append(squash(path_tube("Drop", "lapis", xz(drop), 0.0009, sides=10, per_seg=4), 0.7, yi))
    parts.append(sphere("DropEnd", "lapis", (-0.0043, yi - 0.0002, 0.0024), (0.0020, 0.0010, 0.0020), segments=14, rings=8))
    parts.append(squash(path_tube("Spiral", "lapis", xz(spiral), 0.0009, radii=[0.0010, 0.0010, 0.0009, 0.0009, 0.0009, 0.0008, 0.0008, 0.0007, 0.0006],
                                  sides=10, per_seg=5), 0.7, yi))
    # The eye itself: white inlay, lapis iris touching the upper lid, obsidian pupil.
    white = flat_shape("White", "white", [[(x * 0.93, (z - 0.0148) * 0.88 + 0.0148) for x, z in almond]], 0.0004, bevel=0.0002, per_seg=4)
    place(white, (0, -0.0008, 0), rotation=(90, 0, 0))
    parts.append(white)
    parts.append(sphere("Iris", "lapis", (0.0004, -0.0012, 0.0152), (0.0040, 0.0010, 0.0040), segments=20, rings=10))
    parts.append(sphere("Pupil", "obsidian", (0.0004, -0.0019, 0.0152), (0.0017, 0.0006, 0.0017), segments=14, rings=8))
    # Suspension tube along the top of the brow at the back.
    parts.append(cylinder("Bail", "gold", (-0.0045, 0.0012, 0.0262), (0.0055, 0.0012, 0.0266), 0.0011, segments=10))
    ship("eye_of_horus", parts, post=lambda o: fit_size(o, 0, 0.040))


# ----- Healing herbs -----

def build_healing_herbs():
    rng = random.Random(11)
    parts = []
    tie_x = -0.026
    for i in range(22):
        a = rng.uniform(0, 2 * math.pi)
        rr = 0.0047 * math.sqrt(rng.random())
        y0, z0 = rr * math.cos(a), rr * math.sin(a)
        j = lambda k: rng.uniform(-k, k)  # noqa: E731
        x0 = -0.060 + j(0.003)
        x1 = 0.040 + rng.uniform(-0.010, 0.012)
        pts = [(x0, y0 * 1.5, z0 * 1.5), (tie_x, y0, z0), (-0.005, y0 * 1.6 + j(0.001), z0 * 1.6 + j(0.001)),
               (x1, y0 * 2.5 + j(0.003), z0 * 2.5 + j(0.003))]
        stem_mat = "reed" if i % 3 else "papyrus"
        parts.append(path_tube("Stem", stem_mat, pts, 0.0008, radii=[0.00085, 0.0008, 0.0007, 0.00035], sides=5, per_seg=3))
        tip = Vector(pts[-1])
        mid = Vector(pts[2])
        # Dried leaves along the upper stem, curling a little.
        for k in range(rng.randint(2, 4)):
            f = rng.uniform(0.15, 1.0)
            p = mid.lerp(tip, f)
            out = Vector((0, p.y, p.z)).normalized() if Vector((0, p.y, p.z)).length > 1e-5 else Vector((0, 0, 1))
            yaw = math.atan2(out.y, 1.0) * 0.8
            leaf = sphere("Leaf", rng.choice(["reed", "reed", "papyrus"]), p + out * 0.002,
                          (rng.uniform(0.0055, 0.0085), rng.uniform(0.0017, 0.0024), 0.00045), segments=8, rings=4)
            leaf.rotation_euler = (math.atan2(out.z, out.y) + rng.uniform(-0.4, 0.4), rng.uniform(-0.35, -0.1) * (1 if out.z > 0 else -1),
                                   yaw + rng.uniform(-0.45, 0.45))
            parts.append(leaf)
        if i % 4 == 0:  # small dried flower heads
            for k in range(3):
                parts.append(sphere("Flower", "papyrus", tip + Vector((0.0012 * k - 0.001, j(0.0015), j(0.0015))),
                                    (0.0016, 0.0013, 0.0013), segments=8, rings=5))
        else:
            parts.append(sphere("Bud", "reed", tip + Vector((0.0008, 0, 0)), (0.0014, 0.0009, 0.0009), segments=6, rings=4))
    # Linen string wound three times, knotted, with two loose ends.
    R = 0.0058
    helix = [(tie_x - 0.0032 + 0.0064 * k / 36, R * math.cos(2 * math.pi * k / 12), R * math.sin(2 * math.pi * k / 12)) for k in range(37)]
    parts.append(path_tube("String", "linen_cloth", helix, 0.00065, sides=6))
    knot = Vector((tie_x, 0.0, R + 0.0004))
    parts.append(sphere("Knot", "linen_cloth", knot, (0.0016, 0.0013, 0.0011), segments=10, rings=6))
    for s, sway in ((1, 0.004), (-1, -0.003)):
        end = [knot, knot + Vector((s * 0.0030, -0.0030, 0.0006)), knot + Vector((s * 0.0050 + sway * 0.2, -0.0065, -0.0030)),
               knot + Vector((s * 0.0060 + sway, -0.0085, -0.0085))]
        parts.append(path_tube("End", "linen_cloth", end, 0.0006, radii=[0.0006, 0.0006, 0.00055, 0.0004], sides=6, per_seg=3))
    ship("healing_herbs", parts, post=lambda o: fit_size(o, 0, 0.120))


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_silver_deben, build_copper_deben, build_scarab_amulet, build_gold_ring, build_ushabti,
                  build_broad_collar, build_tyet_amulet, build_eye_of_horus, build_healing_herbs):
        build()
    print("Collectibles exported")
