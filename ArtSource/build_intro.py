# build_intro.py
# Builds the large set pieces for the intro cinematic and exports each one as
# an FBX file into Assets/Resources/Models. Run it from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_intro.py
#
# Models:
#   intro_pyramid  - a 140 m pyramid with fallen casing, a buried north entrance and sand drifts
#   intro_dunes    - 600 x 600 m desert terrain; flat ground at the pyramid (0, 150) and the camp (0, 0)
#   intro_camp     - Oklahoma Smith's camp: tent, table, map, lamp, tools, campfire and palm trees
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
    "palm_leaf": (0.30, 0.42, 0.16),
    "palm_trunk": (0.42, 0.31, 0.20),
    "tent_canvas": (0.78, 0.71, 0.55),
    "fire_glow": (1.0, 0.45, 0.12),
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
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv = mesh.uv_layers.active.data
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


def casing_missing(side, s, t):
    """True where the smooth casing has fallen away. side 0..3, s -1..1 across a face, t 0..1 up it."""
    if t > 0.9:
        return True                                 # the capstone and top courses are long gone
    angle = side * math.pi / 2
    across = s * pyr_half_width(t * PYR_HEIGHT)
    p = Vector((across * math.cos(angle), across * math.sin(angle), t * PYR_HEIGHT))
    value = noise.noise(p * 0.03) + 0.5 * noise.noise(p * 0.09 + Vector((7, 3, 1))) + 0.2 * noise.noise(p * 0.3)
    threshold = 0.2
    threshold -= 0.9 * smoothstep(0.8, 0.98, abs(s))      # corners weather away first
    threshold -= 0.5 * smoothstep(0.12, 0.0, t)           # lowest course robbed for building stone
    threshold -= 0.35 * smoothstep(0.55, 0.85, t)         # upper courses more broken
    if side == 0 and abs(across) < 16 and 6 < t * PYR_HEIGHT < 30:
        return True                                 # quarried away around the entrance
    return value > threshold


def side_point(side, across, inset, z):
    """World point on pyramid side 0 (-Y, north), 1 (+X), 2 (+Y), 3 (-X)."""
    local = Vector((across, -(pyr_half_width(z) - inset), z))
    return Matrix.Rotation(side * math.pi / 2, 3, "Z") @ local


def build_casing():
    """Smooth limestone casing faces with holes where it fell away, given a little thickness."""
    bm = bmesh.new()
    columns, rows, offset = 60, 40, 0.25
    for side in range(4):
        turn = Matrix.Rotation(side * math.pi / 2, 3, "Z")
        grid = {}

        def vert(i, j):
            if (i, j) not in grid:
                s, t = -1 + 2 * i / columns, j / rows
                w = pyr_half_width(t * PYR_HEIGHT) + offset
                grid[(i, j)] = bm.verts.new(turn @ Vector((s * w, -w, t * PYR_HEIGHT)))
            return grid[(i, j)]

        for j in range(rows):
            for i in range(columns):
                s, t = -1 + 2 * (i + 0.5) / columns, (j + 0.5) / rows
                if not casing_missing(side, s, t):
                    bm.faces.new((vert(i, j), vert(i + 1, j), vert(i + 1, j + 1), vert(i, j + 1)))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.001)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.6)
    return bm_object("Casing", "casing_limestone", bm)


