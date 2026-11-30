# build_models.py
# Builds the game's 3D models in Blender and exports each one as an FBX file
# into Assets/Resources/Models. Run it from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_models.py
#
# Conventions: Blender Z is up, models face Blender -Y (the "front" view),
# one Blender unit is one metre. Material names (gold, bandage, ...) are
# matched in Unity by Art.Named(), which swaps in the game's URP materials.
# Mummy limbs are separate objects whose origins sit at the joints, so the
# game can swing them for walking and striking.

import math
import os
import random

import bmesh
import bpy
from mathutils import Vector

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "Resources", "Models")
random.seed(4)

COLOURS = {
    "sandstone": (0.78, 0.63, 0.42), "stone": (0.45, 0.40, 0.34), "basalt": (0.07, 0.07, 0.08),
    "gold": (0.95, 0.72, 0.25), "bronze": (0.62, 0.38, 0.18), "wood": (0.36, 0.22, 0.12),
    "rope": (0.58, 0.45, 0.26), "ivory": (0.93, 0.89, 0.80), "white": (0.92, 0.92, 0.90),
    "black": (0.03, 0.03, 0.03), "grain": (0.72, 0.60, 0.33), "clay": (0.62, 0.36, 0.22),
    "lapis": (0.10, 0.22, 0.60), "bandage": (0.74, 0.68, 0.55), "bandage_dark": (0.55, 0.50, 0.40),
    "eye_glow": (0.4, 1.0, 0.5), "flame_glow": (1.0, 0.6, 0.2), "ember_glow": (1.0, 0.4, 0.1),
    "sun_glow": (1.0, 0.75, 0.3), "iron": (0.18, 0.17, 0.16), "silver": (0.85, 0.86, 0.9),
    "sapphire": (0.08, 0.2, 0.85), "obsidian": (0.04, 0.03, 0.05), "jade": (0.15, 0.55, 0.32),
    "amber": (0.9, 0.5, 0.1), "pearl": (0.95, 0.93, 0.9), "crystal": (0.7, 0.9, 1.0),
    "papyrus": (0.86, 0.76, 0.52), "copper": (0.8, 0.42, 0.25), "brass": (0.82, 0.65, 0.3),
    "velvet": (0.35, 0.05, 0.08), "reed": (0.55, 0.6, 0.3), "teal_glow": (0.3, 0.9, 1.0),
    "linen_cloth": (0.85, 0.8, 0.68), "bronze_bright": (0.9, 0.7, 0.4),
}


# ----- Basic helpers -----

def material(name):
    found = bpy.data.materials.get(name)
    if found:
        return found
    made = bpy.data.materials.new(name)
    r, g, b = COLOURS[name]
    made.diffuse_color = (r, g, b, 1.0)
    return made


def finish(obj, mat_name, smooth=True):
    """Gives an object its material and smooth shading, and returns it."""
    obj.data.materials.clear()
    obj.data.materials.append(material(mat_name))
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True
        # Keep sharp creases (cylinder caps, rims) from bending the lighting across a whole surface.
        obj.data.set_sharp_from_angle(angle=math.radians(50))
    return obj


def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def mesh_object(name, bm):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link(bpy.data.objects.new(name, mesh))


def sphere(name, mat, location, scale, segments=24, rings=12):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0, calc_uvs=True)
    obj = mesh_object(name, bm)
    obj.location = location
    obj.scale = scale
    return finish(obj, mat)


def cylinder(name, mat, start, end, radius, end_radius=None, segments=16, smooth=True):
    """A (possibly tapered) cylinder running from point start to point end."""
    start, end = Vector(start), Vector(end)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                          radius1=radius, radius2=end_radius if end_radius is not None else radius,
                          depth=(end - start).length, calc_uvs=True)
    obj = mesh_object(name, bm)
    obj.location = (start + end) / 2
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((end - start).normalized())
    return finish(obj, mat, smooth)


def box(name, mat, location, size, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, calc_uvs=True)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel / max(size), segments=2, affect="EDGES")
    obj = mesh_object(name, bm)
    obj.location = location
    obj.scale = size
    return finish(obj, mat, smooth=False)


def torus(name, mat, location, major, minor, rotation=(0, 0, 0), scale=(1, 1, 1), segments=32):
    bm = bmesh.new()
    ring_count = 10
    verts = []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        row = []
        for j in range(ring_count):
            b = 2 * math.pi * j / ring_count
            r = major + minor * math.cos(b)
            row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(b))))
        verts.append(row)
    for i in range(segments):
        for j in range(ring_count):
            a, b = verts[i][j], verts[(i + 1) % segments][j]
            c, d = verts[(i + 1) % segments][(j + 1) % ring_count], verts[i][(j + 1) % ring_count]
            bm.faces.new((a, b, c, d))
    obj = mesh_object(name, bm)
    obj.location = location
    obj.rotation_euler = [math.radians(v) for v in rotation]
    obj.scale = scale
    return finish(obj, mat)


def lathe(name, mat, profile, segments=32, location=(0, 0, 0)):
    """Spins a list of (radius, height) points around the Z axis, like a potter's wheel."""
    bm = bmesh.new()
    rings = []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        rings.append([bm.verts.new((r * math.cos(a), r * math.sin(a), z)) for r, z in profile])
    for i in range(segments):
        for j in range(len(profile) - 1):
            a, b = rings[i][j], rings[(i + 1) % segments][j]
            c, d = rings[(i + 1) % segments][j + 1], rings[i][j + 1]
            if len({a, b, c, d}) == 4:
                bm.faces.new((a, b, c, d))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0001)
    obj = mesh_object(name, bm)
    obj.location = location
    return finish(obj, mat)


def tube(name, mat, points, radius, radii=None):
    """A smooth tube following a list of points (used for necks, beaks, horns, rope)."""
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    curve.use_fill_caps = True
    spline = curve.splines.new("NURBS")
    spline.points.add(len(points) - 1)
    for i, p in enumerate(points):
        spline.points[i].co = (p[0], p[1], p[2], 1.0)
        spline.points[i].radius = radii[i] if radii else 1.0
    spline.order_u = min(4, len(points))
    spline.use_endpoint_u = True
    spline.resolution_u = 8
    obj = link(bpy.data.objects.new(name, curve))
    select_only([obj])
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.view_layer.objects.active
    return finish(obj, mat)


