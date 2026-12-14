# build_intro.py
# Builds the large set pieces for the intro cinematic and exports each one as
# an FBX file into Assets/Resources/Models. Run it from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_intro.py -- --stage Builds/Intro-review
# Add --treasure to rebuild just the animated chamber's treasure.
#
# Models:
#   intro_pyramid  - a 140 m pyramid with fallen casing, a buried north entrance and sand drifts
#   intro_dunes    - 600 x 600 m desert terrain; flat ground at the pyramid (0, 150) and the camp (0, 0)
#   intro_camp     - Oklahoma Smith's camp: tent, table, map, lamp, tools, campfire, date palms and scrub
#   intro_treasure - a 6 m treasure chamber set piece piled with gold
#
# Conventions match build_models.py: Blender Z is up, one unit is one metre,
# fronts face Blender -Y and material names are swapped for Unity materials.
# The big models (pyramid, dunes) get world-space UVs: one UV unit per
# UV_TILE metres, so tiled textures keep the same size everywhere.

import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models
from build_models import *

import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector, noise

random.seed(1930)

# New material names for the intro (Blender preview colours; Unity maps the names).
build_models.COLOURS.update({
    "dune_sand": (0.84, 0.66, 0.42),
    "casing_limestone": (0.88, 0.82, 0.70),
    "quarry": (.53, .43, .31), "marl": (.78, .65, .51),
    "honey": (.72, .55, .36), "pale": (.89, .79, .61),
    "pyramidion": (.98, .73, .22),
    "tura": (.98, .9, .76),
    "palm_leaf": (0.30, 0.42, 0.16),
    "palm_trunk": (0.42, 0.31, 0.20),
    "tent_canvas": (0.78, 0.71, 0.55),
    "fire_glow": (1.0, 0.45, 0.12),
    "palm_dry": (0.50, 0.42, 0.30),
    "camp_wood": (0.45, 0.33, 0.22),
    "camp_rock": (0.56, 0.47, 0.38),
    "dates": (0.55, 0.25, 0.08),
    "flame_core": (1.0, 0.75, 0.35),
    "electrum": (0.94, 0.77, 0.45),
    "carnelian": (0.66, 0.14, 0.04),
    "faience": (0.02, 0.43, 0.4),
})
# Names already used by the character script; added here only if missing so this script runs alone.
for _name, _rgb in {"canvas": (0.56, 0.50, 0.36), "khaki": (0.71, 0.64, 0.47), "olive": (0.33, 0.36, 0.20),
                    "leather": (0.40, 0.24, 0.13), "red_cloth": (0.62, 0.10, 0.08)}.items():
    build_models.COLOURS.setdefault(_name, _rgb)

UV_TILE = 4.0          # metres per texture repeat on the pyramid and dunes

PYR_HALF = 70.0        # pyramid half base (140 m base)
PYR_HEIGHT = 90.0
DOOR_Z = 15.0          # sill height of the north entrance
PYRAMID_SITE = (0.0, 150.0)   # where the cinematic places the pyramid on the dunes
FOOTING = 1.2          # how far the lowest course and casing reach below Z = 0 (the sand there is about -0.6)


# ----- Extra helpers -----

def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def placement(location, rotation=(0, 0, 0), scale=(1, 1, 1)):
    """Matrix for location, rotation (radians, XYZ Euler or a Quaternion) and scale."""
    rot = rotation if not isinstance(rotation, (tuple, list)) else Euler(rotation)
    return Matrix.LocRotScale(Vector(location), rot, Vector(scale))


def bm_box(bm, location, size, rotation=(0, 0, 0)):
    """Adds a box (size is full width, depth, height) to a bmesh."""
    bmesh.ops.create_cube(bm, size=1.0, matrix=placement(location, rotation, size))


def bm_disc(bm, location, normal, radius, thickness, segments=8):
    """Adds a flat cylinder (a coin) lying across "normal"."""
    rot = Vector((0, 0, 1)).rotation_difference(Vector(normal).normalized())
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius,
                          radius2=radius, depth=thickness, matrix=placement(location, rot))


def bm_gem(bm, location, size, rotation=(0, 0, 0)):
    """Adds a faceted gem (a low icosphere squashed by size)."""
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0, matrix=placement(location, rotation, size))


def box(name, mat, location, size, bevel_or_rotation=0.0):
    """build_models.box(), but the last argument may also be an (x, y, z) rotation in radians."""
    if isinstance(bevel_or_rotation, (tuple, list)):
        obj = build_models.box(name, mat, location, size)
        obj.rotation_euler = bevel_or_rotation
        return obj
    return build_models.box(name, mat, location, size, bevel_or_rotation)


def bm_object(name, mat, bm, smooth=False):
    return finish(mesh_object(name, bm), mat, smooth)


def triangle_count(objects):
    total = 0
    for obj in objects:
        obj.data.calc_loop_triangles()
        total += len(obj.data.loop_triangles)
    return total


def world_uv(obj, tile=UV_TILE):
    """Box-projects UVs from world position: each face uses the two axes it faces least."""
    mesh = obj.data
    maps = mesh.uv_layers
    layer = maps[0] if len(maps) else maps.new(name="UVMap")
    maps.active_index = 0
    uv = layer.data
    for poly in mesh.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            co = obj.matrix_world @ mesh.vertices[mesh.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv[li].uv = (co.x / tile, co.y / tile)
            elif ax >= ay:
                uv[li].uv = (co.y / tile, co.z / tile)
            else:
                uv[li].uv = (co.x / tile, co.z / tile)


def heightfield(name, mat, x0, x1, y0, y1, count, height):
    """A square grid of count x count vertices whose Z comes from height(x, y)."""
    bm = bmesh.new()
    rows = []
    for j in range(count):
        y = y0 + (y1 - y0) * j / (count - 1)
        row = []
        for i in range(count):
            x = x0 + (x1 - x0) * i / (count - 1)
            row.append(bm.verts.new((x, y, height(x, y))))
        rows.append(row)
    for j in range(count - 1):
        for i in range(count - 1):
            a, b, c, d = rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]
            # Split each quad along its flatter diagonal so ridges stay crisp.
            if abs(a.co.z - c.co.z) < abs(b.co.z - d.co.z):
                bm.faces.new((a, b, c)); bm.faces.new((a, c, d))
            else:
                bm.faces.new((a, b, d)); bm.faces.new((b, c, d))
    return bm_object(name, mat, bm, smooth=True)


def export_counted(name, objects):
    print("%s: %d triangles" % (name, triangle_count(objects)))
    export(name, objects)


# ----- Pyramid -----

def pyr_half_width(z):
    """Half the pyramid's width at height z (the casing plane)."""
    return PYR_HALF * (1 - z / PYR_HEIGHT)


def side_point(side, across, inset, z):
    """World point on pyramid side 0 (-Y, north), 1 (+X), 2 (+Y), 3 (-X)."""
    local = Vector((across, -(pyr_half_width(z) - inset), z))
    return Matrix.Rotation(side * math.pi / 2, 3, "Z") @ local


