# build_weapons.py
# Version 2.7: more detailed, more real-looking weapons. Rebuilds every weapon
# model with finer shapes (bevelled edges, leather grip wraps, cord lashings,
# rivets, a raised spine on the khopesh, a proper walnut stock on the shotgun)
# and with textured materials: scratched metal, wood grain, leather and cord
# (textures from ArtSource/make_weapon_textures.py; the game matches the
# material names, w_steel, w_walnut and so on, in Art.Named()).
#
# Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_weapons.py
#
# Exports to Assets/Resources/Models: khopesh, weapon_spear, weapon_axe,
# weapon_bow, weapon_arrow, weapon_flask, weapon_shield, weapon_pistol and the
# new weapon_shotgun. Each keeps the grip point and direction of the model it
# replaces, so the game holds them exactly as before:
#   khopesh, spear, axe   grip at the origin, pointing up Blender +Z
#   bow                   grip at the origin, limbs along Z, bending to +Y
#   arrow                 origin mid-shaft, pointing Blender -Y
#   flask                 origin at the middle of the body
#   shield                hand bar at the origin, face toward Blender -Y
#   pistol                origin at the grip, barrel toward Blender -Y
#   shotgun               origin under the action, barrels toward Blender -Y
#
# Textures are wrapped by "box projection" in metres, so the grain and the
# scratches are the same size on every weapon, and wood grain runs along
# each part's length.

import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models  # noqa: E402
from build_models import box, cylinder, export, lathe, prism, select_only, sphere, tube  # noqa: E402

# Colours only matter in Blender's own viewport; the game swaps in its textured materials.
build_models.COLOURS.update({
    "w_steel": (0.62, 0.63, 0.66), "w_blued": (0.2, 0.22, 0.26), "w_iron": (0.3, 0.29, 0.28),
    "w_bronze": (0.78, 0.5, 0.27), "w_brass": (0.86, 0.7, 0.38), "w_gold": (1.0, 0.78, 0.36),
    "w_walnut": (0.35, 0.18, 0.1), "w_oldwood": (0.4, 0.28, 0.18), "w_leather": (0.4, 0.25, 0.14),
    "w_cord": (0.6, 0.48, 0.3), "w_linen": (0.85, 0.8, 0.7),
})

# Metres covered by one repeat of each texture.
TILE = {"w_walnut": 0.35, "w_oldwood": 0.5, "w_leather": 0.12, "w_cord": 0.06, "w_linen": 0.12}
METAL_TILE = 0.18

GRAIN = {}   # Part name -> the axis ("x", "y" or "z") its grain or scratches run along.


def grain(obj, axis):
    GRAIN[obj.name] = axis
    return obj


# ----- Extra shape helpers -----

def band(name, mat, centre, radius, thickness, tilt=(0, 0, 0), segments=18, rings=5):
    """A thin ring (a wrap of leather or cord) around a part, tilted a little."""
    bm = bmesh.new()
    verts = []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        row = []
        for j in range(rings):
            b = 2 * math.pi * j / rings
            r = radius + thickness * math.cos(b)
            row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), thickness * 1.6 * math.sin(b))))
        verts.append(row)
    for i in range(segments):
        for j in range(rings):
            bm.faces.new((verts[i][j], verts[(i + 1) % segments][j],
                          verts[(i + 1) % segments][(j + 1) % rings], verts[i][(j + 1) % rings]))
    obj = build_models.mesh_object(name, bm)
    obj.location = centre
    obj.rotation_euler = [math.radians(v) for v in tilt]
    return build_models.finish(obj, mat)


def wrap(prefix, mat, x, y, z0, z1, radius, count, thickness=0.0035, lean=14):
    """Overlapping, slanted turns of a leather or cord wrap up a round grip (along Z)."""
    parts = []
    for i in range(count):
        z = z0 + (z1 - z0) * (i + 0.5) / count
        parts.append(band("%s%d" % (prefix, i), mat, (x, y, z), radius, thickness, (lean, 0, 0)))
    return parts


