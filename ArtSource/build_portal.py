# build_portal.py
# The level-exit portal: a monumental Egyptian pylon gateway at the top of a stair. Run it from
# the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_portal.py
#
# Exports into Assets/Resources/Models:
#   portal_gate   Body     basalt pylons, lintel, cornices, gold edging, lapis-inlaid glyph bands,
#                          winged sun disc, raised threshold sill
#                 Surface  thin rippled sheet exactly filling the 3.0 x 4.0 opening (teal_glow),
#                          centred at x 0, y 0, z 2.0, so the game can make it glow and shimmer
#                 Ring     segmented carved gold frame with sapphire studs around the opening
#
# Same conventions as build_models.py: metres, +Z up, floor at z=0, the front (the side the
# player walks toward and through) faces Blender -Y, origin on the floor centre. Materials are
# matched by name in Unity (Art.Named) and replaced by the game's own materials.

import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models  # noqa: E402
from build_models import cylinder, export, join, sphere  # noqa: E402
from build_props_b import (_bar, _blob, _dot, _loop, bm_obj, cavetto, circle_section, frame_matrix, glyph, glyph_strip,  # noqa: E402
                           moulding, place, plate, rbox, sweep)

ALLOWED = {"sandstone", "stone", "basalt", "gold", "bronze", "lapis", "obsidian", "sapphire", "jade", "black",
           "white", "eye_glow", "flame_glow", "teal_glow", "sun_glow", "crystal"}

TAU = 2 * math.pi

# ----- Dimensions -----
OPEN_W = 3.0          # opening width
OPEN_H = 4.0          # opening height (z 0 .. 4)
HALF = OPEN_W / 2     # inner (jamb) face of each pylon
PYLON_W = 1.3         # pylon width at the base
PYLON_H = 4.75        # pylon body height (cornice above)
OUT_BASE = HALF + PYLON_W   # outer face x at the base
OUT_TOP = OUT_BASE - 0.18   # outer face x at the top (batter)
DEPTH_BASE = 0.6      # half depth at the base
DEPTH_TOP = 0.52      # half depth at the top


def face_y(z, sign=-1):
    """y of the battered front (sign -1) or back (sign 1) face at height z."""
    return sign * (DEPTH_BASE - (DEPTH_BASE - DEPTH_TOP) * z / PYLON_H)


def outer_x(z):
    return OUT_BASE - (OUT_BASE - OUT_TOP) * z / PYLON_H


def face_up(sign=-1):
    """Unit vector running up the battered front/back face."""
    return Vector((0, face_y(PYLON_H, sign) - face_y(0, sign), PYLON_H)).normalized()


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
    assert total < 30000, "too many triangles"
    export(filename, objects)


# ----- Pieces -----

def pylon_block(side):
    """A battered pylon tower: the inner (jamb) face is vertical, the outer face and the front and
    back lean inward as they rise. Edges are bevelled."""
    s = side
    bm = bmesh.new()
    pts = []
    for z, xo, d in ((0.0, OUT_BASE, DEPTH_BASE), (PYLON_H, OUT_TOP, DEPTH_TOP)):
        pts.append([bm.verts.new((s * HALF, -d, z)), bm.verts.new((s * xo, -d, z)),
                    bm.verts.new((s * xo, d, z)), bm.verts.new((s * HALF, d, z))])
    lo, hi = pts
    bm.faces.new(lo[::-1])
    bm.faces.new(hi)
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.02, offset_type="OFFSET", segments=2, profile=0.5,
                    affect="EDGES", clamp_overlap=True)
    return bm_obj("Pylon", bm, "basalt")


def inlaid_band(origin, right, up, length, size, seed, vertical=True, glyph_mat="lapis", rule_mat="gold",
                kinds=None, h=0.006):
    """A column (or row) of hieroglyphs inlaid in lapis, between two gold register lines, with
    gold end caps."""
    parts = glyph_strip(glyph_mat, origin, right, up, length, size, seed, h=h, vertical=vertical, rules=False,
                        kinds=kinds)
    rules = []
    w = size * 0.07
    if vertical:
        for x in (-size * 0.6, size * 0.6):
            _bar(rules, rule_mat, x, 0, w, length + size * 0.2, h * 1.4)
        for y in (-(length / 2 + size * 0.1), length / 2 + size * 0.1):
            _bar(rules, rule_mat, 0, y, size * 1.2 + w, w, h * 1.4)
    else:
        for y in (-size * 0.6, size * 0.6):
            _bar(rules, rule_mat, 0, y, length + size * 0.2, w, h * 1.4)
        for x in (-(length / 2 + size * 0.1), length / 2 + size * 0.1):
            _bar(rules, rule_mat, x, 0, w, size * 1.2 + w, h * 1.4)
    return parts + place(rules, frame_matrix(origin, right, up))