def build_core_courses():
    """Distinct cut stones all the way around a continuous stepped core.

    The base remains deep enough for the approach and ending walk. The
    sloping courses beneath the pyramidion close the top without a flat scar.
    """
    rng = random.Random(6941)
    pieces = {m: bmesh.new() for m in ("marl", "honey", "pale", "quarry", "tura")}
    z, cap = 0.0, 85.6
    while z < cap:
        h = rng.uniform(1.02, 1.48) if z < 25 else rng.uniform(.94, 1.24)
        if z + h + .63 >= cap:
            h = cap - z
        top = pyr_half_width(z + h)
        foot = FOOTING if z == 0 else 0
        bm_box(pieces["quarry"], (0, 0, z + (h - foot) / 2), (2 * (top - .95), 2 * (top - .95), h + foot))
        for side in range(4):
            start, end = (-top, top) if side % 2 == 0 else (-top + 1.9, top - 1.9)
            a = start
            while a < end - .1:
                length = min(rng.uniform(1.69, 3.16), end - a)
                if .01 < end - (a + length) < 1:
                    length = end - a
                centre = a + length * .5
                a += length
                worn = abs(centre) > .71 * top or z < 9
                # Wind-scoured courses retain patches of pale, sloping casing.
                # Contiguous losses follow the masonry, rather than salt-and-
                # pepper gaps. The north staircase stays walkable for the ending.
                vein = noise.fractal(Vector((centre*.062, z*.071, 12.7+side)), .88, 2.05, 3)
                faced = side == 3 and z > 4 and (z > 74 or vein + .014*z > .21)
                if z < 55 and rng.random() < (.044 if worn else .008) and not faced:
                    continue
                # Inset from the outside edge, with worn arrises and a wider
                # horizontal joint where slabs have shifted or been quarried.
                inset = rng.uniform(-.18, .36 if worn else .16) - h * .19
                key = rng.choices(("marl", "honey", "pale"), weights=(.48, .24, .28))[0]
                rot = Matrix.Rotation(side * math.pi / 2, 3, "Z")
                point = rot @ Vector((centre, -top + .96 + inset, z + (h - foot) / 2))
                size = (length - .046, 1.97, h - rng.uniform(.013, .046) + foot)
                angles = (rng.uniform(-.017, .017), rng.uniform(-.013, .013),
                          side * math.pi / 2 + rng.uniform(-.028, .028))
                if faced:
                    centreline = rot @ Vector((centre, -top + .91 + .26*inset, z + .5*h))
                    block = bmesh.ops.create_cube(pieces["tura"], size=1.0,
                                                  matrix=placement(centreline, angles, size))
                    # Splay the bottom edge out to the foot of the course.
                    for v in block["verts"]:
                        if v.co.z < z + .5*h and v.co.x < centreline.x:
                            v.co.x -= h * PYR_HALF / PYR_HEIGHT
                else:
                    bm_box(pieces[key], point, size, angles)
        z += h

    parts = []
    for i, (name, bm) in enumerate(pieces.items()):
        if name != "quarry":
            # Add real bevels. Close-up camera moves across these blocks.
            bmesh.ops.bevel(bm, geom=bm.edges[:], offset=.047 if name == "tura" else .065 + i * .014,
                             segments=1, profile=.5, affect='EDGES')
            for v in bm.verts:
                v.co += Vector((rng.uniform(-.027, .027), rng.uniform(-.028, .028), rng.uniform(-.022, .022)))
        parts.append(bm_object("Course", name, bm))
    # The pyramidion, with alternating electrum and azurite over a stone seat.
    # Keep a mathematically sharp tip. Split the surfaces for flat facets.
    def tier(z0, z1, mat, lip):
        bm = bmesh.new()
        rings = []
        for zc in (z0, z1):
            r = pyr_half_width(zc) + lip * (1 if zc < PYR_HEIGHT else 0)
            rings.append([bm.verts.new((x * r, y * r, zc))
                          for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        for j in range(4):
            k = (j + 1) % 4
            bm.faces.new((rings[0][j], rings[0][k], rings[1][k], rings[1][j]))
        bm.faces.new(tuple(reversed(rings[0])))
        if z1 < PYR_HEIGHT:
            bm.faces.new(tuple(rings[1]))
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0001)
        return bm_object("Crown", mat, bm)
    parts += [tier(cap - .23, cap + .29, "pale", .075),
              tier(cap + .29, cap + .57, "pyramidion", .10),
              tier(cap + .57, cap + .75, "lapis", .074),
              tier(cap + .75, PYR_HEIGHT, "pyramidion", .06)]
    return parts


def drift_height(x, y):
    """Height of the sand piled against the pyramid."""
    d = max(abs(x), abs(y)) - PYR_HALF
    p = Vector((x * 0.04, y * 0.04, 0.5))
    amount = 4.0 + 2.5 * noise.noise(p)
    ring = amount * math.exp(-max(d, 0.0) / 11.0) - 0.4
    # Version 2.10: the great drift is gone ("then the dunes shifted"): only a thin sheet of
    # it poked out of the casing, and the film shows the entrance free of the sand.
    h = ring
    h += 0.35 * noise.noise(Vector((x * 0.15, y * 0.15, 2.0)))
    h += 0.06 * math.sin((x * 0.9 + y * 0.4) * 1.6 + 2 * noise.noise(Vector((x * 0.05, y * 0.05, 3))))
    # Sink the outer edge below the desert floor.
    edge = max(abs(x), abs(y))
    return h * smoothstep(100, 88, edge) - 0.4 * smoothstep(88, 100, edge)


def build_drifts():
    """Sand piled around the base; faces buried deep inside the pyramid are removed."""
    obj = heightfield("Drifts", "dune_sand", -100, 100, -100, 100, 121, drift_height)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    hidden = [f for f in bm.faces if all(max(abs(v.co.x), abs(v.co.y)) < PYR_HALF - 12 for v in f.verts)]
    bmesh.ops.delete(bm, geom=hidden, context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def erased_name(front):
    """The chiselled-out royal name opposite the untouched gold cartouche.

    Cut scores into a solid oval field. Leave a smooth bevel near the rim,
    break up the strokes with stone chips and leave a few traces of gilding.
    The local seed must not change the dunes or palm positions.
    """
    rng = random.Random(1812)
    x, z = -5.4, 18.5
    bm = bmesh.new()
    scars = []
    for _ in range(47):
        a, b = rng.uniform(-.88, .88), rng.uniform(-1.8, 1.8)
        scars.append((a, b, rng.uniform(.18, .71), rng.uniform(.035, .119),
                      rng.uniform(.012, .11), rng.uniform(.29, .88)))

    def vertex(u, v, rear=False):
        r = math.hypot(u, v)
        xx, zz = u * 1.26, v * 2.36
        if rear:
            depth = .01
        else:
            dents = max(amt * max(0, 1 - abs(xx - a) / length - abs(zz - b - (xx-a)*s) / width)
                        for a, b, length, width, amt, s in scars)
            depth = .28 - (.075 + dents + rng.uniform(-.033, .033)) * smoothstep(.92, .61, r)
        return bm.verts.new((x + xx, front - depth, z + zz))

    middle = vertex(0, 0)
    last = []
    for ring in range(1, 24):
        row = []
        for k in range(72):
            angle = (k + rng.uniform(-.31, .31)) * math.tau / 72
            r = (min(22, ring) + rng.uniform(-.25, .25)) / 22
            row.append(vertex(r * math.cos(angle), r * math.sin(angle), ring == 23))
        for k in range(72):
            if ring == 1:
                bm.faces.new((middle, row[k-1], row[k]))
            else:
                bm.faces.new((last[k-1], row[k-1], row[k]))
                bm.faces.new((last[k-1], row[k], last[k]))
        last = row
    bm.faces.new(tuple(reversed(last)))
    return [
        bm_object("ErasedName", "stone", bm),
        torus("WornRing", "bronze", (x, front - .235, z), 1.05, .137,
              rotation=(90, 0, 0), scale=(1.25, 2.3, 1), segments=64),
        torus("GoldBead", "gold", (x, front - .334, z), 1.055, .052,
              rotation=(90, 0, 0), scale=(1.25, 2.3, 1), segments=64),
        box("WornBase", "bronze", (x, front - .23, z - 2.65), (2.46, .31, .28), .045),
        box("GoldLine", "gold", (x, front - .39, z - 2.65), (2.29, .035, .086), .012),
    ]


def build_entrance():
    """The north entrance: a stone porch with a dark doorway, a lintel, a chevron gable and a gold cartouche."""
    front = -(pyr_half_width(DOOR_Z) + 2.5)        # porch front face (y)
    back = -pyr_half_width(28) + 2                 # deep enough to sit inside the core
    depth = back - front
    mid = (front + back) / 2
    porch = bmesh.new()
    bm_box(porch, (-5.4, mid, 17.5), (7.2, depth, 13))     # left jamb block (z 11..24)
    bm_box(porch, (5.4, mid, 17.5), (7.2, depth, 13))      # right jamb block
    bm_box(porch, (0, mid, 13), (3.6, depth, 4))           # below the sill (z 11..15)
    bm_box(porch, (0, mid, 21.75), (3.6, depth, 4.5))      # above the door (z 19.5..24)
    parts = [bm_object("Porch", "sandstone", porch)] + erased_name(front)
    parts.append(box("Doorway", "black", (0, front + 4.0, 17.25), (3.7, 1.0, 4.6)))
    # Lintel and the two leaning gable slabs above it.
    parts.append(box("Lintel", "stone", (0, front - 0.25, 20.0), (5.2, 1.0, 1.1), 0.05))
    for sign in (-1, 1):
        slab = box("Gable", "stone", (sign * 1.55, front - 0.35, 22.3), (4.2, 1.2, 1.0), 0.05)
        slab.rotation_euler = (0, sign * math.radians(38), 0)
        parts.append(slab)
    parts.append(box("Jambs", "stone", (0, front - 0.1, 15.1), (4.4, 0.6, 0.3)))
    # The carved cartouche on the porch to the right of the doorway.
    cx, cz, cy = 5.4, 18.5, front - 0.12
    plaque = cylinder("CartPlaque", "faience", (cx, cy + 0.05, cz), (cx, cy - 0.15, cz), 1.0, segments=56, smooth=False)
    plaque.scale = (1.25, 2.35, 1)
    parts.append(plaque)
    parts.append(torus("CartRing", "gold", (cx, cy - 0.2, cz), 1.05, 0.14, rotation=(90, 0, 0), scale=(1.25, 2.3, 1), segments=48))
    parts.append(box("CartBar", "gold", (cx, cy - 0.2, cz - 2.65), (2.4, 0.3, 0.28), 0.03))
    # Raised glyphs: sun disc, ankh, water ripples, a bird and a reed leaf.
    gy = cy - 0.2
    parts.append(cylinder("GlyphSun", "gold", (cx, gy + 0.05, cz + 1.5), (cx, gy - 0.08, cz + 1.5), 0.36, segments=40))
    parts.append(sphere("SunStone", "carnelian", (cx, gy - .085, cz + 1.5), (.296, .065, .296)))
    parts.append(torus("GlyphAnkhLoop", "gold", (cx, gy, cz + 0.62), 0.17, 0.05, rotation=(90, 0, 0), scale=(0.8, 1.2, 1), segments=20))
    parts.append(box("GlyphAnkhBar", "gold", (cx, gy, cz + 0.35), (0.6, 0.12, 0.1)))
    parts.append(box("GlyphAnkhStem", "gold", (cx, gy, cz + 0.0), (0.12, 0.12, 0.65)))
    for k in range(3):
        for m in range(5):
            parts.append(box("GlyphWater%d_%d" % (k, m), "gold", (cx - 0.5 + m * 0.25, gy, cz - 0.65 - k * 0.18 + (m % 2) * 0.05),
                             (0.27, 0.1, 0.06)))
    parts.append(sphere("GlyphBird", "gold", (cx - 0.15, gy, cz - 1.45), (0.32, 0.08, 0.17)))
    parts.append(sphere("GlyphBirdHead", "gold", (cx + 0.2, gy, cz - 1.25), (0.1, 0.08, 0.1)))
    parts.append(cylinder("GlyphBirdLeg", "gold", (cx, gy, cz - 1.55), (cx, gy, cz - 1.95), 0.03, segments=6))
    parts.append(sphere("GlyphReed", "gold", (cx + 0.55, gy, cz - 1.6), (0.07, 0.08, 0.32)))
    return parts


def build_casing_debris():
    """Fallen casing blocks half buried in the desert sand around the base."""
    bm = bmesh.new()
    for k in range(70):
        side = random.randrange(4)
        across = random.uniform(-PYR_HALF, PYR_HALF)
        out = random.uniform(1, 14)
        p = Matrix.Rotation(side * math.pi / 2, 3, "Z") @ Vector((across, -(PYR_HALF + out), 0))
        if side == 0 and abs(across) < 20:
            continue                                  # keep the entrance drift clean
        size = (random.uniform(1.2, 2.6), random.uniform(1.0, 1.8), random.uniform(0.8, 1.5))
        # Version 2.15: rest on the desert floor itself (intro_dunes). The drift sheet they used to
        # sit on never showed in the game, so the blocks floated.
        z = dune_height(p.x + PYRAMID_SITE[0], p.y + PYRAMID_SITE[1]) - size[2] * 0.35
        bm_box(bm, (p.x, p.y, z), size, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, math.pi)))
    return bm_object("Debris", "casing_limestone", bm)