def prism(name, mat, outline, thickness):
    """Extrudes a flat outline drawn in the Y-Z plane along X (used for the sword blade)."""
    bm = bmesh.new()
    front = [bm.verts.new((-thickness / 2, y, z)) for y, z in outline]
    back = [bm.verts.new((thickness / 2, y, z)) for y, z in outline]
    bm.faces.new(front)
    bm.faces.new(list(reversed(back)))
    n = len(outline)
    for i in range(n):
        bm.faces.new((front[i], front[(i + 1) % n], back[(i + 1) % n], back[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return finish(mesh_object(name, bm), mat, smooth=False)


def select_only(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def join(name, objects, pivot=(0, 0, 0)):
    """Merges parts into one object named "name" whose origin is at "pivot"."""
    select_only(objects)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    # Unwrap so tiled textures (sandstone, bandage) wrap sensibly.
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def export(filename, objects):
    os.makedirs(OUT, exist_ok=True)
    select_only(objects)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, filename + ".fbx"), use_selection=True,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, object_types={"MESH", "EMPTY"},
        mesh_smooth_type="FACE", add_leaf_bones=False, use_mesh_modifiers=True)
    for obj in objects:
        bpy.data.objects.remove(obj, do_unlink=True)
    print("Exported", filename)


def wraps(prefix, start, end, radius, count, mat="bandage_dark"):
    """Raised bandage strips around a limb, each tilted a little differently."""
    start, end = Vector(start), Vector(end)
    axis = (end - start).normalized()
    parts = []
    for i in range(count):
        t = (i + 0.5) / count
        centre = start.lerp(end, t)
        ring = torus(prefix + str(i), mat, centre, radius, 0.01, scale=(1, 1, 1), segments=20)
        ring.rotation_mode = "QUATERNION"
        tilt = Vector((random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), 1)).normalized()
        ring.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis) @ Vector((0, 0, 1)).rotation_difference(tilt)
        parts.append(ring)
    return parts


# ----- Models -----

def build_orientation_marker():
    """Tiny test object: a box in front (-Y) and a ball to the right (+X)."""
    front = box("Front", "gold", (0, -1, 0), (0.2, 0.2, 0.2))
    right = sphere("Right", "lapis", (1, 0, 0), (0.1, 0.1, 0.1))
    export("orientation", [front, right])


def build_mummy():
    parts = []
    # Torso and hips, slightly hunched forward.
    torso = lathe("TorsoBody", "bandage", [(0, 0.86), (0.16, 0.88), (0.19, 1.0), (0.18, 1.2), (0.23, 1.45),
                                           (0.22, 1.58), (0.12, 1.66), (0.05, 1.7), (0, 1.7)], 28)
    torso.scale = (1, 0.72, 1)
    torso_parts = [torso] + wraps("TW", (0, 0, 0.95), (0, 0, 1.55), 0.19, 5)
    for ring in torso_parts[1:]:
        ring.scale = (1, 0.75, 1)
    torso_parts.append(cylinder("Neck", "bandage", (0, 0.01, 1.62), (0, 0.02, 1.76), 0.07))
    parts.append(join("Torso", torso_parts, (0, 0, 1.0)))

    head = [sphere("Skull", "bandage", (0, 0.0, 1.88), (0.14, 0.15, 0.17), 24, 14),
            sphere("Socket L", "black", (-0.055, -0.118, 1.9), (0.035, 0.02, 0.025)),
            sphere("Socket R", "black", (0.055, -0.118, 1.9), (0.035, 0.02, 0.025)),
            sphere("Eye L", "eye_glow", (-0.055, -0.136, 1.9), (0.018, 0.01, 0.014)),
            sphere("Eye R", "eye_glow", (0.055, -0.136, 1.9), (0.018, 0.01, 0.014))]
    head += wraps("HW", (0, 0, 1.8), (0, 0, 1.98), 0.14, 3)
    parts.append(join("Head", head, (0, 0, 1.72)))

    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.31 * x, 0, 1.53)
        hand = (0.3 * x, -0.62, 1.47)
        arm = [cylinder("Upper" + side, "bandage", shoulder, (0.3 * x, -0.3, 1.5), 0.075, 0.065),
               cylinder("Fore" + side, "bandage", (0.3 * x, -0.3, 1.5), hand, 0.065, 0.05),
               sphere("Hand" + side, "bandage", hand, (0.05, 0.07, 0.04)),
               sphere("Shoulder" + side, "bandage", shoulder, (0.09, 0.09, 0.09))]
        arm += wraps("AW" + side, shoulder, hand, 0.062, 4)
        # A loose strip of linen hanging from the forearm.
        arm.append(tube("Strip" + side, "bandage", [(0.3 * x, -0.42, 1.45), (0.31 * x, -0.4, 1.32),
                                                    (0.3 * x, -0.36, 1.2), (0.32 * x, -0.33, 1.12)], 0.012))
        parts.append(join("Arm" + side, arm, shoulder))

        hip = (0.12 * x, 0, 0.95)
        leg = [cylinder("Thigh" + side, "bandage", hip, (0.13 * x, 0, 0.5), 0.1, 0.08),
               cylinder("Shin" + side, "bandage", (0.13 * x, 0, 0.5), (0.13 * x, 0, 0.08), 0.08, 0.065),
               sphere("Foot" + side, "bandage", (0.13 * x, -0.06, 0.05), (0.065, 0.12, 0.05))]
        leg += wraps("LW" + side, hip, (0.13 * x, 0, 0.1), 0.082, 5)
        parts.append(join("Leg" + side, leg, hip))
    export("mummy", parts)


def build_khopesh():
    blade = prism("Blade", "bronze", [
        (0.0, 0.36), (-0.025, 0.46), (-0.07, 0.545), (-0.13, 0.595), (-0.2, 0.61), (-0.26, 0.585),
        (-0.3, 0.53), (-0.27, 0.545), (-0.21, 0.565), (-0.14, 0.555), (-0.085, 0.515), (-0.045, 0.45),
        (-0.025, 0.36)], 0.012)
    parts = [blade,
             box("Neck", "bronze", (0, -0.012, 0.28), (0.014, 0.03, 0.18)),
             cylinder("Grip", "wood", (0, -0.012, 0.02), (0, -0.012, 0.19), 0.02, 0.022),
             box("Guard", "gold", (0, -0.012, 0.195), (0.05, 0.06, 0.02)),
             sphere("Pommel", "gold", (0, -0.012, 0.015), (0.03, 0.03, 0.022))]
    parts += [torus("Bind" + str(i), "rope", (0, -0.012, 0.05 + i * 0.035), 0.022, 0.006) for i in range(4)]
    export("khopesh", [join("Khopesh", parts)])


def build_lamp():
    body = lathe("Body", "bronze", [(0, 0.0), (0.04, 0.0), (0.07, 0.02), (0.085, 0.045), (0.07, 0.07),
                                     (0.035, 0.08), (0.02, 0.075), (0, 0.072)], 28)
    spout = cylinder("Spout", "bronze", (0, -0.05, 0.05), (0, -0.13, 0.065), 0.026, 0.018)
    handle = torus("Handle", "bronze", (0, 0.085, 0.06), 0.035, 0.008, rotation=(0, 90, 0))
    foot = cylinder("Foot", "bronze", (0, 0, -0.01), (0, 0, 0.01), 0.05)
    flame = lathe("Flame", "flame_glow", [(0, 0), (0.016, 0.01), (0.012, 0.035), (0, 0.07)], 12, (0, -0.135, 0.07))
    export("lamp", [join("Lamp", [body, spout, handle, foot, flame])])


def build_ankh():
    parts = [box("Stem", "gold", (0, 0, 0.17), (0.06, 0.04, 0.34), 0.008),
             box("Arms", "gold", (0, 0, 0.35), (0.28, 0.04, 0.055), 0.008),
             torus("Loop", "gold", (0, 0, 0.46), 0.075, 0.022, rotation=(90, 0, 0), scale=(1, 1.35, 1))]
    export("ankh", [join("Ankh", parts)])