def build_core_courses():
    """Stepped core courses: a core block per course, ringed with loose edge blocks where they show."""
    bm = bmesh.new()
    z = 0.0
    while True:
        h = random.uniform(1.3, 2.0)
        if z + h > PYR_HEIGHT - 6:
            break
        top = pyr_half_width(z + h) - 0.05            # step corners touch the casing plane
        bm_box(bm, (0, 0, z + h / 2), (2 * (top - 1.4), 2 * (top - 1.4), h))
        for side in range(4):
            # Sides 0/2 run the full width; 1/3 fit between them.
            start, end = (-top, top) if side % 2 == 0 else (-top + 1.6, top - 1.6)
            a = start
            while a < end - 0.3:
                length = min(random.uniform(1.8, 3.2), end - a)
                centre = a + length / 2
                a += length
                s = centre / max(top, 0.1)
                t = (z + h / 2) / PYR_HEIGHT
                ds, dt = 1.6 / max(top, 1.0), 1.6 / PYR_HEIGHT
                visible = any(casing_missing(side, max(-1, min(1, s + u * ds)), t + v * dt)
                              for u in (-1, 0, 1) for v in (-1, 0, 1))
                if not visible or random.random() < 0.03:
                    continue                          # hidden by casing, or a missing block
                inset = random.uniform(0.0, 0.35)
                centre_pt = side_point(side, centre, inset + 0.8, z + h / 2)
                size = (length - 0.05, 1.6, h - 0.04)
                bm_box(bm, centre_pt, size, (0, 0, side * math.pi / 2 + random.uniform(-0.01, 0.01)))
        z += h
    # A small ragged platform where the top courses have gone.
    top = pyr_half_width(z)
    bm_box(bm, (0, 0, z + 0.6), (2 * top - 1, 2 * top - 1, 1.2))
    for k in range(6):
        bm_box(bm, (random.uniform(-2, 2), random.uniform(-2, 2), z + 1.6), (random.uniform(1, 2.2), random.uniform(1, 2), 1.0),
               (0, 0, random.uniform(0, 1)))
    return bm_object("Core", "sandstone", bm)


def drift_height(x, y):
    """Height of the sand piled against the pyramid (and the ramp burying the entrance)."""
    d = max(abs(x), abs(y)) - PYR_HALF
    p = Vector((x * 0.04, y * 0.04, 0.5))
    amount = 4.0 + 2.5 * noise.noise(p)
    ring = amount * math.exp(-max(d, 0.0) / 11.0) - 0.4
    # The great drift on the north face, rising to just above the door sill.
    along = max(-58.0 - y, 0.0)
    ramp = (DOOR_Z + 1.0) * math.exp(-(x / 15.0) ** 2) * math.exp(-(along / 24.0) ** 1.6) - 0.4
    h = max(ring, ramp if y < -40 else -1)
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
    parts = [bm_object("Porch", "sandstone", porch)]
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
    plaque = cylinder("CartPlaque", "gold", (cx, cy + 0.05, cz), (cx, cy - 0.15, cz), 1.0, segments=40)
    plaque.scale = (1.25, 2.35, 1)
    parts.append(plaque)
    parts.append(torus("CartRing", "gold", (cx, cy - 0.2, cz), 1.05, 0.14, rotation=(90, 0, 0), scale=(1.25, 2.3, 1), segments=48))
    parts.append(box("CartBar", "gold", (cx, cy - 0.2, cz - 2.65), (2.4, 0.3, 0.28), 0.03))
    # Raised glyphs: sun disc, ankh, water ripples, a bird and a reed leaf.
    gy = cy - 0.2
    parts.append(cylinder("GlyphSun", "gold", (cx, gy + 0.05, cz + 1.5), (cx, gy - 0.08, cz + 1.5), 0.36, segments=24))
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
    """Fallen casing blocks half buried in the drifts around the base."""
    bm = bmesh.new()
    for k in range(70):
        side = random.randrange(4)
        across = random.uniform(-PYR_HALF, PYR_HALF)
        out = random.uniform(1, 14)
        p = Matrix.Rotation(side * math.pi / 2, 3, "Z") @ Vector((across, -(PYR_HALF + out), 0))
        if side == 0 and abs(across) < 20:
            continue                                  # keep the entrance drift clean
        size = (random.uniform(1.2, 2.6), random.uniform(1.0, 1.8), random.uniform(0.8, 1.5))
        z = drift_height(p.x, p.y) - size[2] * 0.35
        bm_box(bm, (p.x, p.y, z), size, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, math.pi)))
    return bm_object("Debris", "casing_limestone", bm)


def build_intro_pyramid():
    parts = [build_casing(), build_core_courses(), build_drifts(), build_casing_debris()] + build_entrance()
    pyramid = join("intro_pyramid", parts)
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
    world_uv(dunes)
    export_counted("intro_dunes", [dunes])