def cartouche(origin, right, up, rx, ry, seed, h=0.008):
    """A royal name ring: gold oval loop with a tie bar beneath, lapis glyphs inside."""
    parts = []
    _loop(parts, "gold", 0, 0, rx, ry, rx * 0.12, h * 1.4, seg=28)
    _bar(parts, "gold", 0, -ry - rx * 0.12, rx * 1.2, rx * 0.12, h * 1.4)
    kinds = (0, 2, 5, 9, 3)
    import random
    rng = random.Random(seed)
    n = 3
    for k in range(n):
        y = ry * 0.55 - k * ry * 0.55
        glyph(parts, "lapis", rng.choice(kinds), 0, y, rx * 0.95, h)
    return place(parts, frame_matrix(origin, right, up))


def pylon(side):
    s = side
    body = [pylon_block(s)]
    cx_base = s * (HALF + OUT_BASE) / 2
    # Stepped basalt foot: three outer sides only, so the jamb stays clean.
    body.append(moulding("Foot", "basalt", PYLON_W, DEPTH_BASE * 2,
                         [(0.05, 0.0), (0.05, 0.1), (0.035, 0.115), (0.02, 0.13), (0.0, 0.14)],
                         (cx_base + s * 0.05, 0)))
    body.append(moulding("FootBand", "gold", PYLON_W, DEPTH_BASE * 2,
                         [(0.0, 0.14), (0.018, 0.145), (0.022, 0.16), (0.018, 0.175), (0.0, 0.18)],
                         (cx_base + s * 0.0, 0)))
    # Gold torus-roll edging up every vertical corner.
    for sy in (-1, 1):
        for xb, xt in ((OUT_BASE, OUT_TOP), (HALF, HALF)):
            a = Vector((s * xb, sy * DEPTH_BASE, 0.18))
            b = Vector((s * xt, sy * DEPTH_TOP, PYLON_H - 0.06))
            t = (b - a).normalized()
            a += t * 0.0
            body.append(cylinder("Edge", "gold", a, b, 0.035, segments=12))
    # Gold roll around the top under the cornice.
    zt = PYLON_H
    cx_top = s * (HALF + OUT_TOP) / 2
    w_top = OUT_TOP - HALF
    roll = [(0.0, zt - 0.08)] + [(0.035 * (0.15 + math.cos(a)), zt - 0.04 + 0.04 * math.sin(a))
                                 for a in [-math.pi / 2 + math.pi * k / 6 for k in range(7)]] + [(0.0, zt)]
    body.append(moulding("TopRoll", "gold", w_top, DEPTH_TOP * 2, roll, (cx_top, 0)))
    # Cavetto cornice, a gold fillet and a flat crown slab.
    body.append(moulding("Cornice", "basalt", w_top, DEPTH_TOP * 2, cavetto(zt, 0.5, 0.2, 8), (cx_top, 0)))
    body.append(moulding("CorniceBand", "gold", w_top, DEPTH_TOP * 2,
                         [(0.195, zt + 0.5), (0.215, zt + 0.505), (0.215, zt + 0.535), (0.0, zt + 0.54)], (cx_top, 0)))
    body.append(rbox("Crown", "basalt", (cx_top, 0, zt + 0.6), (w_top + 0.42, DEPTH_TOP * 2 + 0.42, 0.12), 0.015, 2))
    # Fluting on the cornice front and back: vertical gold reeds following the gorge.
    for sy in (-1, 1):
        n = 9
        for k in range(n):
            u = -1 + 2 * (k + 0.5) / n
            pts = []
            for j in range(5):
                tt = 0.06 + 0.94 * j / 4
                out = 0.2 * tt ** 2.2 + 0.008
                pts.append((cx_top + s * u * (w_top / 2 + out - 0.03), sy * (DEPTH_TOP + out),
                            zt + 0.425 * math.sin(tt * math.pi / 2)))
            body.append(sweep("Reed", "gold", pts, circle_section(0.011, 5), up=(1, 0, 0)))

    # Front: two inlaid glyph columns, a cartouche above, a frieze band under the cornice.
    for sy, seed0, cols in ((-1, 10, (-0.27, 0.27)), (1, 40, (0.0,))):
        up = face_up(sy)
        right = Vector((-sy, 0, 0))   # front: +X; back: -X, so the face normal points outward
        for ci, off in enumerate(cols):
            zc = 2.12
            x = s * ((HALF + outer_x(zc)) / 2) + off
            y = face_y(zc, sy) + sy * 0.001
            body += inlaid_band(Vector((x, y, zc)), right, up, 2.6 if sy < 0 else 2.0, 0.2, seed0 + ci + (0 if s < 0 else 5))
        zc = 3.95
        x = s * ((HALF + outer_x(zc)) / 2)
        body += cartouche(Vector((x, face_y(zc, sy) + sy * 0.001, zc)), right, up, 0.17, 0.34, 77 + s + sy)
        zc = 4.52
        x = s * ((HALF + outer_x(zc)) / 2)
        if sy < 0:
            body += inlaid_band(Vector((x, face_y(zc, sy) + sy * 0.001, zc)), right, up, w_top - 0.22, 0.14,
                                seed0 + 20 + s, vertical=False)
        # Lower register: a band of palace-facade panelling just above the foot.
        zc = 0.42
        for k in range(9):
            xx = s * (HALF + 0.12 + k * (PYLON_W - 0.24) / 8)
            body.append(rbox("Niche", "gold", (xx, face_y(zc, sy) + sy * 0.002, zc),
                             (0.035 if k % 2 else 0.06, 0.012, 0.32), 0.0))
        body.append(rbox("NicheRule", "gold", (cx_base * 0.99, face_y(0.62, sy) + sy * 0.002, 0.62),
                         (PYLON_W - 0.12, 0.012, 0.025), 0.004, 1))
    # Jamb faces: gold-inlaid register lines either side of the ring, facing into the passage.
    for yy in (-0.5, -0.24, 0.24, 0.5):
        body.append(rbox("JambRule", "gold", (s * (HALF - 0.003), yy, 2.08), (0.012, 0.025, 3.84), 0.0))
    return body