def build_scarab():
    parts = [sphere("WingL", "gold", (-0.033, 0.03, 0.055), (0.06, 0.11, 0.055)),
             sphere("WingR", "gold", (0.033, 0.03, 0.055), (0.06, 0.11, 0.055)),
             sphere("Thorax", "gold", (0, -0.085, 0.05), (0.075, 0.05, 0.045)),
             sphere("Head", "gold", (0, -0.14, 0.035), (0.05, 0.035, 0.025)),
             box("Base", "lapis", (0, 0, 0.008), (0.16, 0.26, 0.016), 0.004)]
    for i, y in enumerate((-0.09, -0.02, 0.06)):
        for x in (-1, 1):
            parts.append(tube("Leg%d%d" % (i, x), "gold", [(0.05 * x, y, 0.04), (0.09 * x, y - 0.01, 0.03), (0.11 * x, y + 0.01, 0.016)], 0.007))
    export("scarab", [join("Scarab", parts)])


def ibis_parts(prefix, body_mat, dark_mat, size):
    """A sacred ibis: pale body, dark head, long curved beak, thin legs. Faces -Y."""
    s = size
    parts = [sphere(prefix + "Body", body_mat, (0, 0.02 * s, 0.55 * s), (0.13 * s, 0.24 * s, 0.13 * s)),
             sphere(prefix + "Tail", dark_mat, (0, 0.24 * s, 0.52 * s), (0.08 * s, 0.1 * s, 0.05 * s)),
             tube(prefix + "Neck", dark_mat, [(0, -0.15 * s, 0.6 * s), (0, -0.2 * s, 0.75 * s), (0, -0.18 * s, 0.88 * s), (0, -0.2 * s, 0.95 * s)], 0.035 * s),
             sphere(prefix + "Head", dark_mat, (0, -0.22 * s, 0.97 * s), (0.045 * s, 0.06 * s, 0.045 * s)),
             tube(prefix + "Beak", dark_mat, [(0, -0.26 * s, 0.97 * s), (0, -0.36 * s, 0.93 * s), (0, -0.43 * s, 0.85 * s), (0, -0.45 * s, 0.76 * s)],
                  0.016 * s, [1.0, 0.8, 0.55, 0.3])]
    for x in (-1, 1):
        parts.append(cylinder(prefix + "Leg%d" % x, dark_mat, (0.04 * x * s, 0.03 * s, 0.45 * s), (0.04 * x * s, 0.02 * s, 0.0), 0.012 * s))
        parts.append(box(prefix + "Toes%d" % x, dark_mat, (0.04 * x * s, -0.02 * s, 0.005 * s), (0.03 * s, 0.1 * s, 0.01 * s)))
    return parts


def build_ibis_relic():
    parts = ibis_parts("R", "ivory", "gold", 0.36)
    parts.append(box("Base", "gold", (0, -0.03, -0.012), (0.12, 0.26, 0.024), 0.004))
    export("ibis_relic", [join("IbisRelic", parts)])


def build_living_ibis():
    export("ibis", [join("Ibis", ibis_parts("L", "white", "black", 1.0))])


def build_sun_disk():
    parts = [cylinder("Disk", "sun_glow", (0, -0.01, 0.26), (0, 0.01, 0.26), 0.15, segments=40),
             torus("Rim", "gold", (0, 0, 0.26), 0.15, 0.012, rotation=(90, 0, 0), segments=40),
             tube("HornL", "gold", [(-0.03, 0.02, 0.1), (-0.17, 0.02, 0.16), (-0.2, 0.02, 0.32), (-0.13, 0.02, 0.44)], 0.012, [1, 1, 0.8, 0.4]),
             tube("HornR", "gold", [(0.03, 0.02, 0.1), (0.17, 0.02, 0.16), (0.2, 0.02, 0.32), (0.13, 0.02, 0.44)], 0.012, [1, 1, 0.8, 0.4]),
             cylinder("Post", "gold", (0, 0.02, 0.03), (0, 0.02, 0.11), 0.02),
             box("Base", "lapis", (0, 0.02, 0.015), (0.18, 0.1, 0.03), 0.005)]
    export("sun_disk", [join("SunDisk", parts)])


def build_bottle():
    jug = lathe("Jug", "clay", [(0, 0), (0.05, 0), (0.08, 0.04), (0.09, 0.11), (0.075, 0.18), (0.04, 0.23),
                                 (0.03, 0.27), (0.04, 0.29), (0.035, 0.3), (0.025, 0.295), (0.02, 0.26), (0, 0.25)], 28)
    band = torus("Band", "lapis", (0, 0, 0.12), 0.09, 0.008)
    handle = tube("Handle", "clay", [(0.03, 0, 0.25), (0.08, 0, 0.26), (0.1, 0, 0.2), (0.08, 0, 0.15)], 0.01)
    export("bottle", [join("Bottle", [jug, band, handle])])


def build_grain():
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=1.0, calc_uvs=True)
    for v in bm.verts:
        bulge = 1 + random.uniform(-0.05, 0.05)
        v.co *= bulge
        if v.co.z > 0.5:
            v.co.x *= 0.55
            v.co.y *= 0.55
        if v.co.z < -0.8:
            v.co.z = -0.8
    sack = mesh_object("Sack", bm)
    sack.scale = (0.17, 0.15, 0.17)
    sack.location = (0, 0, 0.135)
    finish(sack, "grain")
    tie = torus("Tie", "rope", (0, 0, 0.24), 0.05, 0.012)
    top = lathe("Top", "grain", [(0, 0.24), (0.06, 0.27), (0.05, 0.3), (0, 0.29)], 12)
    export("grain", [join("Grain", [sack, tie, top])])


def build_rope():
    points, radii = [], []
    turns, steps = 4, 64
    for i in range(steps + 1):
        t = i / steps
        a = t * turns * 2 * math.pi
        r = 0.17 - 0.03 * t
        points.append((r * math.cos(a), r * math.sin(a), 0.02 + t * 0.11))
    coil = tube("Coil", "rope", points, 0.018)
    end = tube("End", "rope", [points[-1], (0.1, -0.05, 0.16), (0.16, -0.15, 0.1), (0.2, -0.22, 0.02)], 0.016)
    export("rope", [join("Rope", [coil, end])])