# ----- Camp -----

def tent_panel(bm, side, length, half_width, height, sag=0.05):
    """One sloping canvas side of an A-frame tent, sagging between the poles."""
    nu, nv = 12, 6
    grid = []
    for i in range(nu + 1):
        u = -length / 2 + length * i / nu
        row = []
        for j in range(nv + 1):
            v = j / nv
            x = side * half_width * (1 - v)
            z = height * v
            dip = sag * math.sin(math.pi * i / nu) * math.sin(math.pi * v)
            row.append(bm.verts.new((x - side * dip * 0.85, u, z - dip * 0.5)))
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            quad = (grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])
            bm.faces.new(quad if side < 0 else tuple(reversed(quad)))


def build_tent(origin):
    ox, oy = origin
    length, half_width, height = 3.2, 1.35, 2.1
    bm = bmesh.new()
    tent_panel(bm, -1, length, half_width, height)
    tent_panel(bm, 1, length, half_width, height)
    # Closed back wall and the two front flaps, tied back to show the dark inside.
    back = [bm.verts.new(p) for p in ((-half_width, length / 2, 0), (half_width, length / 2, 0), (0, length / 2, height))]
    bm.faces.new(back)
    for sign in (-1, 1):
        flap = [bm.verts.new(p) for p in ((sign * half_width, -length / 2, 0), (sign * half_width * 1.25, -length / 2 - 0.35, 0.0),
                                          (sign * 0.25, -length / 2 - 0.05, height * 0.85), (0, -length / 2, height))]
        bm.faces.new(flap if sign > 0 else list(reversed(flap)))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.012)
    canvas = bm_object("TentCanvas", "tent_canvas", bm, smooth=True)
    parts = [canvas]
    parts.append(box("TentFloor", "canvas", (0, 0, 0.005), (2.5, 3.1, 0.01)))
    parts.append(box("TentInside", "black", (0, length / 2 - 0.02, 0.6), (1.6, 0.01, 0.9)))
    parts.append(cylinder("RidgePole", "wood", (0, -length / 2 - 0.15, height + 0.02), (0, length / 2 + 0.15, height + 0.02), 0.025, segments=8))
    for y in (-length / 2 - 0.05, length / 2 + 0.05):
        parts.append(cylinder("Pole", "wood", (0, y, 0), (0, y, height + 0.12), 0.025, segments=8))
        dy = -1 if y < 0 else 1
        stake = (0, y + dy * 1.6, 0)
        parts.append(cylinder("GuyRope", "rope", (0, y, height + 0.08), stake, 0.006, segments=5))
        parts.append(cylinder("Stake", "wood", (stake[0], stake[1], -0.05), (stake[0], stake[1] + dy * 0.05, 0.22), 0.018, segments=6))
    for sx in (-1, 1):
        for sy in (-0.9, 0.9):
            edge = (sx * half_width, sy, 0.04)
            peg = (sx * (half_width + 0.35), sy, 0)
            parts.append(cylinder("Peg", "wood", (peg[0], peg[1], -0.03), (peg[0], peg[1], 0.15), 0.015, segments=6))
            parts.append(cylinder("Loop", "rope", edge, (peg[0], peg[1], 0.12), 0.005, segments=5))
    # A bedroll and a rucksack inside the doorway.
    parts.append(cylinder("Bedroll", "olive", (-0.55, -0.6, 0.14), (-0.55, 0.9, 0.14), 0.13, segments=16))
    parts.append(cylinder("BedStrap", "leather", (-0.55, -0.2, 0.14), (-0.55, -0.17, 0.14), 0.135, segments=16))
    parts.append(box("Rucksack", "khaki", (0.6, -0.9, 0.25), (0.4, 0.28, 0.5), 0.05))
    parts.append(box("RuckFlap", "leather", (0.6, -1.05, 0.38), (0.36, 0.03, 0.2), 0.01))
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
    return parts