def feathered_sun(center, right, span, height, h=0.02):
    """The Behdety winged sun: a sapphire-set disc (added by the caller) with two uraei, and long
    swept wings built feather by feather: a lapis covert band with gold scale feathers, then a row
    of long gold primaries whose rounded tips droop toward the middle and lift at the wing tips."""
    parts = []
    r = height * 0.3
    parts.append(cylinder("Disc", "gold", (0, 0, 0), (0, 0, h * 1.5), r, segments=28))
    half = span / 2
    for side in (-1, 1):
        def wx(t):
            return side * (r * 0.85 + (half - r * 0.85) * t)

        def top(t):           # upper wing edge: gently rising toward the tip
            return height * (0.16 + 0.12 * t ** 1.6)

        n = 11
        # Primaries: each a long rounded feather plate, overlapping its neighbour.
        for k in range(n):
            t0, t1 = k / n, (k + 1.15) / n
            t1 = min(t1, 1.0)
            tm = (t0 + t1) / 2
            tip = -height * (0.62 - 0.4 * tm ** 1.3)   # long at the root, short at the tip
            y_top = top(tm) - height * 0.18
            xa, xb = wx(t0), wx(t1)
            outline = [(xa, y_top), (xb, y_top)]
            for j in range(5):   # rounded tip
                a = math.pi * j / 4
                outline.append(((xa + xb) / 2 + (xb - xa) / 2 * math.cos(a), tip - (xb - xa) * 0.35 * math.sin(a)))
            if side < 0:
                outline = outline[::-1]
            # outline order: (xa,top),(xb,top), then tip from xb round to xa: keep winding consistent.
            parts.append(plate("Primary", "gold", outline, 0, h * (0.6 + 0.04 * (k % 2))))
            if k < n - 1:
                _bar(parts, "gold", (xb + wx(t1 - 0.15 / n)) / 2, (y_top + tip) / 2, 0.006,
                     abs(y_top - tip) * 0.8, h * 0.75)
        # Covert band: lapis, with a row of gold scale feathers along its lower edge.
        band = [(wx(t), top(t)) for t in [i / 10 for i in range(11)]]
        band += [(wx(t), top(t) - height * 0.2) for t in [1 - i / 10 for i in range(11)]]
        if side < 0:
            band = band[::-1]
        parts.append(plate("Covert", "lapis", band, 0, h * 0.85))
        m = 14
        for k in range(m):
            t = (k + 0.5) / m
            cxs, cys, rr = wx(t), top(t) - height * 0.2, (half - r) / m * 0.55
            scale = [(cxs + rr * math.cos(-math.pi * j / 5), cys + height * 0.06 * math.sin(-math.pi * j / 5))
                     for j in range(6)]
            parts.append(plate("Scale", "gold", scale, 0, h * 0.95))
        # Gold edge along the top of the wing.
        rim = [(wx(t), top(t) + 0.01) for t in [i / 10 for i in range(11)]]
        rim += [(wx(t), top(t) - 0.012) for t in [1 - i / 10 for i in range(11)]]
        if side < 0:
            rim = rim[::-1]
        parts.append(plate("WingRim", "gold", rim, 0, h * 1.05))
        # Uraeus hanging from the disc: coiled body, lapis-inlaid hood, head.
        ux = side * r * 0.95
        _blob(parts, "gold", ux, -r * 1.05, r * 0.24, r * 0.45, h * 1.3)
        _blob(parts, "lapis", ux, -r * 1.05, r * 0.13, r * 0.3, h * 1.45)
        _dot(parts, "gold", ux, -r * 0.55, r * 0.11, h * 1.6)
        _bar(parts, "gold", ux, -r * 1.55, r * 0.12, r * 0.3, h * 1.2, side * 0.5)
    return place(parts, frame_matrix(center, right, (0, 0, 1)))