def build_intro_pyramid():
    parts = build_core_courses() + [build_casing_debris()] + build_entrance()
    pyramid = join_keep_uv("intro_pyramid", parts)
    world_uv(pyramid)
    export_counted("intro_pyramid", [pyramid])


# ----- Dunes -----

def dune_height(x, y):
    """Rolling dunes with sharp downwind crests, plus fine wind ripples."""
    warp = Vector((x * 0.004, y * 0.004, 0.0))
    shift = 40 * noise.noise(warp) + 25 * noise.noise(warp * 2.3 + Vector((5, 1, 0)))
    # Crests run across the wind (wind blows toward +X, +Y a little); each dune has a gentle
    # windward slope and a steep slip face.
    phase = ((x * 0.85 + y * 0.35 + shift) / 95.0) % 1.0
    profile = phase / 0.78 if phase < 0.78 else (1 - phase) / 0.22
    profile = profile * profile * (3 - 2 * profile)
    crest_height = 9 + 6 * noise.noise(Vector((x * 0.006, y * 0.006, 1.0)))
    h = crest_height * profile
    h += 5 * (noise.noise(Vector((x * 0.008, y * 0.008, 4.0))) + 0.4)      # broad swells
    h += 1.2 * noise.noise(Vector((x * 0.03, y * 0.03, 7.0)))             # lumps
    ripples = 0.12 * math.sin((x * 0.93 + y * 0.37) * 2 * math.pi / 8.0 + 3 * noise.noise(Vector((x * 0.02, y * 0.02, 9.0))))
    # Flat ground: the pyramid site (gently dished) and the camp, joined by a shallow valley.
    to_pyramid = math.hypot(x - PYRAMID_SITE[0], y - PYRAMID_SITE[1])
    to_camp = math.hypot(x, y)
    keep = min(smoothstep(105, 165, to_pyramid), smoothstep(22, 50, to_camp))
    if -30 < y < 170:
        keep = min(keep, max(smoothstep(30, 90, abs(x)), smoothstep(150, 170, y) if y > 0 else smoothstep(-10, -30, y)))
    flat = 0.25 * noise.noise(Vector((x * 0.02, y * 0.02, 11.0))) - 0.6 * smoothstep(140, 60, to_pyramid)
    flat *= smoothstep(10, 30, to_camp)                                    # camp ground stays at Z = 0
    return flat + keep * max(h, 0.0) + ripples * smoothstep(8, 25, to_camp)


def build_intro_dunes():
    dunes = heightfield("intro_dunes", "dune_sand", -300, 300, -300, 300, 257, dune_height)
    # Break up the four-metre scan's regular grid over long camera moves.
    # Smooth coordinate offsets keep the ripples continuous from one cell to
    # the next, even over the steep dune crests.
    world_uv(dunes, 8.0)
    mesh = dunes.data
    uv = mesh.uv_layers[0].data
    warped = []
    for v in mesh.vertices:
        x, y, _ = v.co
        w = Vector((x * .023, y * .023, 3))
        u = (x + 4.4 * noise.noise(w) + 2.6 * math.sin(.078 * y + .025 * x)) / 8.0
        v = (y + 3.8 * noise.noise(w + Vector((3, 4, 1))) + 1.6 * math.cos(.111 * x)) / 7.3
        warped.append((u, v))
    for loop in mesh.loops:
        uv[loop.index].uv = warped[loop.vertex_index]
    export_counted("intro_dunes", [dunes])


# ----- Camp -----
# Version 2.11 rebuilds the camp to match the realistic film: date palms with ringed trunks and
# fronds of real leaflets, a sagging, creased canvas tent, a ring of rough stones with burning
# logs and flames, textured wood and canvas (ArtSource/make_camp_textures.py), and desert scrub,
# grass and stones scattered round. Every part gets its own texture coordinates (in metres, or
# along the trunk and each leaflet) instead of an automatic unwrap, so textures keep their size.

CAMP_TILE = 1.0        # metres per texture repeat on the camp's wood, canvas and stone


def camp_uv(obj, tile=CAMP_TILE):
    """Box-projected texture coordinates in metres, from the part's place in the world."""
    bpy.context.view_layer.update()
    world_uv(obj, tile)
    return obj


def join_keep_uv(name, objects):
    """Like build_models.join(), but keeps each part's own texture coordinates."""
    select_only(objects)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return obj