def build_table(origin):
    ox, oy = origin
    parts = [box("TableTop", "wood", (0, 0, 0.75), (1.3, 0.75, 0.04), 0.01)]
    # Folding X legs at each end.
    for x in (-0.55, 0.55):
        parts.append(cylinder("LegA", "wood", (x, -0.33, 0.0), (x, 0.33, 0.73), 0.02, segments=8))
        parts.append(cylinder("LegB", "wood", (x, 0.33, 0.0), (x, -0.33, 0.73), 0.02, segments=8))
        parts.append(cylinder("Pivot", "iron", (x - 0.03, 0, 0.365), (x + 0.03, 0, 0.365), 0.012, segments=8))
    parts.append(cylinder("Brace", "wood", (-0.55, 0, 0.365), (0.55, 0, 0.365), 0.015, segments=8))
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
    chair = [box("Seat", "canvas", (0, 0, 0.45), (0.45, 0.42, 0.02)),
             box("Back", "canvas", (0, 0.22, 0.75), (0.45, 0.02, 0.3), (0.15, 0, 0))]
    for x in (-0.22, 0.22):
        chair.append(cylinder("ChairLegA", "wood", (x, -0.22, 0), (x, 0.22, 0.45), 0.015, segments=6))
        chair.append(cylinder("ChairLegB", "wood", (x, 0.22, 0), (x, -0.2, 0.45), 0.015, segments=6))
        chair.append(cylinder("ChairPost", "wood", (x, 0.18, 0.45), (x, 0.25, 0.92), 0.015, segments=6))
    # Turn the chair to face the table and set it in front of it.
    bpy.context.view_layer.update()
    for obj in chair:
        obj.matrix_world = Matrix.Translation((0.1, -0.75, 0)) @ Matrix.Rotation(math.pi, 4, "Z") @ obj.matrix_world
    parts += chair
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
    return parts


def build_crates(origin):
    ox, oy = origin
    parts = []
    for (x, y, z, w, d, h, turn) in ((0, 0, 0, 0.85, 0.6, 0.6, 0.1), (0.05, 0.02, 0.6, 0.6, 0.45, 0.42, -0.25)):
        crate = bmesh.new()
        bm_box(crate, (0, 0, h / 2), (w - 0.04, d - 0.04, h - 0.02))
        # Slats and corner battens standing proud of the box.
        for k in range(3):
            zz = h * (0.18 + 0.32 * k)
            bm_box(crate, (0, 0, zz), (w, d, h * 0.22))
        for sx in (-1, 1):
            for sy in (-1, 1):
                bm_box(crate, (sx * (w / 2 - 0.03), sy * (d / 2 - 0.03), h / 2), (0.07, 0.07, h))
        obj = bm_object("Crate", "wood", crate)
        obj.location = (x, y, z)
        obj.rotation_euler = (0, 0, turn)
        parts.append(obj)
    parts.append(box("Stencil", "black", (0.0, -0.31, 0.3), (0.3, 0.005, 0.08), (0, 0, 0.1)))
    # Shovel leaning against the crate.
    top, foot = Vector((0.55, -0.1, 0.95)), Vector((0.95, -0.45, 0.02))
    parts.append(cylinder("ShovelShaft", "wood", foot + (top - foot) * 0.3, top, 0.018, segments=8))
    parts.append(torus("ShovelGrip", "wood", top + (top - foot).normalized() * 0.08, 0.06, 0.012, rotation=(60, 0, 45), segments=16))
    blade = lathe("ShovelBlade", "iron", [(0, 0), (0.06, 0.03), (0.12, 0.15), (0.11, 0.3), (0.03, 0.33), (0, 0.33)], 16)
    blade.scale = (1, 0.18, 1)
    blade.rotation_mode = "QUATERNION"
    blade.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(top - foot)
    blade.location = foot
    parts.append(blade)
    # Pickaxe stuck in the ground.
    base, grip = Vector((-0.7, -0.4, 0.0)), Vector((-0.95, -0.7, 0.85))
    head_mid = base + (grip - base) * 0.12 + Vector((0, 0, 0.12))
    parts.append(cylinder("PickShaft", "wood", head_mid, grip, 0.022, segments=8))
    parts.append(tube("PickHead", "iron", [head_mid + Vector((0.3, 0.25, -0.2)), head_mid + Vector((0.15, 0.1, 0.03)),
                                          head_mid, head_mid + Vector((-0.15, -0.1, 0.05)), head_mid + Vector((-0.32, -0.26, -0.08))],
                      0.03, [0.15, 0.8, 1.2, 0.8, 0.3]))
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
    return parts