def lintel():
    body = []
    z0, z1 = OPEN_H, 4.62
    d = 0.62
    body.append(rbox("Lintel", "basalt", (0, 0, (z0 + z1) / 2), (OPEN_W + 0.4, 2 * d, z1 - z0), 0.02, 2))
    # Gold roll under the cornice, cavetto, fillet, crown.
    for sy in (-1, 1):
        body.append(cylinder("LintelRoll", "gold", (-HALF - 0.1, sy * (d + 0.005), z1 - 0.035),
                             (HALF + 0.1, sy * (d + 0.005), z1 - 0.035), 0.035, segments=12))
    body.append(moulding("LintelCornice", "basalt", OPEN_W + 0.4, 2 * d, cavetto(z1, 0.4, 0.17, 8), (0, 0)))
    body.append(moulding("LintelBand", "gold", OPEN_W + 0.4, 2 * d,
                         [(0.165, z1 + 0.4), (0.185, z1 + 0.405), (0.185, z1 + 0.43), (0.0, z1 + 0.435)], (0, 0)))
    for k in range(13):
        u = -1 + 2 * (k + 0.5) / 13
        pts = []
        for j in range(5):
            tt = 0.06 + 0.86 * j / 4
            out = 0.17 * tt ** 2.2 + 0.008
            pts.append((u * ((OPEN_W + 0.4) / 2 + out - 0.06), -(d + out), z1 + 0.34 * math.sin(tt * math.pi / 2)))
        body.append(sweep("Reed", "gold", pts, circle_section(0.011, 5), up=(1, 0, 0)))
    body.append(rbox("LintelCrown", "basalt", (0, 0, z1 + 0.48), (OPEN_W + 0.76, 2 * d + 0.36, 0.09), 0.012, 2))
    # Winged sun disc front and back, with a domed sapphire sun.
    for sy in (-1, 1):
        right = (1, 0, 0) if sy < 0 else (-1, 0, 0)
        body += feathered_sun((0, sy * (d + 0.001), 4.34), right, 2.9, 0.46)
        body.append(sphere("Sun", "sapphire", (0, sy * (d + 0.035), 4.34), (0.1, 0.04, 0.1), 16, 8))
        body.append(cylinder("SunBezel", "gold", (0, sy * (d + 0.03), 4.34), (0, sy * (d + 0.045), 4.34), 0.115,
                             0.12, segments=32))
        # Cornice centre: a second, smaller gold disc on the gorge.
    # Uraeus frieze along the lintel crown front.
    for k in range(13):
        x = -1.5 + k * 0.25
        y = -(d + 0.2)
        body.append(sphere("Hood", "gold", (x, y + 0.03, z1 + 0.6), (0.04, 0.018, 0.07), 8, 4))
        body.append(sphere("Head", "gold", (x, y + 0.005, z1 + 0.67), (0.018, 0.024, 0.014), 6, 3))
        body.append(cylinder("Disc", "gold", (x, y + 0.02, z1 + 0.71), (x, y + 0.035, z1 + 0.71), 0.022, segments=8))
    body.append(rbox("FriezeBase", "basalt", (0, -(d + 0.18), z1 + 0.535), (OPEN_W + 0.6, 0.12, 0.02), 0.005, 1))
    return body