def build_sarcophagus():
    # Body: a rounded box tapering toward the feet (+Y is the head end).
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0, calc_uvs=True)
    for v in bm.verts:
        foot = v.co.y < 0
        v.co.x *= 0.36 if foot else 0.46
        v.co.y *= 2.1
        v.co.z = (v.co.z + 0.5) * 0.85
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.06, segments=3, affect="EDGES")
    body = finish(mesh_object("Body", bm), "basalt", smooth=False)
    parts = [body,
             sphere("Mask", "gold", (0, 0.82, 0.86), (0.19, 0.17, 0.1)),
             box("NemesL", "lapis", (-0.24, 0.72, 0.82), (0.08, 0.3, 0.06)),
             box("NemesR", "lapis", (0.24, 0.72, 0.82), (0.08, 0.3, 0.06)),
             box("Collar", "gold", (0, 0.45, 0.86), (0.7, 0.2, 0.04)),
             box("Band1", "gold", (0, -0.25, 0.86), (0.62, 0.06, 0.03)),
             box("Band2", "lapis", (0, -0.55, 0.86), (0.58, 0.06, 0.03)),
             cylinder("CrookA", "gold", (-0.18, 0.4, 0.9), (0.15, 0.05, 0.9), 0.025),
             cylinder("CrookB", "gold", (0.18, 0.4, 0.9), (-0.15, 0.05, 0.9), 0.025),
             box("Plinth", "stone", (0, 0, 0.05), (1.05, 2.3, 0.1))]
    export("sarcophagus", [join("Sarcophagus", parts)])


def build_pillar():
    # Fluted papyrus column, 8 m tall. The game scales it to each room's height.
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=False, segments=32, radius1=0.46, radius2=0.42, depth=6.6, calc_uvs=True)
    for v in bm.verts:
        angle = math.atan2(v.co.y, v.co.x)
        flute = 1 - 0.06 * (0.5 + 0.5 * math.cos(angle * 16))
        v.co.x *= flute
        v.co.y *= flute
    shaft = mesh_object("Shaft", bm)
    shaft.location = (0, 0, 0.4 + 3.3)
    finish(shaft, "sandstone")
    parts = [shaft,
             lathe("Base", "stone", [(0, 0), (0.62, 0), (0.62, 0.25), (0.5, 0.4), (0, 0.4)], 32),
             lathe("Capital", "sandstone", [(0, 7.0), (0.43, 7.0), (0.55, 7.25), (0.72, 7.55), (0.76, 7.62), (0, 7.62)], 32),
             torus("RingLow", "gold", (0, 0, 1.0), 0.47, 0.035),
             torus("RingMid", "lapis", (0, 0, 5.6), 0.44, 0.05),
             torus("RingGold", "gold", (0, 0, 5.75), 0.44, 0.03),
             torus("RingTop", "gold", (0, 0, 6.95), 0.43, 0.04),
             box("Abacus", "gold", (0, 0, 7.82), (1.0, 1.0, 0.4))]
    export("pillar", [join("Pillar", parts)])


def build_jar():
    jar = lathe("Jar", "clay", [(0, 0), (0.12, 0), (0.25, 0.15), (0.3, 0.38), (0.26, 0.6), (0.14, 0.75),
                                 (0.12, 0.85), (0.16, 0.9), (0.15, 0.93), (0.1, 0.92), (0, 0.9)], 28)
    parts = [jar, torus("BandA", "lapis", (0, 0, 0.42), 0.3, 0.015), torus("BandB", "gold", (0, 0, 0.47), 0.296, 0.01)]
    export("jar", [join("Jar", parts)])


def build_brazier():
    parts = [lathe("Bowl", "bronze", [(0, 0.95), (0.25, 0.97), (0.38, 1.08), (0.4, 1.16), (0.36, 1.16), (0.22, 1.05), (0, 1.03)], 28),
             lathe("Coals", "ember_glow", [(0, 1.04), (0.3, 1.1), (0.2, 1.16), (0, 1.18)], 16)]
    for i in range(3):
        a = i * 2 * math.pi / 3
        parts.append(cylinder("Leg%d" % i, "bronze", (0.32 * math.cos(a), 0.32 * math.sin(a), 0), (0.12 * math.cos(a), 0.12 * math.sin(a), 0.97), 0.025))
        parts.append(sphere("Foot%d" % i, "bronze", (0.32 * math.cos(a), 0.32 * math.sin(a), 0.02), (0.05, 0.05, 0.03)))
    export("brazier", [join("Brazier", parts)])


# ----- Level 2 to 6 items and relics -----
# Each item is modelled at real-world size, resting on Z = 0.