def build_campfire(origin):
    ox, oy = origin
    stones = bmesh.new()
    for k in range(13):
        a = 2 * math.pi * k / 13 + random.uniform(-0.08, 0.08)
        r = 0.6
        size = (random.uniform(0.11, 0.16), random.uniform(0.09, 0.13), random.uniform(0.07, 0.11))
        bmesh.ops.create_icosphere(stones, subdivisions=2, radius=1.0,
                                   matrix=placement((r * math.cos(a), r * math.sin(a), size[2] * 0.6), (random.uniform(-0.3, 0.3), 0, a), size))
    parts = [bm_object("FireStones", "stone", stones, smooth=True)]
    parts.append(lathe("Ash", "basalt", [(0, 0.06), (0.25, 0.05), (0.45, 0.01), (0.5, 0)], 24))
    # Logs leaning into a low cone, charred at the inner end.
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        outer = Vector((0.55 * math.cos(a), 0.55 * math.sin(a), 0.05))
        inner = Vector((0.06 * math.cos(a), 0.06 * math.sin(a), 0.32))
        mid = outer.lerp(inner, 0.6)
        parts.append(cylinder("Log%d" % k, "wood", outer, mid, 0.045, segments=10))
        parts.append(cylinder("Char%d" % k, "black", mid, inner, 0.042, 0.03, segments=10))
        parts.append(sphere("LogTip%d" % k, "fire_glow", inner.lerp(mid, 0.2), (0.035, 0.035, 0.035), 8, 6))
    embers = bmesh.new()
    for k in range(40):
        a, r = random.uniform(0, 2 * math.pi), random.uniform(0, 0.32)
        bm_gem(embers, (r * math.cos(a), r * math.sin(a), 0.06 - r * 0.08), (random.uniform(0.025, 0.05),) * 2 + (0.02,), (0, 0, a))
    parts.append(bm_object("Embers", "fire_glow", embers))
    # A kettle on a stone at the edge.
    parts.append(lathe("Kettle", "copper", [(0, 0), (0.08, 0), (0.1, 0.06), (0.07, 0.13), (0.03, 0.15), (0, 0.15)], 16, (0.45, -0.45, 0.12)))
    for obj in parts:
        obj.location = Vector(obj.location) + Vector((ox, oy, 0))
    return parts


def palm_frond(bm, base, direction, length, droop):
    """Adds one palm frond: a curving spine with leaflets either side (double-sided)."""
    direction = Vector(direction).normalized()
    side = direction.cross(Vector((0, 0, 1)))
    if side.length < 0.01:
        side = Vector((1, 0, 0))
    side.normalize()
    steps = 12
    for j in range(1, steps):
        t = j / steps
        spine = Vector(base) + direction * length * t + Vector((0, 0, length * (0.35 * t - droop * t * t)))
        ahead = Vector(base) + direction * length * (t + 0.08) + Vector((0, 0, length * (0.35 * (t + 0.08) - droop * (t + 0.08) ** 2)))
        along = (ahead - spine).normalized()
        span = length * 0.32 * math.sin(math.pi * (0.15 + 0.85 * t)) * (1 - 0.4 * t)
        for sgn in (-1, 1):
            tip = spine + side * sgn * span + along * span * 0.5 + Vector((0, 0, -span * 0.45))
            back = spine - along * 0.08
            a, b, c = bm.verts.new(spine), bm.verts.new(back), bm.verts.new(tip)
            w = bm.verts.new(spine.lerp(tip, 0.5) + along * 0.06)
            bm.faces.new((a, w, c, b) if sgn > 0 else (b, c, w, a))
            a2, b2, c2, w2 = (bm.verts.new(v.co) for v in (a, b, c, w))
            bm.faces.new((b2, c2, w2, a2) if sgn > 0 else (a2, w2, c2, b2))
    spine_pts = [Vector(base) + direction * length * t + Vector((0, 0, length * (0.35 * t - droop * t * t))) for t in (0, 0.5, 1)]
    return spine_pts