class Sheet:
    """A mesh built by hand with texture coordinates: add_strip() adds a grid of points."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def quad(self, verts, uvs):
        try:
            face = self.bm.faces.new(verts)
        except ValueError:
            return
        for loop, coord in zip(face.loops, uvs):
            loop[self.uv].uv = coord

    def add_grid(self, points, uvs, both_sides=False):
        """points and uvs are rows of equal length; joins them into quads."""
        rows = [[self.bm.verts.new(p) for p in row] for row in points]
        for i in range(len(rows) - 1):
            for j in range(len(rows[i]) - 1):
                self.quad((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]),
                          (uvs[i][j], uvs[i + 1][j], uvs[i + 1][j + 1], uvs[i][j + 1]))
        if both_sides:                                   # The underside, facing the other way.
            back = [[self.bm.verts.new(p) for p in row] for row in points]
            for i in range(len(back) - 1):
                for j in range(len(back[i]) - 1):
                    self.quad((back[i][j], back[i][j + 1], back[i + 1][j + 1], back[i + 1][j]),
                              (uvs[i][j], uvs[i][j + 1], uvs[i + 1][j + 1], uvs[i + 1][j]))

    def object(self, name, mat, smooth=True):
        return finish(mesh_object(name, self.bm), mat, smooth)


def frame_along(direction):
    """Two directions square to "direction" (and to each other)."""
    d = Vector(direction).normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 0.01:
        side = d.cross(Vector((1, 0, 0)))
    side.normalize()
    return side, side.cross(d).normalized()


def tube_along(sheet, path, radii, sides=8, v_scale=1.0):
    """A tube through the points of "path" (a list of Vectors) with a radius for each point.
    Texture: once round (U), and along it one repeat every v_scale metres (V)."""
    points, uvs, run = [], [], 0.0
    for k, p in enumerate(path):
        ahead = path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]
        side, up = frame_along(ahead)
        if k > 0:
            run += (p - path[k - 1]).length
        ring, ring_uv = [], []
        for s in range(sides + 1):
            a = 2 * math.pi * s / sides
            ring.append(p + (side * math.cos(a) + up * math.sin(a)) * radii[k])
            ring_uv.append((s / sides, run / v_scale))
        points.append(ring)
        uvs.append(ring_uv)
    sheet.add_grid(points, uvs)


def bezier(p0, p1, p2, t):
    return p0 * (1 - t) ** 2 + p1 * 2 * t * (1 - t) + p2 * t * t


# ----- Date palms -----

def leaflet(sheet, root, along, outward, length, width):
    """One leaflet: a narrow blade folded along its midrib, both sides."""
    along, outward = along.normalized(), outward.normalized()
    normal = along.cross(outward).normalized()
    rows, uvs = [], []
    for k in range(3):
        t = k / 2
        centre = root + outward * length * t - normal * length * 0.18 * t * t     # Arches and droops.
        half = width * (0.55 if k == 0 else 1.0 if k == 1 else 0.05)
        rows.append([centre - along * half + normal * half * 0.25, centre + normal * half * 0.45, centre + along * half + normal * half * 0.25])
        uvs.append([(0.0, t), (0.5, t), (1.0, t)])
    sheet.add_grid(rows, uvs, both_sides=True)


def frond(leaves, stems, base, direction, length, droop, leaflets=42, dry=False):
    """A pinnate date palm frond: a tapering stem arching out and down, with stiff leaflets
    in two rows either side, set in a V (one up, one down), longest in the middle."""
    direction = Vector(direction).normalized()
    side, _ = frame_along(direction)
    steps = 10
    spine = [Vector(base) + direction * length * (k / steps) + Vector((0, 0, -droop * length * (k / steps) ** 2)) for k in range(steps + 1)]
    tube_along(stems, spine, [0.035 * (1 - 0.8 * k / steps) + 0.006 for k in range(steps + 1)], sides=5, v_scale=0.6)
    for i in range(leaflets):
        t = 0.18 + 0.8 * i / leaflets
        f = t * steps
        k = min(int(f), steps - 1)
        point = spine[k].lerp(spine[k + 1], f - k)
        tangent = (spine[k + 1] - spine[k]).normalized()
        lift = Vector((0, 0, 1)) - tangent * tangent.z
        lift.normalize()
        size = math.sin(math.pi * (0.1 + 0.9 * t)) * (0.62 if not dry else 0.5) + 0.12
        for sgn in (-1, 1):
            vee = 0.55 if (i + (sgn > 0)) % 2 else -0.15         # Alternate leaflets up and level: the V.
            twist = random.uniform(-0.12, 0.12)
            out = side * sgn + tangent * 0.75 + lift * (vee + twist)
            leaflet(leaves, point, tangent, out, size * length / 3.2, 0.04)


def date_palm(name, base, lean, height, turn, fronds=22):
    """A date palm: a gently curving trunk covered in old leaf bases, a skirt of dead fronds,
    a crown of living fronds and hanging bunches of dates."""
    bx, by = base
    d = Vector((math.cos(turn), math.sin(turn), 0))
    p0, p1, p2 = Vector((bx, by, -0.3)), Vector((bx, by, 0)) + d * lean * 0.15 + Vector((0, 0, height * 0.55)), Vector((bx, by, 0)) + d * lean + Vector((0, 0, height))

    trunk = Sheet()
    path = [bezier(p0, p1, p2, k / 40) for k in range(41)]
    radii = [0.2 - 0.04 * k / 40 + 0.1 * math.exp(-k / 2.5) + 0.012 * math.sin(k * 2.1) for k in range(41)]
    tube_along(trunk, path, radii, sides=18, v_scale=0.6)
    parts = [trunk.object(name + "Trunk", "palm_trunk")]
    top = path[-1]

    # The cut-off leaf bases bunched under the crown.
    boots = Sheet()
    for k in range(14):
        a = 2 * math.pi * k / 14 + random.uniform(-0.2, 0.2)
        out = Vector((math.cos(a), math.sin(a), 0))
        start = top + Vector((0, 0, -0.5 + random.uniform(-0.1, 0.1)))
        tube_along(boots, [start, start + out * 0.18 + Vector((0, 0, 0.35))], [0.07, 0.04], sides=5, v_scale=0.6)
    parts.append(boots.object(name + "Boots", "palm_trunk"))

    leaves, stems, dry_leaves, dry_stems = Sheet(), Sheet(), Sheet(), Sheet()
    golden = math.radians(137.5)
    for k in range(fronds):
        a = k * golden + turn
        rise = 0.9 - 1.5 * (k / fronds) ** 1.3                 # The newest stand up; the oldest arch over.
        direction = Vector((math.cos(a), math.sin(a), rise))
        frond(leaves, stems, top + Vector((0, 0, 0.05 * (fronds - k) / fronds)), direction,
              random.uniform(3.0, 3.8), 0.18 + 0.25 * (k / fronds) + random.uniform(0, 0.08))
    for k in range(9):                                       # The skirt of dead fronds hanging down.
        a = k * 2 * math.pi / 9 + random.uniform(-0.2, 0.2)
        direction = Vector((0.35 * math.cos(a), 0.35 * math.sin(a), -1))
        frond(dry_leaves, dry_stems, top + Vector((0, 0, -0.35)), direction, random.uniform(2.0, 2.6), 0.02, leaflets=22, dry=True)
    parts += [leaves.object(name + "Fronds", "palm_leaf"), stems.object(name + "Stems", "palm_leaf"),
              dry_leaves.object(name + "Dead", "palm_dry"), dry_stems.object(name + "DeadStems", "palm_dry")]

    # Bunches of dates hanging on long orange stalks.
    fruit = bmesh.new()
    stalks = Sheet()
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        out = Vector((math.cos(a), math.sin(a), 0))
        start = top + out * 0.25 + Vector((0, 0, -0.2))
        hang = [start, start + out * 0.4 + Vector((0, 0, -0.15)), start + out * 0.55 + Vector((0, 0, -0.75))]
        tube_along(stalks, hang, [0.025, 0.02, 0.015], sides=5)
        for j in range(16):
            strand_end = hang[2] + Vector((random.uniform(-0.18, 0.18), random.uniform(-0.18, 0.18), random.uniform(-0.45, 0)))
            tube_along(stalks, [hang[1], strand_end], [0.006, 0.004], sides=3)
            for m in range(5):
                spot = hang[1].lerp(strand_end, 0.4 + 0.15 * m) + Vector((random.uniform(-0.03, 0.03), random.uniform(-0.03, 0.03), 0))
                bmesh.ops.create_uvsphere(fruit, u_segments=8, v_segments=6, radius=1.0,
                                          matrix=placement(spot, (random.uniform(0, 3), random.uniform(0, 3), 0), (0.018, 0.018, 0.028)))
    parts += [stalks.object(name + "Stalks", "dates"), bm_object(name + "Dates", "dates", fruit, smooth=True)]
    for part in parts:
        if part.name.endswith("Dates"):
            camp_uv(part, 0.1)
    return parts


# ----- Tent -----

def canvas_panel(sheet, corners, nu, nv, sag, creases):
    """A sheet of canvas between four corners (bottom-left, bottom-right, top-right, top-left),
    sagging in the middle and creased by pulls toward the corners. Texture in metres."""
    bl, br, tr, tl = (Vector(c) for c in corners)
    normal = (br - bl).cross(tl - bl).normalized()
    rows, uvs = [], []
    width, height = (br - bl).length, (tl - bl).length
    for i in range(nu + 1):
        u = i / nu
        row, row_uv = [], []
        for j in range(nv + 1):
            v = j / nv
            p = bl.lerp(br, u).lerp(tl.lerp(tr, u), v)
            dip = sag * math.sin(math.pi * u) * math.sin(math.pi * v)
            # Diagonal creases from the pulled corners, and a little lumpiness.
            crease = creases * math.sin((u + v) * 22) * math.sin(math.pi * u) * v ** 2
            crease += creases * 0.6 * math.sin((u - v) * 17) * math.sin(math.pi * u) * (1 - v)
            lump = 0.006 * noise.noise(p * 3.0)
            row.append(p - normal * (dip + crease + lump))
            row_uv.append((u * width, v * height))
        rows.append(row)
        uvs.append(row_uv)
    sheet.add_grid(rows, uvs, both_sides=True)


def build_tent(origin):
    ox, oy = origin
    length, half_width, height = 3.4, 1.45, 2.15
    canvas = Sheet()
    for side in (-1, 1):
        # One roof side, from the ground edge up to the ridge.
        foot0, foot1 = (side * half_width, -length / 2, 0.02), (side * half_width, length / 2, 0.02)
        ridge0, ridge1 = (0, -length / 2, height), (0, length / 2, height)
        corners = (foot0, foot1, ridge1, ridge0) if side < 0 else (foot1, foot0, ridge0, ridge1)
        canvas_panel(canvas, corners, 40, 18, 0.06, 0.008)
        # A short wall skirt turned out along the ground.
        canvas_panel(canvas, ((side * (half_width + 0.15), -length / 2, 0.0), (side * (half_width + 0.15), length / 2, 0.0),
                              foot1, foot0) if side < 0 else
                     ((side * (half_width + 0.15), length / 2, 0.0), (side * (half_width + 0.15), -length / 2, 0.0), foot0, foot1),
                     30, 2, 0.01, 0.004)
    # The closed back wall.
    canvas_panel(canvas, ((half_width, length / 2, 0.02), (-half_width, length / 2, 0.02), (0, length / 2, height), (0, length / 2, height)),
                 16, 10, 0.03, 0.006)
    # The two front flaps, drawn back and tied to the side so the doorway stands open.
    for sign in (-1, 1):
        canvas_panel(canvas, ((sign * half_width, -length / 2, 0.02), (sign * half_width * 1.2, -length / 2 - 0.3, 0.02),
                              (sign * 0.3, -length / 2 - 0.08, height * 0.85), (0, -length / 2, height)), 10, 14, 0.05, 0.012)
    parts = [canvas.object("TentCanvas", "tent_canvas")]
    # Rolled flap ties and a dark inside. Version 2.15: the rolls lie along the front edge of the roof,
    # where the flaps are tied back (they used to hang loose in the doorway).
    for sign in (-1, 1):
        low, high = 0.2, height * 0.7
        parts.append(camp_uv(cylinder("FlapRoll", "tent_canvas", (sign * half_width * (1 - low / height), -length / 2 - 0.1, low),
                                      (sign * half_width * (1 - high / height), -length / 2 - 0.1, high), 0.06, segments=12)))
    # The sewn back wall closes the tent. A rectangular liner can protrude
    # through the sloping canvas and shows up as a black patch on the roof.
    parts.append(camp_uv(box("TentFloor", "canvas", (0, 0, 0.01), (2.7, 3.3, 0.02))))
    # Poles, ridge, guy ropes, wooden pegs.
    parts.append(camp_uv(cylinder("RidgePole", "camp_wood", (0, -length / 2 - 0.15, height + 0.02), (0, length / 2 + 0.15, height + 0.02), 0.03, segments=10)))
    for y in (-length / 2 - 0.05, length / 2 + 0.05):
        parts.append(camp_uv(cylinder("Pole", "camp_wood", (0, y, 0), (0, y, height + 0.14), 0.032, segments=10)))
        dy = -1 if y < 0 else 1
        stake = Vector((0, y + dy * 1.7, 0))
        mid = Vector((0, y + dy * 0.85, (height + 0.1) / 2 - 0.05))           # Ropes sag a little.
        sag_rope = Sheet()
        tube_along(sag_rope, [Vector((0, y, height + 0.1)), mid, stake + Vector((0, 0, 0.18))], [0.007] * 3, sides=5)
        parts.append(sag_rope.object("GuyRope", "rope"))
        parts.append(camp_uv(cylinder("Stake", "camp_wood", (stake.x, stake.y, -0.05), (stake.x, stake.y + dy * 0.06, 0.25), 0.02, segments=6)))
    for sx in (-1, 1):
        for sy in (-1.2, -0.4, 0.4, 1.2):
            edge = (sx * half_width, sy, 0.15)
            peg = (sx * (half_width + 0.5), sy, 0)
            parts.append(camp_uv(cylinder("Peg", "camp_wood", (peg[0], peg[1], -0.03), (peg[0] + sx * 0.03, peg[1], 0.16), 0.014, segments=6)))
            parts.append(cylinder("Loop", "rope", edge, (peg[0], peg[1], 0.13), 0.005, segments=5))
    # A camp cot, bedroll and rucksack inside the doorway.
    parts.append(camp_uv(box("Cot", "tent_canvas", (-0.6, 0.3, 0.42), (0.7, 1.9, 0.04))))
    for x in (-0.92, -0.28):
        parts.append(camp_uv(cylinder("CotRail", "camp_wood", (x, -0.65, 0.42), (x, 1.25, 0.42), 0.02, segments=8)))
        for y in (-0.6, 1.2):
            parts.append(camp_uv(cylinder("CotLeg", "camp_wood", (x, y, 0), (x, y, 0.42), 0.018, segments=6)))
    parts.append(camp_uv(cylinder("Bedroll", "olive", (-0.6, 0.5, 0.56), (-0.6, 1.2, 0.56), 0.11, segments=16)))
    parts.append(camp_uv(box("Rucksack", "khaki", (0.65, -0.9, 0.26), (0.42, 0.3, 0.52), 0.05)))
    parts.append(camp_uv(box("RuckFlap", "leather", (0.65, -1.06, 0.4), (0.38, 0.03, 0.22), 0.01)))
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
    return parts


# ----- Table, crates and tools -----

def build_table(origin):
    ox, oy = origin
    parts = [box("TableTop", "camp_wood", (0, 0, 0.75), (1.3, 0.75, 0.04), 0.01)]
    for x in (-0.55, 0.55):
        parts.append(cylinder("LegA", "camp_wood", (x, -0.33, 0.0), (x, 0.33, 0.73), 0.02, segments=8))
        parts.append(cylinder("LegB", "camp_wood", (x, 0.33, 0.0), (x, -0.33, 0.73), 0.02, segments=8))
        parts.append(cylinder("Pivot", "iron", (x - 0.03, 0, 0.365), (x + 0.03, 0, 0.365), 0.012, segments=8))
    parts.append(cylinder("Brace", "camp_wood", (-0.55, 0, 0.365), (0.55, 0, 0.365), 0.015, segments=8))
    # A map held open by rolled ends, with a route and an X.
    parts.append(box("Map", "papyrus", (-0.15, 0.0, 0.775), (0.62, 0.46, 0.004)))
    for x in (-0.46, 0.16):
        parts.append(cylinder("MapRoll", "papyrus", (x, -0.23, 0.79), (x, 0.23, 0.79), 0.016, segments=10))
    for k in range(6):
        parts.append(box("Route%d" % k, "black", (-0.36 + k * 0.07, -0.1 + 0.03 * math.sin(k), 0.778), (0.05, 0.006, 0.002), (0, 0, 0.3 * math.cos(k))))
    for a in (0.785, -0.785):
        parts.append(box("MapX", "red_cloth", (0.06, 0.08, 0.779), (0.07, 0.012, 0.002), (0, 0, a)))
    parts.append(cylinder("Compass", "brass", (-0.05, -0.15, 0.777), (-0.05, -0.15, 0.79), 0.035, segments=16))
    # Hurricane oil lamp.
    lx, ly, lz = 0.42, 0.12, 0.77
    parts.append(lathe("LampTank", "brass", [(0, 0), (0.07, 0), (0.075, 0.03), (0.06, 0.06), (0.03, 0.07), (0, 0.07)], 20, (lx, ly, lz)))
    parts.append(lathe("LampGlass", "crystal", [(0.025, 0.07), (0.05, 0.1), (0.055, 0.15), (0.04, 0.2), (0.025, 0.22)], 20, (lx, ly, lz)))
    parts.append(lathe("LampFlame", "flame_glow", [(0, 0.09), (0.012, 0.1), (0.008, 0.13), (0, 0.15)], 10, (lx, ly, lz)))
    parts.append(lathe("LampCap", "brass", [(0.025, 0.22), (0.05, 0.235), (0.02, 0.26), (0, 0.26)], 16, (lx, ly, lz)))
    for sx in (-1, 1):
        parts.append(cylinder("LampGuard", "iron", (lx + sx * 0.065, ly, lz + 0.05), (lx + sx * 0.06, ly, lz + 0.22), 0.004, segments=5))
    parts.append(torus("LampHandle", "iron", (lx, ly, lz + 0.27), 0.06, 0.004, rotation=(90, 0, 0), scale=(1, 0.8, 1), segments=16))
    parts.append(lathe("Mug", "white", [(0, 0), (0.04, 0), (0.042, 0.09), (0.038, 0.09), (0.036, 0.01), (0, 0.01)], 14, (0.3, -0.25, 0.77)))
    # A folding chair.
    chair = [box("Seat", "tent_canvas", (0, 0, 0.45), (0.45, 0.42, 0.02)),
             box("Back", "tent_canvas", (0, 0.22, 0.75), (0.45, 0.02, 0.3), (0.15, 0, 0))]
    for x in (-0.22, 0.22):
        chair.append(cylinder("ChairLegA", "camp_wood", (x, -0.22, 0), (x, 0.22, 0.45), 0.015, segments=6))
        chair.append(cylinder("ChairLegB", "camp_wood", (x, 0.22, 0), (x, -0.2, 0.45), 0.015, segments=6))
        chair.append(cylinder("ChairPost", "camp_wood", (x, 0.18, 0.45), (x, 0.25, 0.92), 0.015, segments=6))
    bpy.context.view_layer.update()
    for obj in chair:
        obj.matrix_world = Matrix.Translation((0.1, -0.75, 0)) @ Matrix.Rotation(math.pi, 4, "Z") @ obj.matrix_world
    parts += chair
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
        camp_uv(obj)
    return parts


def build_crates(origin):
    ox, oy = origin
    parts = []
    for (x, y, z, w, d, h, turn) in ((0, 0, 0, 0.85, 0.6, 0.6, 0.1), (0.05, 0.02, 0.6, 0.6, 0.45, 0.42, -0.25)):
        crate = bmesh.new()
        bm_box(crate, (0, 0, h / 2), (w - 0.04, d - 0.04, h - 0.02))
        for k in range(3):
            bm_box(crate, (0, 0, h * (0.18 + 0.32 * k)), (w, d, h * 0.22))
        for sx in (-1, 1):
            for sy in (-1, 1):
                bm_box(crate, (sx * (w / 2 - 0.03), sy * (d / 2 - 0.03), h / 2), (0.07, 0.07, h))
        obj = bm_object("Crate", "camp_wood", crate)
        obj.location = (x, y, z)
        obj.rotation_euler = (0, 0, turn)
        parts.append(obj)
    parts.append(box("Stencil", "black", (0.0, -0.31, 0.3), (0.3, 0.005, 0.08), (0, 0, 0.1)))
    top, foot = Vector((0.55, -0.1, 0.95)), Vector((0.95, -0.45, 0.02))
    parts.append(cylinder("ShovelShaft", "camp_wood", foot + (top - foot) * 0.3, top, 0.018, segments=8))
    parts.append(torus("ShovelGrip", "camp_wood", top + (top - foot).normalized() * 0.08, 0.06, 0.012, rotation=(60, 0, 45), segments=16))
    blade = lathe("ShovelBlade", "iron", [(0, 0), (0.06, 0.03), (0.12, 0.15), (0.11, 0.3), (0.03, 0.33), (0, 0.33)], 16)
    blade.scale = (1, 0.18, 1)
    blade.rotation_mode = "QUATERNION"
    blade.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(top - foot)
    blade.location = foot
    parts.append(blade)
    base, grip = Vector((-0.7, -0.4, 0.0)), Vector((-0.95, -0.7, 0.85))
    head_mid = base + (grip - base) * 0.12 + Vector((0, 0, 0.12))
    parts.append(cylinder("PickShaft", "camp_wood", head_mid, grip, 0.022, segments=8))
    parts.append(tube("PickHead", "iron", [head_mid + Vector((0.3, 0.25, -0.2)), head_mid + Vector((0.15, 0.1, 0.03)),
                                          head_mid, head_mid + Vector((-0.15, -0.1, 0.05)), head_mid + Vector((-0.32, -0.26, -0.08))],
                      0.03, [0.15, 0.8, 1.2, 0.8, 0.3]))
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
        camp_uv(obj)
    return parts


# ----- Fire, stones, logs and scrub -----

def rough_stone(bm, location, size, turn):
    """A rounded, lumpy stone."""
    stone = bmesh.new()
    bmesh.ops.create_icosphere(stone, subdivisions=3, radius=1.0)
    seed = Vector((random.uniform(0, 50), random.uniform(0, 50), random.uniform(0, 50)))
    for v in stone.verts:
        v.co *= 1 + 0.18 * noise.noise(v.co * 1.6 + seed) + 0.05 * noise.noise(v.co * 5 + seed)
        v.co.z = max(v.co.z, -0.55)                       # A flat-ish underside, sitting in the sand.
    bmesh.ops.transform(stone, matrix=placement(location, (0, 0, turn), size), verts=stone.verts[:])
    mesh = bpy.data.meshes.new("tmp")
    stone.to_mesh(mesh)
    stone.free()
    bm.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)


def log(sheet, start, end, radius, bark_turns=1.0):
    """A log: a slightly crooked, knobbly tube."""
    start, end = Vector(start), Vector(end)
    path, radii = [], []
    for k in range(9):
        t = k / 8
        p = start.lerp(end, t) + Vector((0.02 * noise.noise(start * 3 + Vector((t * 2, 0, 0))), 0.02 * noise.noise(end * 3 + Vector((0, t * 2, 0))), 0))
        path.append(p)
        radii.append(radius * (1 + 0.08 * noise.noise(p * 7)))
    tube_along(sheet, path, radii, sides=12, v_scale=0.8)


def flame(bm, base, height, width, lean, turn):
    """One tongue of flame: a twisted, tapering blade."""
    rows = 8
    verts = []
    for k in range(rows + 1):
        t = k / rows
        centre = Vector(base) + Vector((lean * t * t * math.cos(turn), lean * t * t * math.sin(turn), height * t))
        w = width * math.sin(math.pi * min(1.0, 0.15 + t)) * (1 - t) ** 0.6
        a = turn + 2.2 * t
        offset = Vector((math.cos(a), math.sin(a), 0)) * w
        verts.append((bm.verts.new(centre - offset), bm.verts.new(centre + offset),
                      bm.verts.new(centre - offset), bm.verts.new(centre + offset)))
    for k in range(rows):
        a0, b0, c0, d0 = verts[k]
        a1, b1, c1, d1 = verts[k + 1]
        bm.faces.new((a0, b0, b1, a1))
        bm.faces.new((c1, d1, d0, c0))          # The back, so it shows from both sides.


def build_campfire(origin):
    ox, oy = origin
    stones = bmesh.new()
    for k in range(14):
        a = 2 * math.pi * k / 14 + random.uniform(-0.08, 0.08)
        size = (random.uniform(0.13, 0.19), random.uniform(0.1, 0.15), random.uniform(0.08, 0.13))
        rough_stone(stones, (0.62 * math.cos(a), 0.62 * math.sin(a), size[2] * 0.45), size, a)
    parts = [camp_uv(bm_object("FireStones", "camp_rock", stones, smooth=True), 0.5)]
    parts.append(lathe("Ash", "basalt", [(0, 0.06), (0.25, 0.05), (0.45, 0.01), (0.52, 0)], 24))
    wood, char = Sheet(), Sheet()
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.3
        outer = Vector((0.6 * math.cos(a), 0.6 * math.sin(a), 0.05))
        inner = Vector((0.05 * math.cos(a), 0.05 * math.sin(a), 0.38))
        mid = outer.lerp(inner, 0.55)
        log(wood, outer, mid, 0.05)
        log(char, mid, inner, 0.045)
    parts += [wood.object("FireLogs", "camp_wood"), char.object("Charred", "black")]
    embers = bmesh.new()
    for k in range(50):
        a, r = random.uniform(0, 2 * math.pi), random.uniform(0, 0.34)
        bm_gem(embers, (r * math.cos(a), r * math.sin(a), 0.06 - r * 0.08), (random.uniform(0.025, 0.05),) * 2 + (0.02,), (0, 0, a))
    parts.append(bm_object("Embers", "ember_glow", embers))
    flames = bmesh.new()
    for k in range(9):
        a = 2 * math.pi * k / 9 + random.uniform(-0.3, 0.3)
        r = random.uniform(0.0, 0.16)
        flame(flames, (r * math.cos(a), r * math.sin(a), 0.1), random.uniform(0.3, 0.6), random.uniform(0.04, 0.08), random.uniform(0.02, 0.1), a)
    parts.append(bm_object("Flames", "flame_core", flames, smooth=True))
    # A copper kettle on the sand beside the fire. The bail, raised lid
    # and curved spout remain legible against the bright coals.
    x, y = .89, -.06
    parts.append(lathe("Kettle", "copper", [(0, 0), (.105, 0), (.143, .025), (.15, .07),
        (.135, .138), (.105, .167), (.092, .174), (.092, .192), (0, .192)], 24, (x, y, .006)))
    parts.append(lathe("KettleLid", "iron", [(0, .19), (.101, .19), (.099, .2), (.062, .214),
        (0, .215)], 24, (x, y, .006)))
    parts.append(sphere("Knob", "camp_wood", (x, y, .233), (.023, .023, .019), 12, 6))
    parts.append(tube("Bail", "iron", [(x + .11 * math.cos(a), y, .156 + .18 * math.sin(a))
        for a in (math.pi * i / 12 for i in range(13))], .006))
    parts.append(tube("Spout", "copper", [(x + .103, y, .063), (x + .18, y, .074),
        (x + .19, y, .216), (x + .247, y, .22)], .027, [1.6, 1.26, .68, .7]))
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
    return parts


def scrub(bm_twigs, location, size):
    """A low desert bush: dry twigs branching out from the ground."""
    centre = Vector(location)
    for k in range(int(10 * size)):
        a = random.uniform(0, 2 * math.pi)
        out = Vector((math.cos(a), math.sin(a), random.uniform(0.6, 1.6))).normalized()
        start = centre + Vector((random.uniform(-0.05, 0.05), random.uniform(-0.05, 0.05), 0))
        mid = start + out * size * 0.35 + Vector((0, 0, 0.05))
        end = mid + (out + Vector((random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), 0.2))).normalized() * size * 0.3
        tube_along(bm_twigs, [start, mid, end], [0.012 * size, 0.008 * size, 0.003], sides=4)
        for j in range(3):                                 # Side twigs.
            root = mid.lerp(end, j / 3)
            tip = root + Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(0, 1))).normalized() * size * 0.15
            tube_along(bm_twigs, [root, tip], [0.004 * size, 0.0015], sides=3)


def grass(sheet, location, blades):
    """A tuft of dry desert grass: thin bent blades."""
    centre = Vector(location)
    for k in range(blades):
        a = random.uniform(0, 2 * math.pi)
        lean = Vector((math.cos(a), math.sin(a), 0)) * random.uniform(0.1, 0.35)
        h = random.uniform(0.2, 0.45)
        side = Vector((-math.sin(a), math.cos(a), 0)) * 0.006
        rows, uvs = [], []
        for j in range(4):
            t = j / 3
            p = centre + lean * t * t + Vector((0, 0, h * t))
            w = 1 - t
            rows.append([p - side * w, p + side * w])
            uvs.append([(0.4, t), (0.6, t)])
        sheet.add_grid(rows, uvs, both_sides=True)


def build_intro_camp():
    random.seed(193604)   # Match the staged camp when rebuilding the complete set.
    parts = []
    parts += build_tent((-4.0, 3.0))
    parts += build_table((1.6, 0.4))
    parts += build_crates((3.6, 1.6))
    parts += build_campfire((0.0, -3.2))
    parts += date_palm("PalmA", (-8.5, 6.5), 1.8, 10.5, math.radians(-30), 24)
    parts += date_palm("PalmB", (6.5, 7.0), 2.4, 8.5, math.radians(200), 22)
    parts += date_palm("PalmC", (9.0, 1.5), 1.2, 6.5, math.radians(160), 18)
    parts += date_palm("PalmD", (-12.0, -2.0), 0.6, 3.2, math.radians(40), 14)     # A young palm.
    # Logs to sit on around the fire, with their cut ends showing.
    seats = Sheet()
    log(seats, (-1.7, -4.4, 0.18), (-0.95, -5.1, 0.17), 0.18)
    log(seats, (1.25, -4.85, 0.16), (1.95, -4.05, 0.17), 0.16)
    parts.append(seats.object("SeatLogs", "camp_wood"))
    for (a, b, r) in (((-1.7, -4.4, 0.18), (-0.95, -5.1, 0.17), 0.18), ((1.25, -4.85, 0.16), (1.95, -4.05, 0.17), 0.16)):
        for end, other in ((a, b), (b, a)):
            d = (Vector(end) - Vector(other)).normalized()
            parts.append(camp_uv(cylinder("LogEnd", "camp_wood", Vector(end), Vector(end) + d * 0.01, r * 0.97, segments=12), 0.4))
    # A water barrel by the tent.
    parts.append(camp_uv(lathe("Barrel", "camp_wood", [(0, 0), (0.26, 0), (0.3, 0.4), (0.26, 0.8), (0, 0.8)], 20, (-1.9, 4.6, 0))))
    for z in (0.12, 0.68):
        parts.append(torus("Hoop", "iron", (-1.9, 4.6, z), 0.275, 0.015, segments=24))
    # Stones, scrub and dry grass scattered over the camp ground.
    random.seed(77)
    pebbles = bmesh.new()
    for k in range(40):
        a, r = random.uniform(0, 2 * math.pi), random.uniform(3, 16)
        s = random.uniform(0.05, 0.22)
        rough_stone(pebbles, (r * math.cos(a), r * math.sin(a), 0.0), (s, s * random.uniform(0.6, 1), s * 0.6), a)
    parts.append(camp_uv(bm_object("Stones", "camp_rock", pebbles, smooth=True), 0.5))
    twigs, tufts = Sheet(), Sheet()
    for (x, y, s) in ((-7, -6, 1.0), (5, -7, 0.8), (11, -3, 1.2), (-10, 3, 0.9), (2, 9, 0.7), (-3, 10, 1.1), (13, 6, 1.0)):
        scrub(twigs, (x, y, 0), s)
    for k in range(30):
        a, r = random.uniform(0, 2 * math.pi), random.uniform(4, 18)
        grass(tufts, (r * math.cos(a), r * math.sin(a), 0), random.randint(8, 16))
    parts += [twigs.object("Scrub", "palm_dry"), tufts.object("Grass", "palm_dry")]
    camp = join_keep_uv("intro_camp", parts)
    export_counted("intro_camp", [camp])


# ----- Treasure -----

def heap(bm_coins, bm_gems, centre, radius, height, coins, gems, squash=(1.0, 1.0), base_z=0.0, xf=None):
    """A heap of gold: returns a lumpy dome object and scatters coins and gems over its surface.
    xf (optional matrix) moves the coins and gems the same way the caller will move the dome."""
    xf = xf if xf is not None else Matrix.Identity(4)
    cx, cy = centre
    sx, sy = squash
    bm = bmesh.new()
    rings, segs = 16, 48
    def surface(r):
        return height * (1 - r * r) ** 1.3
    top = bm.verts.new((cx, cy, base_z + height))
    prev = None
    rows = []
    for i in range(1, rings + 1):
        r = i / rings
        row = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            x, y = cx + r * radius * sx * math.cos(a), cy + r * radius * sy * math.sin(a)
            lump = 0.045 * height * noise.noise(Vector((x * 4, y * 4, base_z))) * (1 - r)
            row.append(bm.verts.new((x, y, base_z + surface(r) + lump - (0.01 if i == rings else 0))))
        rows.append(row)
    for k in range(segs):
        bm.faces.new((top, rows[0][k], rows[0][(k + 1) % segs]))
    for i in range(rings - 1):
        for k in range(segs):
            bm.faces.new((rows[i][k], rows[i + 1][k], rows[i + 1][(k + 1) % segs], rows[i][(k + 1) % segs]))
    dome = bm_object("Heap", "gold", bm, smooth=True)
    def place(count, add):
        for n in range(count):
            r = math.sqrt(random.random()) * 1.05
            a = random.uniform(0, 2 * math.pi)
            x, y = cx + r * radius * sx * math.cos(a), cy + r * radius * sy * math.sin(a)
            z = base_z + (surface(r) if r < 1 else 0.0)
            # Use the same rippled height under the loose metal as on the mesh.
            z += 0.045 * height * noise.noise(Vector((x * 4, y * 4, base_z))) * max(0, 1 - r)
            slope = 2.6 * height * r * (1 - min(r, 1) ** 2) ** 0.3 / radius
            normal = Vector((math.cos(a) * slope, math.sin(a) * slope, 1)).normalized()
            normal = (normal + Vector((random.uniform(-0.5, 0.5), random.uniform(-0.5, 0.5), 0))).normalized()
            add(xf @ Vector((x, y, z)), (xf.to_3x3() @ normal).normalized())
    place(coins, lambda p, n: bm_disc(bm_coins, p + n * 0.003, n, random.uniform(0.016, 0.024), 0.004))
    place(gems, lambda p, n: bm_gem(bm_gems[random.randrange(len(bm_gems))], p + n * 0.01,
                                    (random.uniform(0.02, 0.04),) * 2 + (random.uniform(0.015, 0.03),),
                                    (random.uniform(0, 3), random.uniform(0, 3), random.uniform(0, 3))))
    return dome


def chest(origin, turn, bm_coins, bm_gems, open_angle=-105):
    """A wooden chest with gold bands, its lid thrown back and gold heaped over the top."""
    ox, oy = origin
    w, d, h = 0.95, 0.58, 0.5
    wood, bands = bmesh.new(), bmesh.new()
    bm_box(wood, (0, 0, h / 2), (w, d, h))
    for x in (-w / 2 + 0.03, -0.15, 0.15, w / 2 - 0.03):
        bm_box(bands, (x, 0, h / 2), (0.05, d + 0.02, h + 0.01))
    bm_box(bands, (0, 0, 0.03), (w + 0.02, d + 0.02, 0.05))
    bm_box(bands, (0, -d / 2 - 0.01, h - 0.1), (0.12, 0.02, 0.16))        # lock plate
    hinge = Matrix.Translation((0, d / 2, h)) @ Matrix.Rotation(math.radians(open_angle), 4, "X")
    for bm_, size, offset in ((wood, (w, d, 0.14), (0, -d / 2, 0.07)), (bands, (w + 0.02, 0.06, 0.15), (0, -d + 0.03, 0.07)),
                              (bands, (0.05, d + 0.02, 0.15), (-w / 2 + 0.03, -d / 2, 0.07)), (bands, (0.05, d + 0.02, 0.15), (w / 2 - 0.03, -d / 2, 0.07))):
        bmesh.ops.create_cube(bm_, size=1.0, matrix=hinge @ Matrix.Translation(offset) @ Matrix.Diagonal(Vector(size)).to_4x4())
    turn_m = Matrix.Translation((ox, oy, 0)) @ Matrix.Rotation(turn, 4, "Z")
    parts = [bm_object("Chest", "wood", wood), bm_object("ChestBands", "gold", bands)]
    parts.append(heap(bm_coins, bm_gems, (0, 0), 0.42, 0.28, 260, 10, squash=(1.0, 0.6), base_z=h - 0.03, xf=turn_m))
    # Spill tumbling over the front edge onto the floor.
    parts.append(heap(bm_coins, bm_gems, (0.1, -0.6), 0.45, 0.12, 160, 6, xf=turn_m))
    for obj in parts:
        obj.matrix_world = turn_m @ obj.matrix_world
    return parts


def falcon():
    """A gold Horus falcon on a basalt pedestal, facing -Y, about 1.3 m tall in all."""
    p = [box("Pedestal", "basalt", (0, 0, 0.3), (0.5, 0.5, 0.6), 0.02),
         box("PedBand", "gold", (0, 0, 0.55), (0.52, 0.52, 0.05))]
    z0 = 0.6
    body = sphere("Body", "gold", (0, 0.02, z0 + 0.3), (0.15, 0.17, 0.26), 20, 12)
    body.rotation_euler = (math.radians(-12), 0, 0)
    p.append(body)
    p.append(sphere("Chest", "gold", (0, -0.07, z0 + 0.38), (0.12, 0.1, 0.16), 16, 10))
    p.append(sphere("Head", "gold", (0, -0.04, z0 + 0.6), (0.09, 0.1, 0.09), 16, 10))
    p.append(tube("Beak", "gold", [(0, -0.12, z0 + 0.61), (0, -0.16, z0 + 0.59), (0, -0.165, z0 + 0.55)], 0.022, [1, 0.7, 0.2]))
    for sx in (-1, 1):
        p.append(sphere("Eye", "obsidian", (sx * 0.06, -0.1, z0 + 0.63), (0.02, 0.012, 0.02), 8, 6))
        p.append(box("Tear", "lapis", (sx * 0.065, -0.085, z0 + 0.56), (0.012, 0.012, 0.06)))
        wing = sphere("Wing", "gold", (sx * 0.13, 0.06, z0 + 0.28), (0.05, 0.16, 0.3), 14, 10)
        wing.rotation_euler = (math.radians(-18), 0, 0)
        p.append(wing)
        for k in range(4):
            p.append(box("Feather", "lapis", (sx * 0.175, 0.06 + k * 0.03, z0 + 0.36 - k * 0.09), (0.012, 0.12, 0.018), (math.radians(-18), 0, 0)))
        p.append(cylinder("Leg", "gold", (sx * 0.06, -0.02, z0 + 0.08), (sx * 0.06, -0.02, z0), 0.025, segments=8))
        p.append(box("Talon", "gold", (sx * 0.06, -0.06, z0 + 0.01), (0.06, 0.1, 0.02)))
    p.append(box("Tail", "gold", (0, 0.2, z0 + 0.08), (0.12, 0.1, 0.2), (math.radians(-25), 0, 0)))
    # The double crown of Upper and Lower Egypt.
    p.append(lathe("CrownWhite", "white", [(0, 0), (0.06, 0), (0.05, 0.1), (0.035, 0.18), (0.03, 0.2), (0, 0.21)], 16, (0, -0.02, z0 + 0.66)))
    p.append(lathe("CrownRed", "red_cloth", [(0.075, 0), (0.08, 0.06), (0.065, 0.065), (0.062, 0.002)], 16, (0, -0.02, z0 + 0.65)))
    p.append(box("CrownBack", "red_cloth", (0, 0.04, z0 + 0.74), (0.12, 0.02, 0.18)))
    return join("Falcon", p)


def sarcophagus_lid():
    """An anthropoid gold coffin lid 2.1 m long, built lying along Z then leaned against the wall."""
    p = []
    shell = lathe("LidShell", "gold", [(0, 0), (0.18, 0.0), (0.24, 0.3), (0.3, 0.9), (0.32, 1.35), (0.27, 1.55),
                                       (0.2, 1.62), (0.24, 1.85), (0.22, 2.0), (0.12, 2.1), (0, 2.12)], 28)
    shell.scale = (1, 0.38, 1)
    p.append(shell)
    p.append(sphere("Face", "gold", (0, -0.1, 1.78), (0.12, 0.08, 0.15), 16, 10))
    for sx in (-0.045, 0.045):
        p.append(sphere("Eye", "obsidian", (sx, -0.17, 1.8), (0.025, 0.01, 0.012), 8, 6))
    p.append(cylinder("Beard", "lapis", (0, -0.16, 1.66), (0, -0.14, 1.52), 0.025, 0.02, segments=8))
    # Striped nemes lappets and a broad collar.
    for sx in (-1, 1):
        for k in range(7):
            p.append(box("Lappet", "lapis" if k % 2 else "gold", (sx * 0.2, -0.08, 1.85 - k * 0.05), (0.08, 0.06, 0.05)))
    for k in range(4):
        p.append(torus("Collar%d" % k, "lapis" if k % 2 else "gold", (0, -0.03, 1.48 - k * 0.04), 0.22 - k * 0.01, 0.018,
                       rotation=(0, 0, 0), scale=(1.2, 0.5, 1), segments=28))
    # Arms crossed over the chest holding crook and flail.
    for sx in (-1, 1):
        p.append(cylinder("Arm", "gold", (sx * 0.24, -0.08, 1.35), (-sx * 0.05, -0.12, 1.18), 0.045, segments=10))
    p.append(tube("Crook", "gold", [(0.1, -0.15, 0.95), (-0.04, -0.15, 1.25), (-0.1, -0.15, 1.42), (-0.03, -0.15, 1.45)], 0.015))
    p.append(cylinder("Flail", "gold", (-0.1, -0.15, 0.98), (0.08, -0.15, 1.3), 0.012, segments=6))
    for k in range(3):
        p.append(cylinder("FlailCord", "lapis", (0.08, -0.15, 1.3), (0.18 + k * 0.03, -0.15, 1.18 - k * 0.02), 0.01, segments=5))
    # Wings of Isis folded across the legs, then bands of inscription.
    for sx in (-1, 1):
        for k in range(3):
            p.append(box("Wing", "lapis" if k % 2 else "gold", (sx * 0.14, -0.1, 0.85 - k * 0.07), (0.25, 0.04, 0.05), (0, sx * 0.25, 0)))
    for k in range(4):
        p.append(box("Band", "lapis", (0, -0.1, 0.55 - k * 0.13), (0.05, 0.03, 0.1)))
    lid = join("SarcLid", p)
    return lid


def jar(name, mat, location, scale=1.0, band="lapis", tipped=False):
    profile = [(0, 0), (0.1, 0), (0.17, 0.1), (0.2, 0.3), (0.16, 0.48), (0.08, 0.56), (0.09, 0.62), (0.075, 0.62), (0.06, 0.57), (0, 0.55)]
    parts = [lathe(name, mat, [(r * scale, z * scale) for r, z in profile], 24)]
    parts.append(torus(name + "Band", band, (0, 0, 0.32 * scale), 0.2 * scale, 0.012 * scale, segments=24))
    obj = join(name, parts)
    obj.location = location
    if tipped:
        obj.rotation_euler = (math.radians(88), 0, math.radians(40))
        obj.location = (location[0], location[1], location[2] + 0.2 * scale)
    return obj


def build_intro_treasure():
    parts = []
    coins = bmesh.new()
    gems = [bmesh.new(), bmesh.new(), bmesh.new()]
    # The guardian, painted wall and pilasters are shared with the game.
    # Rebuilding another film shot cannot change the arrangement here.
    random.seed(193603)
    gem_mats = ["sapphire", "faience", "carnelian"]
    # The great central heap and smaller drifts of coin.
    parts.append(heap(coins, gems, (0.1, 0.5), 1.5, 0.65, 3300, 70, squash=(1.0, 0.8)))
    parts.append(heap(coins, gems, (-1.5, -0.6), 0.8, 0.3, 730, 18))
    parts.append(heap(coins, gems, (2.2, -0.4), 0.7, 0.25, 530, 13))
    parts.append(heap(coins, gems, (0.6, -1.2), 0.6, 0.12, 180, 6))
    # Loose coins scattered across the floor.
    for k in range(220):
        a, r = random.uniform(0, 2 * math.pi), random.uniform(0.5, 3.0)
        n = Vector((random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), 1)).normalized()
        bm_disc(coins, (r * math.cos(a) * 1.0, r * math.sin(a) * 0.6 - 0.2, 0.003), n, random.uniform(0.016, 0.024), 0.004)
    # Chests.
    parts += chest((-2.0, 0.9), math.radians(15), coins, gems)
    parts += chest((1.2, -0.35), math.radians(-25), coins, gems, open_angle=-95)
    # Statues.
    bird = falcon()
    bird.location = (-0.6, 1.75, 0)
    bird.rotation_euler = (0, 0, math.radians(18))
    parts.append(bird)
    lid = sarcophagus_lid()
    lid.rotation_euler = (math.radians(-15), 0, 0)
    lid.location = (-2.75, 1.62, 0.0)
    parts.append(lid)
    # Jars: gold, alabaster and clay, one tipped over.
    parts.append(jar("JarGold", "gold", (-1.0, 1.95, 0), 1.0))
    parts.append(jar("JarAlabaster", "ivory", (0.7, 2.0, 0), 1.2, band="gold"))
    parts.append(jar("JarClay", "clay", (2.9, 0.4, 0), 0.9, band="black"))
    parts.append(jar("JarGold2", "gold", (-2.9, 0.0, 0), 0.8))
    parts.append(jar("JarTipped", "clay", (-0.9, -0.9, 0), 0.8, band="gold", tipped=True))
    # Gold goblets, an ankh, a collar and strings of beads.
    for (x, y) in ((-0.4, -0.5), (2.6, -0.9), (-2.4, -0.9)):
        parts.append(lathe("Goblet", "gold", [(0, 0), (0.06, 0), (0.02, 0.02), (0.015, 0.1), (0.07, 0.17), (0.065, 0.18), (0, 0.12)], 18, (x, y, 0)))
    parts.append(torus("AnkhLoop", "gold", (2.7, 1.9, 0.75), 0.1, 0.025, rotation=(80, 0, 0), scale=(0.75, 1.15, 1), segments=20))
    parts.append(box("AnkhBar", "gold", (2.7, 1.92, 0.58), (0.3, 0.05, 0.05), (math.radians(-10), 0, 0)))
    parts.append(box("AnkhStem", "gold", (2.7, 1.95, 0.3), (0.06, 0.05, 0.55), (math.radians(-10), 0, 0)))
    parts.append(torus("BroadCollar", "lapis", (-1.2, -1.3, 0.02), 0.16, 0.035, scale=(1, 1, 0.3), segments=24))
    parts.append(torus("BroadCollarGold", "gold", (-1.2, -1.3, 0.025), 0.21, 0.02, scale=(1, 1, 0.3), segments=24))
    for k in range(4):
        parts.append(torus("Beads%d" % k, "gold" if k % 2 else "amber", (random.uniform(-2.5, 2.5), random.uniform(-1.4, -0.6), 0.01),
                           random.uniform(0.1, 0.18), 0.01, scale=(1, 0.6, 1), segments=20))
    # Large loose jewels on the floor.
    for k in range(30):
        bm_gem(gems[k % 3], (random.uniform(-2.8, 2.8), random.uniform(-1.6, 0.0), 0.02),
               (random.uniform(0.025, 0.05),) * 2 + (0.025,), (0, 0, random.uniform(0, 3)))
    parts.append(bm_object("Coins", "electrum", coins, smooth=False))
    for g, m in zip(gems, gem_mats):
        parts.append(bm_object("Gems_" + m, m, g, smooth=False))
    treasure = join_keep_uv("intro_treasure", parts)
    mesh = treasure.data
    mesh.update()
    if mesh.validate(verbose=True) or any(not math.isfinite(n) for v in mesh.vertices for n in v.co):
        raise ValueError("Invalid geometry in the treasure model")
    world_uv(treasure, .72)
    export_counted("intro_treasure", [treasure])


# ----- Run -----

if __name__ == "__main__":
    import argparse
    from pathlib import Path
    cli = argparse.ArgumentParser()
    cli.add_argument('--stage', type=Path, required=True)
    only = cli.add_mutually_exclusive_group()
    only.add_argument('--treasure', action='store_true')
    only.add_argument('--pyramid', action='store_true')
    only.add_argument('--dunes', action='store_true')
    only.add_argument('--camp', action='store_true')
    args = cli.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    stage = args.stage.resolve()
    if not bpy.app.background or any(p.name.lower() == "assets" for p in (stage, *stage.parents)):
        raise ValueError("Run in background and stage outside the Unity Assets tree.")
    stage.mkdir(parents=True, exist_ok=False)
    OUT = build_models.OUT = str(stage)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    shots = ((build_intro_dunes,) if args.dunes else (build_intro_pyramid,) if args.pyramid
             else (build_intro_camp,) if args.camp else (build_intro_treasure,) if args.treasure else
             (build_intro_pyramid, build_intro_dunes, build_intro_camp, build_intro_treasure))
    for build in shots:
        build()
    print("Intro models exported to", OUT)