def build_items():
    items = {}

    def item(name, parts):
        items[name] = parts

    item("iron_weight", [lathe("Body", "iron", [(0, 0), (0.1, 0), (0.08, 0.12), (0, 0.12)], 6),
                         torus("Ring", "iron", (0, 0, 0.15), 0.035, 0.008, rotation=(90, 0, 0))])
    item("oil_flask", [lathe("Flask", "clay", [(0, 0), (0.04, 0), (0.07, 0.06), (0.065, 0.13), (0.025, 0.18), (0.02, 0.22), (0, 0.22)], 24),
                       cylinder("Stopper", "wood", (0, 0, 0.21), (0, 0, 0.25), 0.022)])
    item("cedar_plank", [box("Plank", "wood", (0, 0, 0.03), (0.25, 1.1, 0.05), 0.01)])
    item("star_chart", [cylinder("Scroll", "papyrus", (-0.18, 0, 0.04), (0.18, 0, 0.04), 0.04),
                        cylinder("RodA", "wood", (-0.21, 0, 0.04), (-0.17, 0, 0.04), 0.045),
                        cylinder("RodB", "wood", (0.17, 0, 0.04), (0.21, 0, 0.04), 0.045),
                        torus("Tie", "lapis", (0, 0, 0.04), 0.042, 0.006, rotation=(0, 90, 0))])
    item("polishing_cloth", [box("Fold1", "linen_cloth", (0, 0, 0.015), (0.26, 0.2, 0.03), 0.01),
                             box("Fold2", "linen_cloth", (0.01, 0.01, 0.045), (0.24, 0.18, 0.03), 0.01)])
    cog = [cylinder("Disk", "brass", (0, 0, 0), (0, 0, 0.04), 0.11, segments=32),
           cylinder("Hub", "brass", (0, 0, 0), (0, 0, 0.06), 0.03)]
    for i in range(12):
        a = i * math.pi / 6
        tooth = box("Tooth%d" % i, "brass", (0.125 * math.cos(a), 0.125 * math.sin(a), 0.02), (0.035, 0.03, 0.04))
        tooth.rotation_euler = (0, 0, a)
        cog.append(tooth)
    item("brass_cog", cog)
    flute = [cylinder("Pipe", "reed", (0, -0.25, 0.03), (0, 0.25, 0.03), 0.018)]
    flute += [sphere("Hole%d" % i, "black", (0, -0.1 + i * 0.06, 0.047), (0.007, 0.007, 0.003)) for i in range(5)]
    item("reed_flute", flute)
    item("tuning_fork", [cylinder("Handle", "silver", (0, 0, 0), (0, 0, 0.12), 0.01),
                         box("Bridge", "silver", (0, 0, 0.13), (0.06, 0.012, 0.02)),
                         box("ProngA", "silver", (-0.025, 0, 0.24), (0.012, 0.012, 0.2)),
                         box("ProngB", "silver", (0.025, 0, 0.24), (0.012, 0.012, 0.2))])
    item("wooden_mallet", [cylinder("Handle", "wood", (0, 0, 0), (0, 0, 0.32), 0.015),
                           cylinder("Head", "wood", (-0.08, 0, 0.36), (0.08, 0, 0.36), 0.045)])
    item("bronze_mirror", [cylinder("Disk", "bronze_bright", (0, -0.01, 0.3), (0, 0.01, 0.3), 0.11, segments=32),
                           torus("Rim", "gold", (0, 0, 0.3), 0.11, 0.01, rotation=(90, 0, 0)),
                           cylinder("Handle", "wood", (0, 0, 0.0), (0, 0, 0.19), 0.018),
                           sphere("Knot", "gold", (0, 0, 0.19), (0.03, 0.03, 0.03))])
    vane = tube("Vane", "white", [(0, 0, 0.02), (0, 0.02, 0.18), (0, 0.06, 0.34), (0, 0.12, 0.44)], 0.045, [0.3, 1.0, 0.9, 0.3])
    vane.scale = (0.25, 1, 1)
    item("feather", [vane, cylinder("Quill", "ivory", (0, 0, 0), (0, 0.01, 0.12), 0.004)])
    item("copper_rod", [cylinder("Rod", "copper", (-0.35, 0, 0.025), (0.35, 0, 0.025), 0.022),
                        sphere("CapA", "copper", (-0.35, 0, 0.025), (0.03, 0.03, 0.03)),
                        sphere("CapB", "copper", (0.35, 0, 0.025), (0.03, 0.03, 0.03))])
    item("stone_cube", [box("Cube", "stone", (0, 0, 0.12), (0.24, 0.24, 0.24), 0.015),
                        box("Mark", "gold", (0, -0.121, 0.12), (0.12, 0.005, 0.12))])

    # Relics
    item("lapis_tablet", [box("Slab", "lapis", (0, 0, 0.17), (0.24, 0.04, 0.34), 0.01),
                          box("Rim", "gold", (0, 0.004, 0.17), (0.27, 0.035, 0.37)),
                          box("Text", "gold", (0, -0.022, 0.2), (0.16, 0.004, 0.18))])
    heron = ibis_parts("H", "bronze", "bronze", 0.4)
    heron.append(box("Base", "gold", (0, -0.03, -0.012), (0.12, 0.26, 0.024), 0.004))
    item("bronze_heron", heron)
    item("crystal_vessel", [lathe("Vessel", "crystal", [(0, 0), (0.05, 0), (0.1, 0.08), (0.11, 0.16), (0.06, 0.24), (0.04, 0.3), (0.06, 0.33), (0, 0.32)], 32),
                            torus("Band", "gold", (0, 0, 0.16), 0.11, 0.008)])
    arc = [math.radians(d) for d in range(-110, 111, 20)]
    crescent = [tube("Moon", "silver", [(math.cos(a) * 0.15, 0, 0.2 + math.sin(a) * 0.15) for a in arc], 0.035,
                     [0.2, 0.5, 0.8, 0.95, 1, 1, 1, 0.95, 0.8, 0.5, 0.2, 0.1][:len(arc)]),
                box("Base", "lapis", (0, 0, 0.015), (0.2, 0.1, 0.03), 0.005)]
    item("silver_crescent", crescent)
    item("star_sapphire", [lathe("Gem", "sapphire", [(0, 0.05), (0.08, 0.13), (0.06, 0.16), (0, 0.17)], 8),
                           lathe("Bottom", "sapphire", [(0, 0.05), (0.08, 0.13), (0, 0.13)], 8),
                           lathe("Setting", "gold", [(0, 0), (0.07, 0), (0.05, 0.06), (0, 0.06)], 16)])
    item("obsidian_eye", [sphere("Eye", "ivory", (0, 0, 0.2), (0.14, 0.03, 0.07)),
                          sphere("Pupil", "obsidian", (0, -0.025, 0.2), (0.055, 0.02, 0.055)),
                          tube("Brow", "obsidian", [(-0.15, -0.02, 0.27), (0, -0.02, 0.3), (0.16, -0.02, 0.27)], 0.012),
                          tube("Tear", "obsidian", [(0.02, -0.02, 0.13), (0.0, -0.02, 0.07), (-0.05, -0.02, 0.06)], 0.012),
                          box("Stand", "obsidian", (0, 0, 0.03), (0.2, 0.08, 0.06), 0.005)])
    item("amber_mask", [sphere("Face", "amber", (0, 0, 0.2), (0.12, 0.06, 0.16)),
                        sphere("EyeL", "black", (-0.045, -0.055, 0.23), (0.025, 0.01, 0.012)),
                        sphere("EyeR", "black", (0.045, -0.055, 0.23), (0.025, 0.01, 0.012)),
                        box("Beard", "lapis", (0, -0.03, 0.05), (0.03, 0.03, 0.08)),
                        box("Stand", "basalt", (0, 0.03, 0.02), (0.14, 0.1, 0.04))])
    reed = [cylinder("Stalk", "gold", (0, 0, 0), (0, 0, 0.45), 0.012, 0.008)]
    reed += [torus("Node%d" % i, "gold", (0, 0, 0.1 + i * 0.11), 0.014, 0.004) for i in range(3)]
    reed.append(tube("Leaf", "gold", [(0, 0, 0.2), (0.05, 0, 0.3), (0.09, 0, 0.36)], 0.012, [1, 0.7, 0.2]))
    reed.append(box("Base", "lapis", (0, 0, 0.015), (0.1, 0.1, 0.03), 0.005))
    item("golden_reed", reed)
    item("echo_pearl", [sphere("Pearl", "pearl", (0, 0, 0.14), (0.08, 0.08, 0.08), 32, 16),
                        lathe("Cup", "gold", [(0, 0), (0.06, 0), (0.03, 0.04), (0.06, 0.08), (0, 0.075)], 20)])
    item("jade_heart", [sphere("LobeL", "jade", (-0.04, 0, 0.2), (0.06, 0.05, 0.06)),
                        sphere("LobeR", "jade", (0.04, 0, 0.2), (0.06, 0.05, 0.06)),
                        lathe("Point", "jade", [(0, 0.06), (0.08, 0.17), (0, 0.18)], 16),
                        box("Base", "gold", (0, 0, 0.02), (0.14, 0.1, 0.04), 0.005)])
    seal = [cylinder("Seal", "lapis", (0, 0, 0.03), (0, 0, 0.2), 0.04)]
    seal += [torus("Ring%d" % i, "gold", (0, 0, 0.05 + i * 0.07), 0.041, 0.005) for i in range(3)]
    seal.append(box("Base", "basalt", (0, 0, 0.015), (0.14, 0.14, 0.03), 0.005))
    item("royal_seal", seal)
    item("serpent_crown", [torus("Band", "gold", (0, 0, 0.05), 0.11, 0.02),
                           tube("Cobra", "gold", [(0, -0.11, 0.04), (0, -0.13, 0.1), (0, -0.12, 0.17), (0, -0.14, 0.21)], 0.016, [1, 1, 0.9, 0.7]),
                           sphere("Hood", "gold", (0, -0.135, 0.19), (0.04, 0.012, 0.05)),
                           sphere("Gem", "jade", (0, 0.11, 0.06), (0.02, 0.015, 0.02))])
    maat_vane = tube("Vane", "gold", [(0, 0, 0.05), (0, 0.02, 0.2), (0, 0.06, 0.36), (0, 0.12, 0.46)], 0.05, [0.3, 1.0, 0.9, 0.3])
    maat_vane.scale = (0.25, 1, 1)
    item("feather_of_maat", [maat_vane, box("Base", "lapis", (0, 0, 0.02), (0.12, 0.12, 0.04), 0.005)])
    item("ankh_of_ages", [box("Stem", "sun_glow", (0, 0, 0.2), (0.07, 0.05, 0.4), 0.01),
                          box("Arms", "sun_glow", (0, 0, 0.42), (0.34, 0.05, 0.065), 0.01),
                          torus("Loop", "sun_glow", (0, 0, 0.55), 0.085, 0.026, rotation=(90, 0, 0), scale=(1, 1.35, 1))])
    cage = [sphere("Core", "sun_glow", (0, 0, 0.2), (0.09, 0.09, 0.09), 24, 12)]
    cage += [torus("Hoop%d" % i, "gold", (0, 0, 0.2), 0.12, 0.007, rotation=(90, 0, i * 60)) for i in range(3)]
    cage.append(lathe("Stand", "gold", [(0, 0), (0.07, 0), (0.03, 0.05), (0.02, 0.08), (0, 0.08)], 20))
    item("solar_heart", cage)

    for name, parts in items.items():
        export(name, [join(name, parts)])