def build_palm(name, base, lean, height, turn):
    """A palm: a curved trunk of flared segments and a crown of drooping fronds."""
    bx, by = base
    d = Vector((math.cos(turn), math.sin(turn), 0))
    p0 = Vector((bx, by, 0))
    p1 = p0 + d * lean * 0.2 + Vector((0, 0, height * 0.5))
    p2 = p0 + d * lean + Vector((0, 0, height))
    def curve(t):
        return p0 * (1 - t) ** 2 + p1 * 2 * t * (1 - t) + p2 * t * t
    parts = []
    trunk = bmesh.new()
    segments = 22
    for k in range(segments):
        a, b = curve(k / segments), curve((k + 1) / segments)
        r = 0.22 - 0.07 * k / segments
        rot = Vector((0, 0, 1)).rotation_difference(b - a)
        # Each segment is a cone flaring outwards at its top: the stepped bark of a date palm.
        bmesh.ops.create_cone(trunk, cap_ends=True, cap_tris=False, segments=12, radius1=r * 0.92, radius2=r * 1.1,
                              depth=(b - a).length * 1.02, matrix=placement((a + b) / 2, rot))
    root = curve(0)
    bmesh.ops.create_cone(trunk, cap_ends=True, cap_tris=False, segments=12, radius1=0.34, radius2=0.22, depth=0.4,
                          matrix=placement(root + Vector((0, 0, 0.15)), (0, 0, 0)))
    parts.append(bm_object(name + "Trunk", "palm_trunk", trunk, smooth=True))
    top = curve(1)
    parts.append(sphere(name + "Crown", "palm_trunk", top, (0.28, 0.28, 0.35), 12, 8))
    fronds = bmesh.new()
    count = 16
    for k in range(count):
        a = 2 * math.pi * k / count + random.uniform(-0.15, 0.15)
        tilt = random.uniform(-0.1, 0.4)
        direction = Vector((math.cos(a), math.sin(a), tilt))
        palm_frond(fronds, top + Vector((0, 0, 0.15)), direction, random.uniform(2.6, 3.6), random.uniform(0.55, 0.95))
    # A few young fronds pointing up out of the crown.
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.4
        palm_frond(fronds, top + Vector((0, 0, 0.2)), (0.4 * math.cos(a), 0.4 * math.sin(a), 1.4), 2.0, 0.15)
    parts.append(bm_object(name + "Fronds", "palm_leaf", fronds, smooth=True))
    dates = bmesh.new()
    for k in range(18):
        a = random.uniform(0, 2 * math.pi)
        bmesh.ops.create_icosphere(dates, subdivisions=1, radius=0.05,
                                   matrix=placement(top + Vector((0.25 * math.cos(a), 0.25 * math.sin(a), random.uniform(-0.35, -0.1)))))
    parts.append(bm_object(name + "Dates", "amber", dates, smooth=True))
    # Dead fronds hanging down the trunk.
    dead = bmesh.new()
    for k in range(5):
        a = 2 * math.pi * k / 5
        palm_frond(dead, top + Vector((0, 0, -0.1)), (math.cos(a), math.sin(a), -2.5), 1.6, 0.05)
    parts.append(bm_object(name + "DeadFronds", "rope", dead, smooth=True))
    return parts