def threshold():
    """Raised threshold sill across the opening: basalt with gold-inlaid nosings and a lapis
    stripe, plus a shallow apron step front and back."""
    body = []
    h = 0.07
    body.append(rbox("Sill", "basalt", (0, 0, h / 2), (OPEN_W + 0.02, 2 * DEPTH_BASE + 0.1, h), 0.015, 2))
    for sy in (-1, 1):
        body.append(rbox("Apron", "stone", (0, sy * (DEPTH_BASE + 0.2), 0.02), (OPEN_W + 0.6, 0.3, 0.04), 0.01, 2))
        body.append(rbox("Nosing", "gold", (0, sy * (DEPTH_BASE + 0.035), h - 0.012), (OPEN_W - 0.04, 0.02, 0.012), 0.003, 1))
        body.append(rbox("Stripe", "lapis", (0, sy * 0.3, h), (OPEN_W - 0.3, 0.06, 0.004), 0.001, 1))
        for k in range(5):
            x = -1.1 + k * 0.55
            body.append(cylinder("Stud", "gold", (x, sy * 0.3, h), (x, sy * 0.3, h + 0.006), 0.018, segments=8))
    return body


def surface():
    """Thin rippled sheet filling the opening exactly (x -1.5..1.5, z 0..4), centred on y 0."""
    nx, nz = 18, 24
    bm = bmesh.new()

    def y_of(x, z):
        u, v = x / HALF, (z - 2.0) / 2.0
        bow = 0.018 * math.cos(u * math.pi / 2) * math.cos(v * math.pi / 2)
        ripple = 0.004 * math.sin(4.2 * x + 2.5 * z) * math.cos(u * math.pi / 2) * math.cos(v * math.pi / 2)
        return -bow - ripple + 0.009

    front, back = [], []
    for j in range(nz + 1):
        z = OPEN_H * j / nz
        fr, br = [], []
        for i in range(nx + 1):
            x = -HALF + OPEN_W * i / nx
            y = y_of(x, z)
            fr.append(bm.verts.new((x, y - 0.01, z)))
            br.append(bm.verts.new((x, y + 0.01, z)))
        front.append(fr)
        back.append(br)
    for j in range(nz):
        for i in range(nx):
            bm.faces.new((front[j][i], front[j][i + 1], front[j + 1][i + 1], front[j + 1][i]))
            bm.faces.new((back[j][i], back[j + 1][i], back[j + 1][i + 1], back[j][i + 1]))
    # Rim faces around the edge.
    rim_f = [front[0][i] for i in range(nx + 1)] + [front[j][nx] for j in range(1, nz + 1)] + \
            [front[nz][i] for i in range(nx - 1, -1, -1)] + [front[j][0] for j in range(nz - 1, 0, -1)]
    rim_b = [back[0][i] for i in range(nx + 1)] + [back[j][nx] for j in range(1, nz + 1)] + \
            [back[nz][i] for i in range(nx - 1, -1, -1)] + [back[j][0] for j in range(nz - 1, 0, -1)]
    n = len(rim_f)
    for k in range(n):
        m = (k + 1) % n
        bm.faces.new((rim_f[k], rim_b[k], rim_b[m], rim_f[m]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return [bm_obj("SurfaceSheet", bm, "teal_glow")]


def ring_frame():
    """Segmented carved gold frame lining the jambs and the lintel soffit, lipping 5 cm over the
    edge of the Surface, with a sapphire stud on every segment, front and back."""
    parts = []
    lip = 0.05          # how far the frame reaches into the opening
    inset = 0.08        # how far it is let into the stone
    d = 0.11            # half depth (front/back faces at y = -d / +d)
    seg = 0.44
    gap = 0.014

    def segment(p, along_z):
        """One carved segment centred at p, running along Z (jambs) or X (top)."""
        x, z = p
        if along_z:
            size = (lip + inset, 2 * d, seg - gap)
        else:
            size = (seg - gap, 2 * d, lip + inset)
        parts.append(rbox("RingSeg", "gold", (x, 0, z), size, 0.012, 1))
        # Raised carved rib round the front and back faces, and the stud in its bezel.
        for sy in (-1, 1):
            if along_z:
                rib = (lip + inset - 0.04, 0.012, seg - gap - 0.05)
            else:
                rib = (seg - gap - 0.05, 0.012, lip + inset - 0.04)
            parts.append(rbox("RingRib", "gold", (x, sy * (d + 0.004), z), rib, 0.0))
            if sy < 0:
                parts.append(cylinder("Bezel", "gold", (x, sy * (d + 0.006), z), (x, sy * (d + 0.016), z), 0.028,
                                      0.025, segments=8))
            parts.append(sphere("StudGem", "sapphire", (x, sy * (d + 0.016), z), (0.019, 0.012, 0.019), 8, 4))

    # Jambs: from the sill to the corner block.
    z_bot, z_top = 0.07, OPEN_H - (lip + inset) / 2 - 0.08
    n = round((z_top - z_bot) / seg)
    step = (z_top - z_bot) / n
    for side in (-1, 1):
        xc = side * (HALF - lip + (lip + inset) / 2)
        for k in range(n):
            z = z_bot + step * (k + 0.5)
            segment((xc, z), True)
    # Soffit run between the corner blocks.
    x_end = HALF - 0.16
    zc = OPEN_H + lip - (lip + inset) / 2
    m = round(2 * x_end / seg)
    stepx = 2 * x_end / m
    for k in range(m):
        segment((-x_end + stepx * (k + 0.5), zc), False)
    # Corner blocks with a larger domed sapphire, and lotus-bud feet at the sill.
    for side in (-1, 1):
        xc = side * (HALF - lip + (lip + inset) / 2)
        cxx = side * (HALF - 0.08)
        parts.append(rbox("Corner", "gold", (cxx, 0, OPEN_H - 0.08 + lip / 2), (0.26, 2 * d + 0.02, 0.26), 0.02, 2))
        for sy in (-1, 1):
            parts.append(cylinder("CornerBezel", "gold", (cxx, sy * (d + 0.01), OPEN_H - 0.055),
                                  (cxx, sy * (d + 0.026), OPEN_H - 0.055), 0.06, 0.055, segments=24))
            parts.append(sphere("CornerGem", "sapphire", (cxx, sy * (d + 0.026), OPEN_H - 0.055),
                                (0.045, 0.022, 0.045), 12, 6))
            for a in range(8 if sy < 0 else 0):
                ang = TAU * a / 8
                parts.append(sphere("Granule", "gold", (cxx + 0.085 * math.cos(ang), sy * (d + 0.012),
                                                        OPEN_H - 0.055 + 0.085 * math.sin(ang)),
                                    (0.011, 0.008, 0.011), 6, 3))
        parts.append(rbox("FootBlock", "gold", (xc, 0, 0.1), ((lip + inset) + 0.03, 2 * d + 0.03, 0.06), 0.01, 2))
    return parts


def build_portal():
    body = []
    for side in (-1, 1):
        body += pylon(side)
    body += lintel()
    body += threshold()
    ship("portal_gate", [join("Body", body), join("Surface", surface()), join("Ring", ring_frame())])


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_portal()
    print("Portal exported")