# ----- Puzzle props -----

def build_props():
    # Sluice wheel: a bronze wheel with spokes and paddles, standing upright.
    wheel = [torus("Rim", "bronze", (0, 0, 0), 1.0, 0.07, rotation=(90, 0, 0), segments=48),
             cylinder("Hub", "bronze", (0, -0.1, 0), (0, 0.1, 0), 0.15)]
    for i in range(6):
        a = i * math.pi / 3
        wheel.append(cylinder("Spoke%d" % i, "bronze", (0, 0, 0), (math.cos(a) * 0.95, 0, math.sin(a) * 0.95), 0.04))
        paddle = box("Paddle%d" % i, "wood", (math.cos(a + 0.5) * 1.05, 0, math.sin(a + 0.5) * 1.05), (0.12, 0.3, 0.25))
        paddle.rotation_euler = (0, -(a + 0.5), 0)
        wheel.append(paddle)
    export("wheel", [join("Wheel", wheel)])

    # Bronze bell, opening downward, with its three marks on the front.
    bell = [lathe("Bell", "bronze", [(0, 0.9), (0.18, 0.88), (0.28, 0.7), (0.34, 0.4), (0.42, 0.1), (0.45, 0.0),
                                     (0.4, 0.02), (0.3, 0.12), (0, 0.12)], 40),
            torus("Lip", "gold", (0, 0, 0.03), 0.44, 0.02),
            sphere("MarkSun", "sun_glow", (-0.18, -0.34, 0.42), (0.05, 0.015, 0.05)),
            sphere("MarkRiver", "lapis", (0, -0.37, 0.42), (0.07, 0.015, 0.03)),
            sphere("MarkMoon", "silver", (0.18, -0.34, 0.42), (0.04, 0.015, 0.05))]
    export("bell", [join("Bell", bell)])

    # Orrery for the star engine: brass rings around a glowing sun.
    orrery = [sphere("Sun", "sun_glow", (0, 0, 1.4), (0.18, 0.18, 0.18)),
              torus("Ring1", "brass", (0, 0, 1.4), 0.45, 0.015, rotation=(15, 0, 0), segments=48),
              torus("Ring2", "brass", (0, 0, 1.4), 0.7, 0.015, rotation=(-10, 20, 0), segments=48),
              torus("Ring3", "brass", (0, 0, 1.4), 0.95, 0.015, rotation=(5, -15, 0), segments=48),
              sphere("Planet1", "lapis", (0.45, 0, 1.45), (0.06, 0.06, 0.06)),
              sphere("Planet2", "silver", (-0.68, 0.2, 1.3), (0.08, 0.08, 0.08)),
              sphere("Planet3", "copper", (0.3, 0.9, 1.5), (0.07, 0.07, 0.07)),
              lathe("Stand", "bronze", [(0, 0), (0.5, 0), (0.45, 0.15), (0.12, 0.25), (0.08, 1.2), (0, 1.2)], 32)]
    export("orrery", [join("Orrery", orrery)])

    # Stone serpent: a coiled body with a raised, hooded head looking toward -Y.
    points = []
    for i in range(40):
        t = i / 39
        a = t * 3.2 * math.pi
        r = 0.9 - 0.45 * t
        points.append((r * math.cos(a), r * math.sin(a) * 0.9, 0.18 + t * 0.4))
    neck = [points[-1], (0, -0.3, 1.1), (0, -0.5, 1.6), (0, -0.62, 1.9)]
    serpent = [tube("Coil", "stone", points, 0.2, [1.0] * 30 + [0.9 - 0.04 * i for i in range(10)]),
               tube("Neck", "stone", neck, 0.16, [0.6, 0.8, 0.8, 0.7]),
               sphere("Hood", "stone", (0, -0.62, 1.92), (0.32, 0.08, 0.36)),
               sphere("Head", "stone", (0, -0.72, 1.98), (0.13, 0.18, 0.1)),
               sphere("EyeL", "teal_glow", (-0.08, -0.86, 2.02), (0.03, 0.02, 0.02)),
               sphere("EyeR", "teal_glow", (0.08, -0.86, 2.02), (0.03, 0.02, 0.02))]
    export("serpent", [join("Serpent", serpent)])

    # Throne of the gods on a basalt dais.
    throne = [box("Dais", "basalt", (0, 0, 0.15), (2.4, 2.0, 0.3), 0.03),
              box("Step", "gold", (0, -0.95, 0.31), (2.2, 0.12, 0.04)),
              box("Seat", "gold", (0, 0.1, 0.8), (1.1, 0.9, 0.15), 0.02),
              box("Base", "lapis", (0, 0.1, 0.55), (1.0, 0.85, 0.5), 0.02),
              box("Back", "gold", (0, 0.55, 1.6), (1.1, 0.12, 1.6), 0.02),
              box("BackPanel", "lapis", (0, 0.48, 1.6), (0.8, 0.03, 1.2)),
              sphere("Sun", "sun_glow", (0, 0.47, 2.25), (0.2, 0.03, 0.2)),
              box("ArmL", "gold", (-0.6, 0.1, 1.05), (0.12, 0.85, 0.35), 0.02),
              box("ArmR", "gold", (0.6, 0.1, 1.05), (0.12, 0.85, 0.35), 0.02)]
    export("throne", [join("Throne", throne)])

    # A standing god statue for the niches (the game adds a name plate).
    statue = [box("Plinth", "basalt", (0, 0, 0.1), (0.6, 0.6, 0.2), 0.02),
              lathe("Robe", "gold", [(0, 0.2), (0.22, 0.2), (0.18, 0.8), (0.2, 1.2), (0.16, 1.35), (0, 1.38)], 24),
              sphere("Head", "gold", (0, 0, 1.5), (0.11, 0.12, 0.13)),
              box("Headdress", "lapis", (0, 0.02, 1.52), (0.3, 0.2, 0.12), 0.02),
              box("Crown", "gold", (0, 0, 1.72), (0.08, 0.08, 0.22), 0.01),
              cylinder("Staff", "gold", (0.26, -0.05, 0.2), (0.26, -0.05, 1.6), 0.02),
              torus("StaffTop", "gold", (0.26, -0.05, 1.65), 0.05, 0.012, rotation=(90, 0, 0))]
    export("statue", [join("Statue", statue)])

    # Balance scales. The beam is its own object ("Beam") so the game can tilt it.
    post = [cylinder("PostBar", "bronze", (0, 0, 0), (0, 0, 1.8), 0.05),
            lathe("Foot", "basalt", [(0, 0), (0.4, 0), (0.35, 0.15), (0, 0.15)], 24),
            sphere("Top", "gold", (0, 0, 1.85), (0.07, 0.07, 0.07))]
    beam = [box("BeamBar", "gold", (0, 0, 1.8), (1.6, 0.05, 0.05))]
    for i, x in enumerate((-0.75, 0.75)):
        beam.append(cylinder("Chain%d" % i, "bronze", (x, 0, 1.8), (x, 0, 1.25), 0.008))
        beam.append(lathe("Pan%d" % i, "bronze", [(0, 1.2), (0.22, 1.22), (0.25, 1.27), (0, 1.25)], 24, (x, 0, 0)))
    post_object = join("Post", post)
    beam_object = join("Beam", beam, (0, 0, 1.8))
    export("scales", [post_object, beam_object])