def build_intro_camp():
    parts = []
    parts += build_tent((-4.0, 3.0))
    parts += build_table((1.6, 0.4))
    parts += build_crates((3.6, 1.6))
    parts += build_campfire((0.0, -3.2))
    parts += build_palm("PalmA", (-8.5, 6.5), 1.8, 10.5, math.radians(-30))
    parts += build_palm("PalmB", (6.5, 7.0), 2.4, 8.5, math.radians(200))
    parts += build_palm("PalmC", (9.0, 1.5), 1.2, 6.5, math.radians(160))
    # Logs to sit on around the fire.
    parts.append(cylinder("SeatLog", "wood", (-1.6, -4.4, 0.18), (-1.0, -5.0, 0.18), 0.18, segments=14))
    parts.append(cylinder("SeatLog2", "wood", (1.3, -4.8, 0.16), (1.9, -4.1, 0.16), 0.16, segments=14))
    # A water barrel by the tent.
    parts.append(lathe("Barrel", "wood", [(0, 0), (0.26, 0), (0.3, 0.4), (0.26, 0.8), (0, 0.8)], 20, (-1.9, 4.6, 0)))
    for z in (0.12, 0.68):
        parts.append(torus("Hoop", "iron", (-1.9, 4.6, z), 0.275, 0.015, segments=24))
    camp = join("intro_camp", parts)
    export_counted("intro_camp", [camp])


# ----- Treasure -----

def heap(bm_coins, bm_gems, centre, radius, height, coins, gems, squash=(1.0, 1.0), base_z=0.0, xf=None):
    """A heap of gold: returns a lumpy dome object and scatters coins and gems over its surface.
    xf (optional matrix) moves the coins and gems the same way the caller will move the dome."""
    xf = xf if xf is not None else Matrix.Identity(4)
    cx, cy = centre
    sx, sy = squash
    bm = bmesh.new()
    rings, segs = 10, 32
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
            lump = 0.06 * height * noise.noise(Vector((x * 4, y * 4, base_z))) * (1 - r)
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
            z = base_z + (surface(min(r, 1.0)) if r < 1 else 0.0)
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


