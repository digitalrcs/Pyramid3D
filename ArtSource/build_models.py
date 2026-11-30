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
    "sun_glow": (1.0, 0.75, 0.3),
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


# ----- Run -----

bpy.ops.wm.read_factory_settings(use_empty=True)
for build in (build_orientation_marker, build_mummy, build_khopesh, build_lamp, build_ankh, build_scarab,
              build_ibis_relic, build_living_ibis, build_sun_disk, build_bottle, build_grain, build_rope,
              build_sarcophagus, build_pillar, build_jar, build_brazier):
    build()
print("All models exported to", OUT)