def bevelled(obj, offset, segments=1):
    """Rounds every edge of a flat-sided part a little, so the edges catch the light."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=offset, segments=segments, affect="EDGES", clamp_overlap=True)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def flat(name, mat, outline, thickness, edge=0.0):
    """An outline drawn in the Y-Z plane, made thick along X, with bevelled edges."""
    obj = prism(name, mat, outline, thickness)
    if edge > 0:
        return bevelled(obj, edge)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def rounded_ring(bm, y, zc, width, height, corner, steps):
    """A rounded rectangle of vertices across Y at height zc (used for the gun stock)."""
    r = min(width, height) * corner / 2
    hx, hz = width / 2 - r, height / 2 - r
    pts = []
    for cx, cz, start in ((hx, hz, 0), (-hx, hz, 90), (-hx, -hz, 180), (hx, -hz, 270)):
        for k in range(steps + 1):
            a = math.radians(start + 90 * k / steps)
            pts.append(bm.verts.new((cx + r * math.cos(a), y, zc + cz + r * math.sin(a))))
    return pts


def loft(name, mat, sections, corner=0.7, steps=4):
    """Joins rounded-rectangle sections (y, centre height, width, height) into one smooth solid."""
    bm = bmesh.new()
    rings = [rounded_ring(bm, y, zc, w, h, corner, steps) for y, zc, w, h in sections]
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    bmesh.ops.triangulate(bm, faces=ngons)
    obj = build_models.mesh_object(name, bm)
    return build_models.finish(obj, mat)


# ----- Texture wrapping and export -----

def box_uv(obj, axis, by_material=None):
    """Wraps the textures by projecting each face from the side it faces most, in metres.
    The grain (the texture's horizontal direction) runs along the given axis, or along
    by_material[material name] for faces of that material."""
    bpy.context.view_layer.update()
    matrix = obj.matrix_world.copy()
    normal_matrix = matrix.inverted_safe().transposed().to_3x3()
    names = [slot.material.name if slot.material else "" for slot in obj.material_slots]
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    layer = bm.loops.layers.uv.verify()
    index = {"x": 0, "y": 1, "z": 2}[axis]
    for face in bm.faces:
        n = normal_matrix @ face.normal
        facing = max(range(3), key=lambda k: abs(n[k]))
        plane = [k for k in range(3) if k != facing]
        name = names[face.material_index] if face.material_index < len(names) else ""
        wanted = {"x": 0, "y": 1, "z": 2}[by_material[name.split(".")[0]]] if by_material and name.split(".")[0] in by_material else index
        u_axis = wanted if wanted in plane else plane[0]
        v_axis = plane[1] if u_axis == plane[0] else plane[0]
        name = names[face.material_index] if face.material_index < len(names) else ""
        scale = 1.0 / TILE.get(name.split(".")[0], METAL_TILE)
        for loop in face.loops:
            p = matrix @ loop.vert.co
            loop[layer].uv = (p[u_axis] * scale, p[v_axis] * scale)
    bm.to_mesh(obj.data)
    bm.free()


def assemble(name, parts, pivot=(0, 0, 0), default_axis="z"):
    """Wraps each part's textures, then merges the parts into one object with its origin at pivot."""
    for part in parts:
        box_uv(part, GRAIN.get(part.name, default_axis))
    select_only(parts)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def ship(filename, obj):
    triangles = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print("  %s: %d triangles" % (filename, triangles))
    export(filename, [obj])


# ----- Bronze-age weapons -----

def build_khopesh():
    # Grip up +Z from 0 to 0.19 at y = -0.012; the sickle blade hooks toward -Y.
    outline = [(0.0, 0.36), (-0.025, 0.46), (-0.07, 0.545), (-0.13, 0.595), (-0.2, 0.61), (-0.26, 0.585),
               (-0.3, 0.53), (-0.27, 0.545), (-0.21, 0.565), (-0.14, 0.555), (-0.085, 0.515), (-0.045, 0.45),
               (-0.025, 0.36)]
    spine = [(0, -0.012, 0.35), (0, -0.026, 0.44), (0, -0.068, 0.522), (0, -0.13, 0.573), (0, -0.2, 0.585), (0, -0.25, 0.567)]
    parts = [grain(flat("Blade", "w_bronze", outline, 0.011, 0.0035), "y"),
             grain(tube("Spine", "w_bronze", spine, 0.0068, [1.0, 1.0, 0.95, 0.85, 0.7, 0.4]), "y"),
             box("Neck", "w_bronze", (0, -0.012, 0.28), (0.017, 0.032, 0.18), 0.003),
             box("CollarTop", "w_gold", (0, -0.012, 0.36), (0.022, 0.038, 0.012), 0.002),
             box("Guard", "w_gold", (0, -0.012, 0.197), (0.052, 0.066, 0.022), 0.004),
             cylinder("Grip", "w_oldwood", (0, -0.012, 0.012), (0, -0.012, 0.19), 0.019, 0.021, segments=14),
             lathe("Pommel", "w_gold", [(0, -0.012), (0.018, -0.01), (0.028, 0.0), (0.03, 0.01), (0.022, 0.018), (0.019, 0.022), (0, 0.022)],
                   16, (0, -0.012, 0))]
    parts += wrap("Wrap", "w_leather", 0, -0.012, 0.03, 0.18, 0.0205, 9)
    for side in (-1, 1):
        for z in (0.235, 0.32):
            parts.append(sphere("Rivet%d%d" % (side, z * 1000), "w_gold", (side * 0.0095, -0.012, z), (0.0045, 0.0045, 0.0045), 10, 5))
    ship("khopesh", assemble("Khopesh", parts))


def build_spear():
    # Grip at the origin: the shaft runs from 0.55 m below the hand to 1.25 m above it.
    blade = lathe("Blade", "w_bronze", [(0, 1.2), (0.02, 1.23), (0.042, 1.3), (0.048, 1.36), (0.043, 1.42), (0.03, 1.48),
                                         (0.016, 1.54), (0.005, 1.58), (0, 1.6)], 16)
    blade.scale = (1, 0.24, 1)
    parts = [cylinder("Shaft", "w_oldwood", (0, 0, -0.55), (0, 0, 1.18), 0.017, 0.015, segments=12),
             blade,
             cylinder("Midrib", "w_bronze", (0, 0, 1.2), (0, 0, 1.57), 0.0085, 0.002, segments=10),
             lathe("Socket", "w_bronze", [(0.016, 1.06), (0.021, 1.07), (0.019, 1.12), (0.017, 1.16), (0.019, 1.18),
                                          (0.014, 1.22), (0, 1.23)], 14),
             lathe("Butt", "w_bronze", [(0, -0.64), (0.008, -0.62), (0.018, -0.57), (0.019, -0.55), (0.016, -0.53), (0, -0.53)], 12),
             cylinder("Sleeve", "w_leather", (0, 0, -0.13), (0, 0, 0.15), 0.0185, segments=12)]
    parts += wrap("Grip", "w_leather", 0, 0, -0.12, 0.14, 0.019, 10)
    parts += wrap("Lash", "w_cord", 0, 0, 0.98, 1.06, 0.0168, 6, 0.0025, lean=0)
    parts += [band("Ring%d" % i, "w_gold", (0, 0, z), 0.0175, 0.003) for i, z in enumerate((0.96, 0.16, -0.15, -0.5))]
    ship("weapon_spear", assemble("Spear", parts))


def build_axe():
    head = flat("Head", "w_bronze", [
        (0.0, 0.62), (-0.05, 0.635), (-0.11, 0.645), (-0.17, 0.625), (-0.205, 0.575), (-0.222, 0.5),
        (-0.215, 0.43), (-0.185, 0.37), (-0.13, 0.335), (-0.07, 0.33), (-0.0, 0.34), (0.0, 0.37),
        (-0.04, 0.385), (-0.065, 0.42), (-0.05, 0.455), (0.0, 0.47), (0.0, 0.5), (-0.05, 0.515),
        (-0.065, 0.55), (-0.04, 0.585), (0.0, 0.595)], 0.013, 0.003)
    head.location = (0, -0.018, 0)
    grain(head, "y")
    parts = [head,
             cylinder("Haft", "w_oldwood", (0, 0, -0.15), (0, 0, 0.66), 0.019, 0.017, segments=12),
             lathe("Knob", "w_oldwood", [(0, -0.19), (0.02, -0.188), (0.027, -0.175), (0.025, -0.155), (0.019, -0.14), (0, -0.14)], 12),
             lathe("Cap", "w_bronze", [(0.017, 0.655), (0.02, 0.665), (0.016, 0.678), (0, 0.684)], 12),
             cylinder("Sleeve", "w_leather", (0, 0, -0.12), (0, 0, 0.13), 0.0198, segments=12)]
    parts += wrap("Grip", "w_leather", 0, 0, -0.11, 0.12, 0.0205, 9)
    # Cord lashings bind the three tangs to the haft.
    for k, z in enumerate((0.355, 0.485, 0.608)):
        parts += wrap("Lash%d_" % k, "w_cord", 0, 0, z - 0.013, z + 0.013, 0.0205, 4, 0.0028, lean=0)
    for side in (-1, 1):
        for z in (0.4, 0.55):
            parts.append(sphere("Rivet%d%d" % (side, z * 100), "w_gold", (side * 0.008, -0.075, z), (0.005, 0.005, 0.005), 10, 5))
    parts.append(band("Band", "w_gold", (0, 0, 0.15), 0.0195, 0.003))
    ship("weapon_axe", assemble("Axe", parts))


def build_bow():
    # Grip at the origin; the limbs bend back toward the archer (+Y), then the tips recurve forward.
    limb = [(0, 0.09, -0.6), (0, 0.13, -0.53), (0, 0.11, -0.4), (0, 0.045, -0.2), (0, 0.0, 0.0),
            (0, 0.045, 0.2), (0, 0.11, 0.4), (0, 0.13, 0.53), (0, 0.09, 0.6)]
    parts = [tube("Limbs", "w_oldwood", limb, 0.016, [0.45, 0.6, 0.8, 1.0, 1.25, 1.0, 0.8, 0.6, 0.45]),
             cylinder("Sleeve", "w_leather", (0, 0.002, -0.075), (0, 0.002, 0.075), 0.0215, segments=14),
             cylinder("String", "w_cord", (0, 0.105, -0.575), (0, 0.105, 0.575), 0.0022, segments=6)]
    parts += wrap("Grip", "w_leather", 0, 0.002, -0.07, 0.07, 0.022, 7)
    for i, z in enumerate((-0.33, 0.33)):
        y = 0.09
        tilt = -18 if z > 0 else 18
        for k in range(4):
            parts.append(band("Bind%d%d" % (i, k), "w_cord", (0, y + (k - 1.5) * 0.004 * (1 if z > 0 else -1), z + (k - 1.5) * 0.012), 0.0165, 0.0024, (tilt, 0, 0)))
    for i, z in enumerate((-0.575, 0.575)):
        s = 1 if z > 0 else -1
        parts.append(lathe("Tip%d" % i, "w_bronze", [(0, -0.02), (0.011, -0.016), (0.012, 0.0), (0.008, 0.016), (0, 0.024)], 12, (0, 0.105, z)))
        parts.append(band("Nock%d" % i, "w_cord", (0, 0.105, z - s * 0.012), 0.0105, 0.0022))
    for part in parts:
        grain(part, "z")
    ship("weapon_bow", assemble("Bow", parts))


def build_arrow():
    # Origin at the middle of the shaft; the arrow points -Y.
    head = lathe("Tip", "w_bronze", [(0, 0.0), (0.004, 0.01), (0.012, 0.035), (0.01, 0.055), (0.004, 0.075), (0, 0.085)], 10, (0, 0, 0))
    head.rotation_euler = (math.radians(90), 0, 0)
    head.location = (0, -0.285, 0)
    head.scale = (1, 1, 0.35)
    parts = [grain(cylinder("Shaft", "reed", (0, 0.34, 0), (0, -0.29, 0), 0.0055, segments=8), "y"),
             grain(head, "y"),
             grain(cylinder("Collar", "w_cord", (0, -0.29, 0), (0, -0.265, 0), 0.0068, segments=8), "y"),
             grain(cylinder("Nock", "w_cord", (0, 0.325, 0), (0, 0.355, 0), 0.0068, segments=8), "y"),
             grain(cylinder("FletchWrap", "w_cord", (0, 0.19, 0), (0, 0.205, 0), 0.0064, segments=8), "y")]
    for i in range(3):
        fin = flat("Fin%d" % i, "w_linen", [(0.32, 0.005), (0.2, 0.005), (0.225, 0.019), (0.27, 0.024), (0.31, 0.022)], 0.0015)
        fin.rotation_euler = (0, math.radians(i * 120), 0)
        parts.append(grain(fin, "y"))
    ship("weapon_arrow", assemble("Arrow", parts, default_axis="y"))


def build_flask():
    # Held around the belly; the grip point is the middle of the body.
    profile = [(0, -0.075), (0.035, -0.075), (0.058, -0.045), (0.064, 0.0), (0.055, 0.04),
               (0.025, 0.07), (0.018, 0.09), (0.024, 0.1), (0.016, 0.104), (0, 0.1)]
    parts = [lathe("Body", "clay", profile, 24),
             band("Neck", "w_cord", (0, 0, 0.078), 0.021, 0.003),
             band("NeckB", "w_cord", (0, 0, 0.071), 0.024, 0.003),
             band("Belt", "w_cord", (0, 0, 0.0), 0.065, 0.0035, segments=28),
             band("Foot", "w_cord", (0, 0, -0.05), 0.054, 0.003, segments=26),
             lathe("Wick", "w_linen", [(0, 0.095), (0.013, 0.095), (0.015, 0.11), (0.009, 0.125), (0, 0.13)], 10),
             tube("Tail", "w_linen", [(0.01, 0, 0.1), (0.03, -0.01, 0.105), (0.045, -0.02, 0.09), (0.05, -0.025, 0.07)], 0.004),
             lathe("Flame", "flame_glow", [(0, 0.12), (0.012, 0.13), (0.009, 0.155), (0, 0.18)], 10)]
    # A cord net: six cords from the neck down over the belly.
    for k in range(6):
        a = math.radians(k * 60 + 15)
        pts = [(math.cos(a) * r, math.sin(a) * r, z) for r, z in ((0.024, 0.07), (0.05, 0.04), (0.066, 0.0), (0.06, -0.04), (0.036, -0.074))]
        parts.append(tube("Cord%d" % k, "w_cord", pts, 0.0022))
    ship("weapon_flask", assemble("Flask", parts))


def shield_outline(half_bottom, half_top, bottom, shoulder, steps=10):
    pts = [(-half_bottom, bottom), (half_bottom, bottom)]
    for i in range(steps + 1):
        a = math.pi * i / steps
        pts.append((half_top * math.cos(a), shoulder + half_top * math.sin(a)))
    return pts


def build_shield():
    # The hand grips a vertical bar at the origin; the shield face is in front (-Y).
    def plate(name, mat, inset, thickness, y):
        obj = flat(name, mat, shield_outline(0.23 - inset, 0.26 - inset, -0.35 + inset, 0.19, 14), thickness, 0.003)
        obj.rotation_euler = (0, 0, math.radians(90))
        obj.location = (0, y, 0)
        return obj

    parts = [grain(plate("Board", "w_oldwood", 0.0, 0.04, -0.06), "z"),
             plate("Hide", "ivory", 0.025, 0.012, -0.084),
             cylinder("Grip", "w_leather", (0, 0, -0.08), (0, 0, 0.08), 0.017, segments=12),
             box("StandoffA", "w_oldwood", (0, -0.02, 0.085), (0.03, 0.04, 0.02), 0.003),
             box("StandoffB", "w_oldwood", (0, -0.02, -0.085), (0.03, 0.04, 0.02), 0.003),
             lathe("Boss", "w_bronze", [(0, -0.115), (0.022, -0.112), (0.036, -0.1), (0.04, -0.09), (0, -0.09)], 20, (0, 0, 0))]
    parts[-1].rotation_euler = (math.radians(90), 0, 0)
    parts[-1].location = (0, 0, 0.12)
    parts += wrap("GripWrap", "w_leather", 0, 0, -0.07, 0.07, 0.018, 7)
    # A bronze rim around the edge, fixed with gold rivets.
    rim = [(-y, -0.083, z) for y, z in shield_outline(0.23, 0.26, -0.35, 0.19, 16)]
    rim.append(rim[0])
    parts.append(tube("Rim", "w_bronze", rim, 0.0075))
    for i, (x, _, z) in enumerate(rim[:-1:2]):
        parts.append(sphere("Rivet%d" % i, "w_gold", (x * 0.93, -0.091, z * 0.93 + 0.004), (0.006, 0.004, 0.006), 10, 5))
    patches = [(-0.1, 0.25, 0.07, 0.05, "black"), (0.11, 0.3, 0.05, 0.06, "clay"), (0.05, 0.02, 0.08, 0.06, "black"),
               (-0.12, -0.08, 0.05, 0.07, "clay"), (0.12, -0.22, 0.06, 0.05, "black"), (-0.06, -0.26, 0.05, 0.04, "black"),
               (0.0, 0.36, 0.04, 0.03, "black"), (-0.15, 0.08, 0.035, 0.05, "black")]
    for i, (x, z, sx, sz, mat) in enumerate(patches):
        parts.append(sphere("Patch%d" % i, mat, (x, -0.0905, z), (sx, 0.004, sz), 12, 6))
    ship("weapon_shield", assemble("Shield", parts))


# ----- Firearms -----

def build_pistol():
    """The revolver from build_creatures.py with the new materials: blued steel, a bright
    steel cylinder pin and latch, brass screws and walnut grips."""
    import build_creatures
    swap = {"iron": "w_blued", "silver": "w_steel", "brass": "w_brass", "wood": "w_walnut"}

    def ship_textured(filename, objects):
        obj = objects[0]
        for slot in obj.material_slots:
            name = slot.material.name.split(".")[0] if slot.material else ""
            if name in swap:
                slot.material = build_models.material(swap[name])
        box_uv(obj, "y", {"w_walnut": "z"})     # Grain runs down the grip.
        ship(filename, obj)

    build_creatures.ship = ship_textured
    build_creatures.build_pistol()


def build_shotgun():
    # Same layout as the old shape in Shapes.cs (Unity x, y, z = Blender x, z, -y):
    # barrels forward along -Y at a height of 6 cm, the action at the origin, stock behind.
    zb, r = 0.062, 0.0165
    parts = []
    for i, x in enumerate((-r, r)):
        parts.append(grain(cylinder("Barrel%d" % i, "w_blued", (x, -0.02, zb), (x, -0.63, zb), r, r * 0.92, segments=20), "y"))
        parts.append(grain(cylinder("Muzzle%d" % i, "w_blued", (x, -0.615, zb), (x, -0.632, zb), r * 1.04, segments=20), "y"))
        parts.append(cylinder("Bore%d" % i, "black", (x, -0.6315, zb), (x, -0.6335, zb), r * 0.68, segments=16))
        parts.append(grain(cylinder("Breech%d" % i, "w_blued", (x, -0.035, zb), (x, -0.06, zb), r * 1.12, segments=20), "y"))
    parts += [grain(box("Rib", "w_blued", (0, -0.33, zb + r + 0.002), (0.008, 0.6, 0.005), 0.0015), "y"),
              grain(box("UnderRib", "w_blued", (0, -0.33, zb - r - 0.0), (0.01, 0.58, 0.008), 0.002), "y"),
              sphere("Bead", "w_brass", (0, -0.62, zb + r + 0.007), (0.003, 0.003, 0.003), 10, 5),
              # The action: silvered steel side plates, a lever on top, the hinge pin in front.
              grain(box("Action", "w_steel", (0, 0.005, 0.045), (0.056, 0.1, 0.064), 0.006), "y"),
              grain(box("Bar", "w_steel", (0, -0.065, 0.032), (0.052, 0.05, 0.038), 0.005), "y"),
              cylinder("Hinge", "w_steel", (-0.027, -0.085, 0.03), (0.027, -0.085, 0.03), 0.007, segments=14),
              grain(box("TopLever", "w_blued", (0.006, 0.065, 0.083), (0.012, 0.05, 0.007), 0.002), "y"),
              grain(box("Safety", "w_steel", (0, 0.04, 0.081), (0.008, 0.016, 0.006), 0.0015), "y"),
              # Trigger and guard.
              build_models.torus("Guard", "w_blued", (0, 0.035, 0.0), 0.024, 0.0028, rotation=(0, 90, 0), segments=24),
              tube("Trigger", "w_blued", [(0, 0.022, 0.016), (0, 0.027, 0.0), (0, 0.036, -0.01)], 0.0032),
              grain(box("GuardTang", "w_blued", (0, 0.07, -0.012), (0.01, 0.04, 0.004), 0.0015), "y")]
    # Walnut fore-end under the barrels.
    parts.append(grain(loft("ForeEnd", "w_walnut", [(-0.09, 0.034, 0.03, 0.02), (-0.1, 0.034, 0.046, 0.032), (-0.25, 0.038, 0.05, 0.036),
                                                     (-0.32, 0.042, 0.044, 0.03), (-0.33, 0.044, 0.03, 0.02)]), "y"))
    # Walnut stock: a slim wrist that drops and widens into the butt.
    parts.append(grain(loft("Stock", "w_walnut", [(0.05, 0.04, 0.046, 0.058), (0.08, 0.028, 0.04, 0.05), (0.13, 0.012, 0.036, 0.046),
                                                   (0.18, 0.0, 0.042, 0.07), (0.26, -0.012, 0.05, 0.1), (0.36, -0.024, 0.054, 0.12),
                                                   (0.425, -0.03, 0.054, 0.126)]), "y"))
    parts.append(loft("ButtPad", "w_leather", [(0.425, -0.03, 0.055, 0.127), (0.44, -0.03, 0.056, 0.128)]))
    # Sling swivels.
    parts.append(build_models.torus("SwivelA", "w_steel", (0, 0.33, -0.09), 0.008, 0.0018, rotation=(0, 90, 0), segments=14))
    parts.append(build_models.torus("SwivelB", "w_steel", (0, -0.28, 0.008), 0.008, 0.0018, rotation=(0, 90, 0), segments=14))
    ship("weapon_shotgun", assemble("Shotgun", parts, default_axis="y"))


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_khopesh, build_spear, build_axe, build_bow, build_arrow, build_flask, build_shield, build_pistol, build_shotgun):
        print("Building", build.__name__)
        build()
    print("Weapons exported")