def seated_pharaoh():
    """A gold seated pharaoh on a throne, hands on knees, built at life size then scaled up 1.5x."""
    p = []
    p.append(box("Plinth", "gold", (0, 0.05, 0.06), (0.9, 1.15, 0.12), 0.02))
    p.append(box("Throne", "gold", (0, 0.2, 0.36), (0.72, 0.7, 0.5), 0.02))
    p.append(box("ThroneBack", "gold", (0, 0.52, 0.75), (0.72, 0.1, 0.9), 0.02))
    p.append(box("ThronePanel", "lapis", (-0.365, 0.2, 0.36), (0.01, 0.55, 0.36)))
    p.append(box("ThronePanelR", "lapis", (0.365, 0.2, 0.36), (0.01, 0.55, 0.36)))
    for sx in (-0.12, 0.12):
        p.append(box("Foot", "gold", (sx, -0.34, 0.15), (0.1, 0.24, 0.06), 0.02))
        p.append(cylinder("Shin", "gold", (sx, -0.3, 0.17), (sx, -0.27, 0.6), 0.06, 0.07, segments=14))
        p.append(cylinder("Thigh", "gold", (sx, -0.3, 0.62), (sx, 0.12, 0.64), 0.085, segments=14))
        p.append(sphere("Knee", "gold", (sx, -0.3, 0.61), (0.075, 0.075, 0.07), 12, 8))
    p.append(box("Kilt", "gold", (0, -0.05, 0.64), (0.36, 0.55, 0.12), 0.03))
    p.append(box("KiltApron", "lapis", (0, -0.33, 0.5), (0.14, 0.02, 0.22)))
    torso = lathe("Torso", "gold", [(0, 0.66), (0.15, 0.68), (0.14, 0.82), (0.17, 1.0), (0.2, 1.08), (0.12, 1.14), (0, 1.15)], 20, (0, 0.1, 0))
    torso.scale = (1, 0.65, 1)
    torso.location = (0, 0.1, 0)
    p.append(torso)
    p.append(torus("Collar", "lapis", (0, 0.08, 1.07), 0.13, 0.03, scale=(1.25, 0.9, 0.5), segments=24))
    for sx in (-1, 1):
        shoulder = Vector((sx * 0.21, 0.1, 1.06))
        elbow = Vector((sx * 0.21, 0.08, 0.76))
        hand = Vector((sx * 0.13, -0.24, 0.7))
        p.append(cylinder("UpperArm", "gold", shoulder, elbow, 0.05, 0.045, segments=12))
        p.append(cylinder("Forearm", "gold", elbow, hand, 0.042, 0.035, segments=12))
        p.append(sphere("Hand", "gold", hand + Vector((0, -0.03, 0)), (0.04, 0.07, 0.03), 10, 6))
    p.append(cylinder("Neck", "gold", (0, 0.1, 1.1), (0, 0.1, 1.2), 0.05, segments=12))
    p.append(sphere("Head", "gold", (0, 0.08, 1.27), (0.09, 0.1, 0.11), 16, 10))
    p.append(sphere("Nose", "gold", (0, -0.02, 1.26), (0.015, 0.025, 0.025), 8, 6))
    for sx in (-0.035, 0.035):
        p.append(sphere("Eye", "black", (sx, -0.005, 1.29), (0.016, 0.01, 0.008), 8, 6))
    # Nemes headdress: a flared hood with striped lappets falling in front of the shoulders.
    nemes = lathe("Nemes", "gold", [(0.0, 1.4), (0.07, 1.39), (0.11, 1.35), (0.12, 1.25), (0.16, 1.12), (0.0, 1.1)], 20, (0, 0.13, 0))
    nemes.scale = (1.1, 0.9, 1)
    nemes.location = (0, 0.13, 0)
    p.append(nemes)
    for sx in (-1, 1):
        for k in range(5):
            mat = "lapis" if k % 2 else "gold"
            p.append(box("Lappet", mat, (sx * 0.12, 0.02, 1.2 - k * 0.045), (0.07, 0.05, 0.045)))
        for k in range(4):
            p.append(box("Stripe", "lapis", (sx * 0.12, 0.13, 1.33 - k * 0.06), (0.04, 0.2, 0.012), (0, sx * 0.3, 0)))
    p.append(cylinder("Beard", "gold", (0, -0.005, 1.17), (0, 0.005, 1.06), 0.022, 0.018, segments=8))
    p.append(tube("Uraeus", "gold", [(0, 0.0, 1.36), (0, -0.04, 1.38), (0, -0.03, 1.43)], 0.012))
    statue = join("Pharaoh", p)
    statue.scale = (1.5, 1.5, 1.5)
    select_only([statue])
    bpy.ops.object.transform_apply(scale=True)
    return statue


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
    gem_mats = ["sapphire", "jade", "amber"]
    # Back wall with a painted frieze: the lid leans on it.
    parts.append(box("Wall", "sandstone", (0, 2.45, 2.0), (6.6, 0.5, 4.0), 0.02))
    parts.append(box("Frieze", "lapis", (0, 2.19, 3.4), (6.4, 0.04, 0.25)))
    parts.append(box("FriezeGold", "gold", (0, 2.18, 3.25), (6.4, 0.04, 0.05)))
    for k in range(16):
        parts.append(box("Glyph", "gold" if k % 3 else "lapis", (-2.8 + k * 0.38, 2.19, 2.9), (0.12, 0.03, 0.3 + 0.1 * (k % 2))))
    parts.append(box("Skirting", "gold", (0, 2.19, 0.06), (6.4, 0.04, 0.12)))
    # The great central heap and smaller drifts of coin.
    parts.append(heap(coins, gems, (0.1, 0.5), 1.5, 0.65, 1400, 40, squash=(1.0, 0.8)))
    parts.append(heap(coins, gems, (-1.5, -0.6), 0.8, 0.3, 380, 12))
    parts.append(heap(coins, gems, (2.2, -0.4), 0.7, 0.25, 300, 10))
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
    pharaoh = seated_pharaoh()
    pharaoh.location = (2.0, 1.25, 0)
    pharaoh.rotation_euler = (0, 0, math.radians(-12))
    parts.append(pharaoh)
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
    parts.append(bm_object("Coins", "gold", coins, smooth=False))
    for g, m in zip(gems, gem_mats):
        parts.append(bm_object("Gems_" + m, m, g, smooth=False))
    treasure = join("intro_treasure", parts)
    export_counted("intro_treasure", [treasure])


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_intro_pyramid, build_intro_dunes, build_intro_camp, build_intro_treasure):
        build()
    print("Intro models exported to", OUT)