# ----- Room decoration -----
# Extra furnishings scattered through the rooms so each chamber looks different.

def jackal_head(prefix, mat, location, size):
    x, y, z = location
    s = size
    return [sphere(prefix + "Skull", mat, (x, y, z), (0.09 * s, 0.11 * s, 0.09 * s)),
            lathe(prefix + "Snout", mat, [(0, 0), (0.045 * s, 0), (0.03 * s, 0.14 * s), (0, 0.16 * s)], 12, (x, y - 0.05 * s, z - 0.02 * s)),
            box(prefix + "EarL", mat, (x - 0.05 * s, y + 0.02 * s, z + 0.12 * s), (0.03 * s, 0.02 * s, 0.14 * s)),
            box(prefix + "EarR", mat, (x + 0.05 * s, y + 0.02 * s, z + 0.12 * s), (0.03 * s, 0.02 * s, 0.14 * s))]


def build_decor():
    decor = {}

    # Anubis: a seated jackal on a shrine chest.
    anubis = [box("Chest", "basalt", (0, 0, 0.35), (0.9, 1.4, 0.7), 0.02),
              box("Band", "gold", (0, 0, 0.55), (0.92, 1.42, 0.06)),
              sphere("Body", "basalt", (0, 0.2, 0.95), (0.18, 0.35, 0.22)),
              sphere("Chest2", "basalt", (0, -0.1, 1.1), (0.15, 0.15, 0.22)),
              cylinder("Neck", "basalt", (0, -0.12, 1.2), (0, -0.18, 1.45), 0.07),
              cylinder("LegF1", "basalt", (-0.08, -0.25, 0.7), (-0.08, -0.2, 1.0), 0.03),
              cylinder("LegF2", "basalt", (0.08, -0.25, 0.7), (0.08, -0.2, 1.0), 0.03),
              tube("Tail", "basalt", [(0, 0.5, 0.8), (0, 0.6, 0.75), (0.05, 0.62, 0.71)], 0.03),
              torus("Collar", "gold", (0, -0.15, 1.28), 0.08, 0.012, rotation=(20, 0, 0))]
    anubis += jackal_head("H", "basalt", (0, -0.2, 1.52), 1.4)
    decor["decor_anubis"] = anubis

    # Bastet: a seated cat statue.
    bastet = [box("Plinth", "stone", (0, 0, 0.15), (0.45, 0.6, 0.3), 0.02),
              lathe("Body", "bronze", [(0, 0.3), (0.13, 0.3), (0.12, 0.55), (0.08, 0.8), (0, 0.85)], 20),
              sphere("Head", "bronze", (0, -0.02, 0.92), (0.08, 0.08, 0.075)),
              box("EarL", "bronze", (-0.045, 0, 1.0), (0.03, 0.02, 0.06)),
              box("EarR", "bronze", (0.045, 0, 1.0), (0.03, 0.02, 0.06)),
              torus("Necklace", "gold", (0, 0, 0.8), 0.085, 0.008),
              sphere("EyeL", "jade", (-0.03, -0.075, 0.93), (0.012, 0.005, 0.008)),
              sphere("EyeR", "jade", (0.03, -0.075, 0.93), (0.012, 0.005, 0.008))]
    decor["decor_bastet"] = bastet

    # Four canopic jars with different lid heads.
    canopic = [box("Stand", "basalt", (0, 0, 0.05), (1.0, 0.35, 0.1), 0.01)]
    for i, (lid, lid_mat) in enumerate([("human", "ivory"), ("baboon", "clay"), ("jackal", "basalt"), ("falcon", "gold")]):
        x = -0.36 + i * 0.24
        canopic.append(lathe("Jar%d" % i, "ivory", [(0, 0.1), (0.07, 0.1), (0.1, 0.2), (0.09, 0.32), (0.06, 0.38), (0, 0.38)], 20, (x, 0, 0)))
        canopic.append(torus("Band%d" % i, "lapis", (x, 0, 0.25), 0.1, 0.006))
        if lid == "jackal":
            canopic += jackal_head("J%d" % i, lid_mat, (x, -0.01, 0.43), 0.6)
        else:
            canopic.append(sphere("Lid%d" % i, lid_mat, (x, 0, 0.44), (0.065, 0.065, 0.07)))
            if lid == "falcon":
                canopic.append(lathe("Beak%d" % i, "gold", [(0, 0), (0.02, 0), (0, 0.05)], 8, (x, -0.06, 0.43)))
    decor["decor_canopic"] = canopic

    # Obelisk with gold cap.
    decor["decor_obelisk"] = [box("Base", "basalt", (0, 0, 0.15), (0.9, 0.9, 0.3), 0.02),
                              lathe("Shaft", "sandstone", [(0, 0.3), (0.32, 0.3), (0.22, 3.4), (0, 3.4)], 4),
                              lathe("Cap", "gold", [(0, 3.39), (0.22, 3.39), (0, 3.75)], 4),
                              box("Glyphs", "gold", (0, -0.27, 1.8), (0.08, 0.02, 2.2))]

    # Treasure chest with carrying poles.
    decor["decor_chest"] = [box("Box", "wood", (0, 0, 0.35), (0.7, 1.0, 0.5), 0.02),
                            box("Lid", "gold", (0, 0, 0.66), (0.74, 1.04, 0.12), 0.02),
                            box("Panel", "lapis", (0, -0.51, 0.35), (0.5, 0.02, 0.3)),
                            box("PanelGold", "gold", (0, -0.52, 0.35), (0.3, 0.02, 0.15)),
                            cylinder("PoleL", "wood", (-0.4, -0.8, 0.2), (-0.4, 0.8, 0.2), 0.025),
                            cylinder("PoleR", "wood", (0.4, -0.8, 0.2), (0.4, 0.8, 0.2), 0.025),
                            box("FootA", "gold", (-0.3, -0.45, 0.05), (0.06, 0.06, 0.1)),
                            box("FootB", "gold", (0.3, 0.45, 0.05), (0.06, 0.06, 0.1))]

    # Offering table with bread, fruit and a jug.
    table = [box("Top", "stone", (0, 0, 0.7), (1.4, 0.7, 0.08), 0.01),
             box("Leg1", "stone", (-0.6, 0, 0.35), (0.12, 0.6, 0.7)),
             box("Leg2", "stone", (0.6, 0, 0.35), (0.12, 0.6, 0.7))]
    for i in range(3):
        table.append(sphere("Bread%d" % i, "grain", (-0.45 + i * 0.15, -0.1, 0.78), (0.07, 0.11, 0.05)))
    for i in range(4):
        table.append(sphere("Fig%d" % i, "velvet", (0.05 + (i % 2) * 0.08, 0.05 + (i // 2) * 0.08, 0.78), (0.04, 0.04, 0.04)))
    table.append(lathe("Jug", "clay", [(0, 0.74), (0.06, 0.74), (0.08, 0.82), (0.05, 0.92), (0.035, 0.97), (0, 0.97)], 16, (0.45, 0, 0)))
    table.append(lathe("Bowl", "bronze", [(0, 0.74), (0.12, 0.76), (0.13, 0.8), (0, 0.78)], 20, (0.2, -0.15, 0)))
    decor["decor_offering"] = table

    # Papyrus plants in a stone planter.
    papyrus = [lathe("Pot", "clay", [(0, 0), (0.25, 0), (0.32, 0.4), (0.3, 0.45), (0, 0.42)], 20)]
    for i in range(7):
        a = i * 2 * math.pi / 7
        top = (0.35 * math.cos(a), 0.35 * math.sin(a), 1.4 + 0.2 * (i % 3))
        papyrus.append(tube("Stem%d" % i, "reed", [(0.05 * math.cos(a), 0.05 * math.sin(a), 0.4), (0.15 * math.cos(a), 0.15 * math.sin(a), 0.9), top], 0.012))
        papyrus.append(lathe("Head%d" % i, "reed", [(0, 0), (0.02, 0.0), (0.14, 0.12), (0, 0.1)], 12, top))
    decor["decor_papyrus"] = papyrus

    # A round-topped stele carved with a gold sun.
    decor["decor_stele"] = [box("Slab", "sandstone", (0, 0, 0.9), (0.9, 0.2, 1.8), 0.02),
                            cylinder("Top", "sandstone", (0, -0.1, 1.8), (0, 0.1, 1.8), 0.45, segments=32),
                            sphere("Sun", "gold", (0, -0.11, 1.85), (0.14, 0.02, 0.14)),
                            box("Wing", "lapis", (0, -0.105, 1.85), (0.7, 0.02, 0.06)),
                            box("Lines", "gold", (0, -0.105, 1.0), (0.6, 0.01, 0.9)),
                            box("Base", "basalt", (0, 0, 0.06), (1.1, 0.4, 0.12))]

    # A gilded solar boat on a stand.
    boat = [tube("Hull", "gold", [(0, -1.0, 0.95), (0, -0.7, 0.75), (0, 0, 0.7), (0, 0.7, 0.75), (0, 1.0, 0.95)], 0.16, [0.3, 0.9, 1, 0.9, 0.3]),
            box("Cabin", "lapis", (0, 0.1, 0.92), (0.25, 0.5, 0.2), 0.01),
            sphere("SunDisc", "sun_glow", (0, 0.1, 1.15), (0.09, 0.03, 0.09)),
            box("Stand", "basalt", (0, 0, 0.3), (0.4, 1.2, 0.6), 0.02)]
    decor["decor_boat"] = boat

    # Gold and treasure spilling across the floor.
    pile = [lathe("Heap", "gold", [(0, 0), (0.6, 0), (0.4, 0.15), (0, 0.25)], 24)]
    for i in range(14):
        a, r = random.uniform(0, 2 * math.pi), random.uniform(0.2, 0.75)
        pile.append(cylinder("Coin%d" % i, "gold", (r * math.cos(a), r * math.sin(a), 0.0), (r * math.cos(a), r * math.sin(a), 0.012), 0.04))
    pile.append(lathe("Cup", "gold", [(0, 0.1), (0.05, 0.1), (0.02, 0.2), (0.07, 0.3), (0, 0.29)], 16, (0.3, 0.2, 0)))
    pile.append(sphere("Gem", "sapphire", (-0.2, 0.1, 0.2), (0.05, 0.05, 0.05)))
    pile.append(sphere("Gem2", "jade", (0.1, -0.25, 0.12), (0.04, 0.04, 0.04)))
    decor["decor_treasure"] = pile

    # A broken column lying beside its stump.
    decor["decor_ruin"] = [cylinder("Stump", "sandstone", (0, 0, 0), (0, 0, 1.2), 0.45),
                           cylinder("Fallen", "sandstone", (0.5, -0.4, 0.42), (2.6, 0.2, 0.42), 0.42),
                           box("Block", "sandstone", (-0.6, 0.6, 0.2), (0.5, 0.4, 0.4), 0.03)]

    # Ushabti servant figures in rows.
    ushabti = [box("Tray", "wood", (0, 0, 0.04), (0.8, 0.5, 0.08), 0.01)]
    for i in range(10):
        x, y = -0.32 + (i % 5) * 0.16, -0.12 + (i // 5) * 0.24
        ushabti.append(lathe("Fig%d" % i, "lapis" if i % 3 else "gold", [(0, 0.08), (0.04, 0.08), (0.035, 0.22), (0.03, 0.26), (0, 0.28)], 12, (x, y, 0)))
    decor["decor_ushabti"] = ushabti

    # Wall torch: a bronze sconce with a burning bowl.
    decor["decor_torch"] = [box("Plate", "bronze", (0, 0.05, 0), (0.18, 0.04, 0.4), 0.01),
                            cylinder("Arm", "bronze", (0, 0.05, -0.05), (0, -0.25, 0.1), 0.025),
                            lathe("Bowl", "bronze", [(0, 0), (0.1, 0.02), (0.12, 0.1), (0, 0.06)], 16, (0, -0.28, 0.1)),
                            lathe("Flame", "flame_glow", [(0, 0), (0.07, 0.04), (0.04, 0.16), (0, 0.28)], 12, (0, -0.28, 0.16))]

    for name, parts in decor.items():
        export(name, [join(name, parts)])


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_orientation_marker, build_mummy, build_khopesh, build_lamp, build_ankh, build_scarab,
                  build_ibis_relic, build_living_ibis, build_sun_disk, build_bottle, build_grain, build_rope,
                  build_sarcophagus, build_pillar, build_jar, build_brazier, build_items, build_props, build_decor):
        build()
    print("All models exported to", OUT)
