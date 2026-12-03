# build_models_v2.py
# Second batch of models: weapons, enemies, traps and the healing potion.
# Reuses the helpers from build_models.py. Run it from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_models_v2.py
#
# Conventions match build_models.py: Z up, metres, models face Blender -Y.
# Weapons have their grip at the origin and point up +Z (the arrow points -Y).
# Enemies stand on Z = 0 and are split into Torso, Head, ArmL, ArmR, LegL and
# LegR objects whose origins sit at their joints so the game can swing them.

import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models
from build_models import *
from mathutils import noise

import math
import random

import bmesh
import bpy
from mathutils import Vector

random.seed(11)


# ----- Extra helpers -----

def triangulate_ngons(obj):
    """Splits concave n-gons (prism outlines) into triangles so every engine draws them the same."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def flat(name, mat, outline, thickness):
    """prism() with its n-gon caps triangulated."""
    return triangulate_ngons(prism(name, mat, outline, thickness))


def ltorus(name, mat, location, major, minor, rotation=(0, 0, 0), scale=(1, 1, 1), segments=16, rings=6):
    """torus() with a thinner cross-section count, for low-poly rings and bands."""
    bm = bmesh.new()
    verts = []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        row = []
        for j in range(rings):
            b = 2 * math.pi * j / rings
            r = major + minor * math.cos(b)
            row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(b))))
        verts.append(row)
    for i in range(segments):
        for j in range(rings):
            bm.faces.new((verts[i][j], verts[(i + 1) % segments][j],
                          verts[(i + 1) % segments][(j + 1) % rings], verts[i][(j + 1) % rings]))
    obj = mesh_object(name, bm)
    obj.location = location
    obj.rotation_euler = [math.radians(v) for v in rotation]
    obj.scale = scale
    return finish(obj, mat)


def ltube(name, mat, points, radius, radii=None):
    """tube() with lower curve resolution, for thin legs, antennae and wisps."""
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 1
    curve.use_fill_caps = True
    spline = curve.splines.new("NURBS")
    spline.points.add(len(points) - 1)
    for i, p in enumerate(points):
        spline.points[i].co = (p[0], p[1], p[2], 1.0)
        spline.points[i].radius = radii[i] if radii else 1.0
    spline.order_u = min(4, len(points))
    spline.use_endpoint_u = True
    spline.resolution_u = 4
    obj = link(bpy.data.objects.new(name, curve))
    select_only([obj])
    bpy.ops.object.convert(target="MESH")
    return finish(bpy.context.view_layer.objects.active, mat)


def light_wraps(prefix, start, end, radius, count, mat="bandage_dark"):
    """Like wraps(), but with fewer segments to keep the big enemies light."""
    start, end = Vector(start), Vector(end)
    axis = (end - start).normalized()
    parts = []
    for i in range(count):
        centre = start.lerp(end, (i + 0.5) / count)
        ring = ltorus(prefix + str(i), mat, centre, radius, 0.012, segments=14, rings=5)
        ring.rotation_mode = "QUATERNION"
        tilt = Vector((random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), 1)).normalized()
        ring.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(axis) @ Vector((0, 0, 1)).rotation_difference(tilt)
        parts.append(ring)
    return parts


def assemble(name, parts, grip, location, rotation=(0, 0, 0), scale=1.0):
    """Joins parts with their origin at grip, then moves/rotates the result so grip lands on location."""
    obj = join(name, parts, grip)
    obj.location = location
    obj.rotation_euler = [math.radians(v) for v in rotation]
    obj.scale = (scale, scale, scale)
    return obj


def triangles(objects):
    return sum(len(p.vertices) - 2 for obj in objects for p in obj.data.polygons)


def ship(filename, objects):
    print("  %s: %d triangles" % (filename, triangles(objects)))
    export(filename, objects)


def khopesh_parts(prefix):
    """The khopesh from build_models.py, grip running up +Z from 0 to 0.19, blade hooking toward -Y."""
    blade = flat(prefix + "Blade", "bronze", [
        (0.0, 0.36), (-0.025, 0.46), (-0.07, 0.545), (-0.13, 0.595), (-0.2, 0.61), (-0.26, 0.585),
        (-0.3, 0.53), (-0.27, 0.545), (-0.21, 0.565), (-0.14, 0.555), (-0.085, 0.515), (-0.045, 0.45),
        (-0.025, 0.36)], 0.014)
    parts = [blade,
             box(prefix + "Neck", "bronze", (0, -0.012, 0.28), (0.016, 0.03, 0.18)),
             cylinder(prefix + "Grip", "wood", (0, -0.012, 0.02), (0, -0.012, 0.19), 0.02, 0.022, segments=10),
             box(prefix + "Guard", "gold", (0, -0.012, 0.195), (0.05, 0.06, 0.02)),
             sphere(prefix + "Pommel", "gold", (0, -0.012, 0.015), (0.03, 0.03, 0.022), 12, 6)]
    return parts


# ----- Weapons -----

def build_spear():
    # Grip at the origin: the shaft runs from 0.55 m below the hand to 1.25 m above it.
    blade = lathe("Blade", "bronze", [(0, 1.22), (0.022, 1.25), (0.045, 1.33), (0.042, 1.42), (0.025, 1.5),
                                       (0.01, 1.56), (0, 1.59)], 12)
    blade.scale = (1, 0.28, 1)
    parts = [cylinder("Shaft", "wood", (0, 0, -0.55), (0, 0, 1.24), 0.017, 0.015, segments=10),
             blade,
             cylinder("Rib", "bronze", (0, 0, 1.24), (0, 0, 1.55), 0.01, 0.003, segments=8),
             cylinder("Socket", "bronze", (0, 0, 1.14), (0, 0, 1.25), 0.02, 0.016, segments=10),
             cylinder("Butt", "bronze", (0, 0, -0.62), (0, 0, -0.54), 0.006, 0.019, segments=10),
             cylinder("Grip", "rope", (0, 0, -0.1), (0, 0, 0.12), 0.0195, segments=10)]
    for i, z in enumerate((1.12, 1.08, 0.14, -0.12, -0.5)):
        parts.append(torus("Ring%d" % i, "gold", (0, 0, z), 0.018, 0.005, segments=14))
    ship("weapon_spear", [join("Spear", parts)])


def build_axe():
    head = flat("Head", "bronze", [
        (0.0, 0.62), (-0.05, 0.635), (-0.11, 0.645), (-0.17, 0.625), (-0.205, 0.575), (-0.222, 0.5),
        (-0.215, 0.43), (-0.185, 0.37), (-0.13, 0.335), (-0.07, 0.33), (-0.0, 0.34), (0.0, 0.37),
        (-0.04, 0.385), (-0.065, 0.42), (-0.05, 0.455), (0.0, 0.47), (0.0, 0.5), (-0.05, 0.515),
        (-0.065, 0.55), (-0.04, 0.585), (0.0, 0.595)], 0.012)
    head.location = (0, -0.018, 0)
    parts = [head,
             cylinder("Haft", "wood", (0, 0, -0.15), (0, 0, 0.66), 0.019, 0.017, segments=10),
             cylinder("Knob", "wood", (0, 0, -0.18), (0, 0, -0.14), 0.026, 0.019, segments=10),
             sphere("Cap", "gold", (0, 0, 0.665), (0.02, 0.02, 0.015), 10, 6),
             cylinder("Grip", "rope", (0, 0, -0.1), (0, 0, 0.12), 0.0205, segments=10)]
    # Bindings that lash the three tangs to the haft.
    for i, z in enumerate((0.355, 0.485, 0.608)):
        ring = torus("Lash%d" % i, "rope", (0, 0, z), 0.022, 0.007, segments=14)
        ring.scale = (1, 1, 1.6)
        parts.append(ring)
    parts.append(torus("Band", "gold", (0, 0, 0.14), 0.02, 0.005, segments=14))
    ship("weapon_axe", [join("Axe", parts)])


def build_bow():
    # Grip at the origin; the limbs bend back toward the archer (+Y), then the tips recurve forward.
    limb = [(0, 0.09, -0.6), (0, 0.13, -0.53), (0, 0.11, -0.4), (0, 0.045, -0.2), (0, 0.0, 0.0),
            (0, 0.045, 0.2), (0, 0.11, 0.4), (0, 0.13, 0.53), (0, 0.09, 0.6)]
    parts = [tube("Limbs", "wood", limb, 0.016, [0.45, 0.6, 0.8, 1.0, 1.25, 1.0, 0.8, 0.6, 0.45]),
             cylinder("Grip", "gold", (0, 0.004, -0.07), (0, 0.004, 0.07), 0.022, segments=12),
             cylinder("String", "rope", (0, 0.105, -0.575), (0, 0.105, 0.575), 0.0025, segments=6)]
    for i, z in enumerate((-0.33, 0.33)):
        parts.append(torus("Band%d" % i, "gold", (0, 0.09 if z > 0 else 0.09, z), 0.017, 0.004,
                           rotation=(-18 if z > 0 else 18, 0, 0), segments=14))
    for i, z in enumerate((-0.575, 0.575)):
        parts.append(sphere("Tip%d" % i, "gold", (0, 0.105, z), (0.011, 0.011, 0.016), 10, 6))
    ship("weapon_bow", [join("Bow", parts)])


def build_arrow():
    # Origin at the middle of the shaft; the arrow points -Y.
    parts = [cylinder("Shaft", "reed", (0, 0.34, 0), (0, -0.3, 0), 0.0055, segments=8),
             cylinder("Tip", "bronze", (0, -0.29, 0), (0, -0.36, 0), 0.011, 0.0008, segments=8),
             cylinder("Collar", "rope", (0, -0.295, 0), (0, -0.275, 0), 0.007, segments=8),
             cylinder("Nock", "rope", (0, 0.33, 0), (0, 0.355, 0), 0.007, segments=8)]
    for i in range(3):
        fin = flat("Fin%d" % i, "white", [(0.32, 0.005), (0.2, 0.005), (0.23, 0.02), (0.3, 0.022)], 0.0015)
        fin.rotation_euler = (0, math.radians(i * 120), 0)
        parts.append(fin)
    ship("weapon_arrow", [join("Arrow", parts)])


def build_flask():
    # Held around the belly; the grip point is the middle of the body.
    parts = [lathe("Body", "clay", [(0, -0.075), (0.035, -0.075), (0.058, -0.045), (0.064, 0.0), (0.055, 0.04),
                                      (0.025, 0.07), (0.018, 0.09), (0.024, 0.1), (0.016, 0.104), (0, 0.1)], 20),
             torus("Band", "rope", (0, 0, 0.075), 0.022, 0.005, segments=14),
             torus("Belt", "lapis", (0, 0, 0.0), 0.064, 0.005, segments=20),
             lathe("Wick", "linen_cloth", [(0, 0.095), (0.012, 0.095), (0.014, 0.11), (0.008, 0.125), (0, 0.13)], 10),
             tube("Tail", "linen_cloth", [(0.01, 0, 0.1), (0.03, -0.01, 0.105), (0.045, -0.02, 0.09), (0.05, -0.025, 0.07)], 0.004),
             lathe("Flame", "flame_glow", [(0, 0.12), (0.012, 0.13), (0.009, 0.155), (0, 0.18)], 10)]
    ship("weapon_flask", [join("Flask", parts)])


def shield_outline(half_bottom, half_top, bottom, shoulder, steps=10):
    pts = [(-half_bottom, bottom), (half_bottom, bottom)]
    for i in range(steps + 1):
        a = math.pi * i / steps
        pts.append((half_top * math.cos(a), shoulder + half_top * math.sin(a)))
    return pts


def build_shield():
    # The hand grips a vertical bar at the origin; the shield face is in front (-Y).
    def plate(name, mat, inset, thickness, y):
        obj = flat(name, mat, shield_outline(0.23 - inset, 0.26 - inset, -0.35 + inset, 0.19, 12), thickness)
        obj.rotation_euler = (0, 0, math.radians(90))
        obj.location = (0, y, 0)
        return obj

    parts = [plate("Board", "wood", 0.0, 0.04, -0.06),
             plate("Hide", "ivory", 0.03, 0.012, -0.084),
             cylinder("Grip", "wood", (0, 0, -0.08), (0, 0, 0.08), 0.017, segments=10),
             box("StandoffA", "wood", (0, -0.02, 0.085), (0.03, 0.04, 0.02)),
             box("StandoffB", "wood", (0, -0.02, -0.085), (0.03, 0.04, 0.02)),
             cylinder("Boss", "gold", (0, -0.088, 0.12), (0, -0.1, 0.12), 0.035, 0.028, segments=16)]
    # Cow-hide patches on the front.
    patches = [(-0.1, 0.25, 0.07, 0.05, "black"), (0.11, 0.3, 0.05, 0.06, "clay"), (0.05, 0.02, 0.08, 0.06, "black"),
               (-0.12, -0.08, 0.05, 0.07, "clay"), (0.12, -0.22, 0.06, 0.05, "black"), (-0.06, -0.26, 0.05, 0.04, "black"),
               (0.0, 0.36, 0.04, 0.03, "black"), (-0.15, 0.08, 0.035, 0.05, "black")]
    for i, (x, z, sx, sz, mat) in enumerate(patches):
        parts.append(sphere("Patch%d" % i, mat, (x, -0.0905, z), (sx, 0.004, sz), 12, 6))
    ship("weapon_shield", [join("Shield", parts)])


# ----- Enemies -----

def build_enemy_scarab():
    parts = [sphere("Shell", "obsidian", (0, 0.035, 0.11), (0.12, 0.15, 0.085), 20, 10),
             sphere("Thorax", "obsidian", (0, -0.1, 0.1), (0.1, 0.065, 0.065), 16, 8),
             sphere("Face", "obsidian", (0, -0.15, 0.08), (0.065, 0.045, 0.04), 14, 7),
             box("Seam", "gold", (0, 0.035, 0.193), (0.008, 0.26, 0.012)),
             ltorus("Rim", "gold", (0, 0.035, 0.095), 0.12, 0.006, scale=(1, 1.25, 1), segments=24),
             sphere("EyeL", "teal_glow", (-0.04, -0.18, 0.09), (0.016, 0.012, 0.014), 10, 6),
             sphere("EyeR", "teal_glow", (0.04, -0.18, 0.09), (0.016, 0.012, 0.014), 10, 6)]
    # Gold-edged clypeus: the toothed "shovel" at the front of the head.
    for i in range(5):
        x = -0.04 + i * 0.02
        parts.append(cylinder("Tooth%d" % i, "gold", (x, -0.17, 0.075), (x * 1.2, -0.2, 0.07), 0.008, 0.002, segments=6))
    for i, (y, d) in enumerate(((-0.11, -0.05), (-0.06, 0.0), (0.02, 0.06))):
        for x in (-1, 1):
            parts.append(ltube("Leg%d%d" % (i, x), "obsidian",
                              [(0.07 * x, y, 0.08), (0.15 * x, y + d * 0.5, 0.11), (0.2 * x, y + d, 0.05), (0.22 * x, y + d * 1.3, 0.006)],
                              0.007))
    parts.append(ltube("AntL", "obsidian", [(-0.03, -0.17, 0.1), (-0.06, -0.21, 0.13), (-0.08, -0.22, 0.14)], 0.004))
    parts.append(ltube("AntR", "obsidian", [(0.03, -0.17, 0.1), (0.06, -0.21, 0.13), (0.08, -0.22, 0.14)], 0.004))
    ship("enemy_scarab", [join("Scarab", parts)])


def guardian_face():
    """Version 2.8: the tomb guardian wears a sculpted gold death mask in place of its old
    round head: brow, nose, full lips and chin, lapis eyebrows, kohl-lined sockets with the
    eyes glowing deep inside, and a braided false beard. The mask is worn, scratched gold."""
    import build_characters as bc
    hc = Vector((0, -0.01, 1.96))
    k = 1.45                                           # The guardian's head is this much bigger than a man's.
    face = bc.face_shape(gaunt=0.0, nose=1.0, chin=1.1, brow=1.2)

    def mask(z, da, cp):
        s = k * face(z / k, da, cp)
        s -= 0.012 * bc.bump(z / k, 0.002, 0.014) * bc.bump(abs(da), 0.36, 0.11) * min(1.0, cp * 2.5)   # Deep eye sockets.
        return s
    surf = bc.head_surface(hc, 0.13, 0.15, 0.17, mask)
    u_of = surf.u_of_z
    parts = [bc.loft("Skull", "w_gold", surf, 48, 64, rough=0.0006, rough_scale=30)]
    for n_, sx in enumerate((-1, 1)):
        p, n = bc.surface_normal(surf, u_of(0.002 * k), bc.FRONT + sx * 0.36)
        parts.append(bc.blob("Socket%d" % n_, "black", p - n * 0.004, (0.026, 0.008, 0.013)))
        parts.append(bc.blob("Eye%d" % n_, "eye_glow", p - n * 0.002, (0.014, 0.006, 0.008), segments=12, rings=6))
        # Kohl line round the eye and sweeping back to the temple, and a lapis eyebrow above.
        parts.append(bc.strip_on("Kohl%d" % n_, "lapis", surf, u_of(0.006 * k), u_of(0.0), bc.FRONT + sx * 0.5, bc.FRONT + sx * 0.82, 0.008, 0.003, 0.001, wobble=0.0))
        parts.append(bc.strip_on("BrowL%d" % n_, "lapis", surf, u_of(0.03 * k), u_of(0.027 * k), bc.FRONT + sx * 0.12, bc.FRONT + sx * 0.66, 0.011, 0.004, 0.001, wobble=0.0))
    # Braided false beard below the chin: alternating gold and lapis bands, curling forward at the tip.
    for i in range(9):
        t = i / 8
        centre = (0, hc.y - 0.12 - 0.035 * t * t, hc.z - 0.15 - 0.15 * t)
        parts.append(bc.blob("Beard%d" % i, "gold" if i % 2 else "lapis", centre, (0.026 - 0.006 * t, 0.022, 0.012)))
    return parts


def build_guardian():
    random.seed(21)
    torso = lathe("TorsoBody", "bandage", [(0, 0.9), (0.2, 0.92), (0.245, 1.05), (0.235, 1.25), (0.3, 1.5),
                                           (0.29, 1.66), (0.16, 1.75), (0.07, 1.8), (0, 1.8)], 24)
    torso.scale = (1, 0.72, 1)
    t = [torso]
    for ring in light_wraps("TW", (0, 0, 1.0), (0, 0, 1.3), 0.245, 3):
        ring.scale = (1, 0.75, 1)
        t.append(ring)
    chest = sphere("Breastplate", "gold", (0, -0.155, 1.48), (0.25, 0.08, 0.17), 18, 9)
    t += [chest,
          box("ChestBand", "bronze", (0, -0.215, 1.42), (0.34, 0.04, 0.035)),
          box("ChestBand2", "bronze", (0, -0.218, 1.52), (0.3, 0.035, 0.03)),
          sphere("Scarab", "lapis", (0, -0.235, 1.47), (0.05, 0.02, 0.04), 10, 6),
          ltorus("Belt", "bronze", (0, 0, 1.03), 0.245, 0.03, scale=(1, 0.74, 1), segments=24),
          cylinder("Neck", "bandage", (0, 0.01, 1.7), (0, 0.02, 1.83), 0.085, segments=12),
          lathe("Collar", "gold", [(0.08, 1.75), (0.27, 1.67), (0.28, 1.65), (0.08, 1.72)], 20)]
    t[-1].scale = (1, 0.78, 1)
    t.append(ltorus("CollarLapis", "lapis", (0, 0, 1.705), 0.19, 0.014, scale=(1, 0.78, 1), segments=20))
    # Bronze armoured skirt strips hanging from the belt.
    for i in range(7):
        a = math.radians(-60 + i * 20)
        x, y = 0.24 * math.sin(a), -0.18 * math.cos(a)
        strip = box("Tasset%d" % i, "bronze" if i % 2 else "gold", (x, y, 0.88), (0.09, 0.02, 0.24))
        strip.rotation_euler = (math.radians(-6), 0, a)
        t.append(strip)
    torso_obj = join("Torso", t, (0, 0, 1.05))

    head = guardian_face() + [
            sphere("Cloth", "lapis", (0, 0.035, 2.0), (0.17, 0.165, 0.165), 18, 10),
            ltorus("Brow", "gold", (0, 0.01, 2.04), 0.163, 0.013, rotation=(-8, 0, 0), scale=(1, 1.03, 1), segments=20),
            ltorus("Stripe1", "gold", (0, 0.04, 2.1), 0.15, 0.01, rotation=(-14, 0, 0), segments=20),
            ltorus("Stripe2", "gold", (0, 0.05, 1.93), 0.168, 0.01, rotation=(10, 0, 0), segments=20),
            box("Tail", "lapis", (0, 0.17, 1.86), (0.12, 0.05, 0.22)),
            ltube("Uraeus", "gold", [(0, -0.16, 2.04), (0, -0.19, 2.08), (0, -0.18, 2.13)], 0.012, [1, 1, 0.7])]
    for side in (-1, 1):
        head.append(box("Lappet%d" % side, "lapis", (0.165 * side, -0.03, 1.82), (0.08, 0.05, 0.3)))
        for k in range(3):
            head.append(box("LapStripe%d%d" % (side, k), "gold", (0.165 * side, -0.057, 1.73 + k * 0.08), (0.084, 0.006, 0.02)))
    head += light_wraps("HW", (0, -0.01, 1.76), (0, -0.01, 1.8), 0.1, 2)      # Neck wrappings, below the mask's chin (2.8).
    head_obj = join("Head", head, (0, 0, 1.8))

    limbs = []
    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.37 * x, 0, 1.62)
        elbow = (0.36 * x, -0.32, 1.58)
        hand = (0.34 * x, -0.66, 1.54)
        arm = [cylinder("Upper" + side, "bandage", shoulder, elbow, 0.09, 0.08, segments=12),
               cylinder("Fore" + side, "bandage", elbow, hand, 0.08, 0.06, segments=12),
               sphere("Elbow" + side, "bandage", elbow, (0.08, 0.08, 0.08), 12, 6),
               sphere("Hand" + side, "bandage", hand, (0.06, 0.08, 0.055), 12, 6),
               sphere("Shoulder" + side, "bandage", shoulder, (0.11, 0.11, 0.11), 14, 7),
               sphere("Pauldron" + side, "gold", (0.39 * x, 0, 1.68), (0.15, 0.15, 0.1), 16, 8),
               ltorus("PauldronRim" + side, "bronze", (0.39 * x, 0, 1.64), 0.14, 0.015, rotation=(0, 12 * x, 0), segments=20),
               cylinder("Bracer" + side, "bronze", (0.355 * x, -0.4, 1.57), (0.345 * x, -0.56, 1.55), 0.075, 0.068, segments=12)]
        arm += light_wraps("AW" + side, shoulder, elbow, 0.085, 2)
        if side == "R":
            # Khopesh held upright in the fist, tipped forward a little.
            arm.append(assemble("KhopeshR", khopesh_parts("K"), (0, -0.012, 0.1), hand, (25, 0, 0), 1.3))
        limbs.append(join("Arm" + side, arm, shoulder))

        hip = (0.14 * x, 0, 1.0)
        knee = (0.15 * x, 0, 0.53)
        leg = [cylinder("Thigh" + side, "bandage", hip, knee, 0.12, 0.095, segments=12),
               cylinder("Shin" + side, "bandage", knee, (0.15 * x, 0, 0.09), 0.095, 0.075, segments=12),
               sphere("Knee" + side, "bronze", (0.15 * x, -0.05, 0.53), (0.08, 0.06, 0.08), 12, 6),
               cylinder("Greave" + side, "bronze", (0.15 * x, -0.005, 0.15), (0.15 * x, -0.005, 0.45), 0.092, 0.105, segments=12),
               sphere("Foot" + side, "bandage", (0.15 * x, -0.07, 0.055), (0.08, 0.14, 0.055), 12, 6)]
        leg += light_wraps("LW" + side, hip, knee, 0.11, 3)
        limbs.append(join("Leg" + side, leg, hip))

    arm_l, leg_l, arm_r, leg_r = limbs
    ship("enemy_guardian", [torso_obj, head_obj, arm_l, arm_r, leg_l, leg_r])


def build_anubis():
    random.seed(31)
    torso = lathe("TorsoBody", "basalt", [(0, 1.15), (0.22, 1.17), (0.25, 1.3), (0.24, 1.5), (0.35, 1.85),
                                          (0.34, 2.02), (0.18, 2.1), (0.08, 2.16), (0, 2.16)], 24)
    torso.scale = (1, 0.7, 1)
    kilt = lathe("Kilt", "white", [(0, 1.32), (0.255, 1.32), (0.29, 1.15), (0.33, 0.95), (0.35, 0.86), (0, 0.86)], 24)
    kilt.scale = (1, 0.78, 1)
    t = [torso, kilt,
         ltorus("Belt", "gold", (0, 0, 1.3), 0.255, 0.03, scale=(1, 0.72, 1), segments=24),
         box("Apron", "gold", (0, -0.27, 1.07), (0.16, 0.02, 0.4)),
         box("ApronLapis", "lapis", (0, -0.282, 1.07), (0.1, 0.01, 0.32)),
         cylinder("Neck", "basalt", (0, 0.0, 2.06), (0, -0.02, 2.26), 0.1, 0.09, segments=12),
         lathe("Collar", "gold", [(0.09, 2.11), (0.33, 2.02), (0.34, 2.0), (0.09, 2.08)], 24),
         ltorus("CollarLapis", "lapis", (0, 0, 2.06), 0.22, 0.016, scale=(1, 0.75, 1), segments=20),
         ltorus("CollarLapis2", "jade", (0, 0, 2.035), 0.28, 0.012, scale=(1, 0.75, 1), segments=20)]
    t[6].scale = (1, 0.75, 1)
    torso_obj = join("Torso", t, (0, 0, 1.25))

    head = jackal_head("J", "basalt", (0, -0.02, 2.4), 1.6)
    snout = head[1]
    snout.location = (0, -0.02 - 0.05 * 1.6, 2.4 - 0.04)
    snout.rotation_euler = (math.radians(82), 0, 0)
    head += [sphere("Wig", "lapis", (0, 0.04, 2.39), (0.16, 0.16, 0.15), 16, 8),
             ltorus("WigBand", "gold", (0, 0.03, 2.42), 0.155, 0.012, rotation=(-6, 0, 0), segments=20),
             sphere("Eye L", "eye_glow", (-0.065, -0.135, 2.44), (0.022, 0.012, 0.012), 10, 6),
             sphere("Eye R", "eye_glow", (0.065, -0.135, 2.44), (0.022, 0.012, 0.012), 10, 6),
             sphere("Nose", "black", (0, -0.36, 2.355), (0.022, 0.02, 0.018), 8, 4)]
    for side in (-1, 1):
        head.append(box("Lappet%d" % side, "lapis", (0.15 * side, 0.0, 2.24), (0.07, 0.06, 0.3)))
        for k in range(3):
            head.append(box("LapStripe%d%d" % (side, k), "gold", (0.15 * side, -0.032, 2.14 + k * 0.08), (0.074, 0.006, 0.02)))
    head_obj = join("Head", head, (0, 0, 2.2))

    limbs = []
    for side, x in (("L", -1), ("R", 1)):
        shoulder = (0.44 * x, 0, 1.98)
        elbow = (0.46 * x, -0.2, 1.68)
        hand = (0.43 * x, -0.6, 1.66)
        arm = [cylinder("Upper" + side, "basalt", shoulder, elbow, 0.095, 0.08, segments=12),
               cylinder("Fore" + side, "basalt", elbow, hand, 0.08, 0.062, segments=12),
               sphere("Shoulder" + side, "basalt", shoulder, (0.12, 0.12, 0.12), 14, 7),
               sphere("Elbow" + side, "basalt", elbow, (0.08, 0.08, 0.08), 12, 6),
               sphere("Hand" + side, "basalt", hand, (0.065, 0.085, 0.06), 12, 6)]
        up = Vector(shoulder).lerp(Vector(elbow), 0.45)
        band = ltorus("Armband" + side, "gold", up, 0.093, 0.018, segments=16)
        band.rotation_mode = "QUATERNION"
        band.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(Vector(elbow) - Vector(shoulder))
        cuff = cylinder("Cuff" + side, "gold", Vector(elbow).lerp(Vector(hand), 0.62), Vector(elbow).lerp(Vector(hand), 0.85), 0.075, 0.07, segments=12)
        arm += [band, cuff]
        if side == "R":
            # Was-sceptre held upright: grip at the hand, forked foot below, beast head on top.
            staff = [cylinder("Shaft", "gold", (0, 0, -1.48), (0, 0, 0.88), 0.024, segments=10),
                     cylinder("ForkA", "gold", (0, 0, -1.46), (-0.05, 0, -1.6), 0.016, segments=8),
                     cylinder("ForkB", "gold", (0, 0, -1.46), (0.05, 0, -1.6), 0.016, segments=8),
                     cylinder("Beast", "gold", (0, 0.03, 0.85), (0, -0.15, 0.95), 0.038, 0.02, segments=10),
                     box("BeastEar", "gold", (0, 0.03, 0.93), (0.02, 0.04, 0.1)),
                     ltorus("StaffRingA", "lapis", (0, 0, 0.12), 0.026, 0.008, segments=12),
                     ltorus("StaffRingB", "lapis", (0, 0, -0.12), 0.026, 0.008, segments=12),
                     ltorus("StaffRingC", "lapis", (0, 0, 0.75), 0.026, 0.008, segments=12)]
            arm.append(assemble("Sceptre", staff, (0, 0, 0), hand, (6, 0, 0)))
        limbs.append(join("Arm" + side, arm, shoulder))

        hip = (0.17 * x, 0, 1.25)
        knee = (0.18 * x, 0, 0.68)
        ankle = (0.18 * x, 0, 0.1)
        leg = [cylinder("Thigh" + side, "basalt", hip, knee, 0.135, 0.1, segments=12),
               cylinder("Shin" + side, "basalt", knee, ankle, 0.1, 0.065, segments=12),
               sphere("Knee" + side, "basalt", knee, (0.1, 0.1, 0.1), 12, 6),
               sphere("Foot" + side, "basalt", (0.18 * x, -0.08, 0.055), (0.085, 0.16, 0.055), 12, 6),
               box("Sandal" + side, "gold", (0.18 * x, -0.08, 0.008), (0.17, 0.33, 0.016)),
               ltorus("Anklet" + side, "gold", (0.18 * x, 0, 0.14), 0.07, 0.015, segments=16)]
        limbs.append(join("Leg" + side, leg, hip))

    arm_l, leg_l, arm_r, leg_r = limbs
    ship("enemy_anubis", [torso_obj, head_obj, arm_l, arm_r, leg_l, leg_r])


# ----- Traps and obstacles -----

def build_trap_spikes():
    size, n = 2.5, 7
    step = 2.1 / (n - 1)
    plate = [box("Slab", "stone", (0, 0, 0.03), (size, size, 0.06)),
             box("RimN", "stone", (0, size / 2 - 0.08, 0.07), (size, 0.16, 0.08), 0.01),
             box("RimS", "stone", (0, -size / 2 + 0.08, 0.07), (size, 0.16, 0.08), 0.01),
             box("RimE", "stone", (size / 2 - 0.08, 0, 0.07), (0.16, size - 0.32, 0.08), 0.01),
             box("RimW", "stone", (-size / 2 + 0.08, 0, 0.07), (0.16, size - 0.32, 0.08), 0.01)]
    spikes = []
    for i in range(n):
        for j in range(n):
            x, y = -1.05 + i * step, -1.05 + j * step
            plate.append(box("Hole%d_%d" % (i, j), "black", (x, y, 0.0605), (0.09, 0.09, 0.002)))
            spikes.append(cylinder("Spike%d_%d" % (i, j), "bronze", (x, y, 0.0), (x, y, 0.42), 0.032, 0.002, segments=6, smooth=False))
            spikes.append(cylinder("Base%d_%d" % (i, j), "bronze", (x, y, 0.0), (x, y, 0.07), 0.04, 0.036, segments=6, smooth=False))
    ship("trap_spikes", [join("Plate", plate), join("Spikes", spikes)])


def build_trap_dart_wall():
    w, h, d = 2.5, 2.5, 0.3
    front = -d / 2
    parts = [box("Wall", "sandstone", (0, 0, h / 2), (w, d, h)),
             box("FrameTop", "stone", (0, front - 0.02, h - 0.08), (w, 0.04, 0.16)),
             box("FrameBottom", "stone", (0, front - 0.02, 0.08), (w, 0.04, 0.16)),
             box("FrameL", "stone", (-w / 2 + 0.08, front - 0.02, h / 2), (0.16, 0.04, h - 0.32)),
             box("FrameR", "stone", (w / 2 - 0.08, front - 0.02, h / 2), (0.16, 0.04, h - 0.32)),
             box("Band", "lapis", (0, front - 0.045, h - 0.08), (w - 0.4, 0.01, 0.05)),
             # Rearing cobra carved in relief above the dart holes.
             sphere("Hood", "stone", (0, front, 1.85), (0.42, 0.06, 0.48), 20, 10),
             sphere("HoodInner", "sandstone", (0, front - 0.03, 1.8), (0.3, 0.04, 0.36), 16, 8),
             box("Throat", "gold", (0, front - 0.07, 1.75), (0.06, 0.01, 0.4)),
             sphere("CobraHead", "stone", (0, front - 0.05, 2.2), (0.16, 0.08, 0.13), 16, 8),
             sphere("EyeL", "gold", (-0.07, front - 0.12, 2.23), (0.025, 0.012, 0.02), 10, 6),
             sphere("EyeR", "gold", (0.07, front - 0.12, 2.23), (0.025, 0.012, 0.02), 10, 6),
             box("Mouth", "black", (0, front - 0.115, 2.135), (0.12, 0.02, 0.016))]
    for k in range(4):
        z = 1.55 + k * 0.1
        for side in (-1, 1):
            parts.append(sphere("Scale%d%d" % (k, side), "lapis", (0.2 * side, front - 0.045, z), (0.03, 0.01, 0.025), 8, 4))
    for row, z in enumerate((0.75, 1.15)):
        for col in range(6):
            x = -1.0 + col * 0.4
            parts.append(cylinder("Hole%d%d" % (row, col), "black", (x, front + 0.01, z), (x, front - 0.012, z), 0.036, segments=12))
            parts.append(ltorus("HoleRim%d%d" % (row, col), "stone", (x, front - 0.006, z), 0.048, 0.013, rotation=(90, 0, 0), segments=12, rings=5))
    ship("trap_dart_wall", [join("DartWall", parts)])


def build_trap_boulder():
    random.seed(5)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=1.1, calc_uvs=True)
    for v in bm.verts:
        n = noise.noise(v.co * 1.4 + Vector((3.1, 7.2, 1.7)))
        v.co *= 1 + 0.1 * n + random.uniform(-0.035, 0.035)
    rock = finish(mesh_object("Rock", bm), "stone")
    parts = [rock]
    # A few sandstone-coloured scars where chunks have chipped away.
    for i in range(5):
        dirn = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))).normalized()
        chip = sphere("Chip%d" % i, "sandstone", dirn * 1.02, (0.22, 0.22, 0.06), 10, 5)
        chip.rotation_mode = "QUATERNION"
        chip.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(dirn)
        parts.append(chip)
    ship("trap_boulder", [join("Boulder", parts, (0, 0, 0))])


def build_trap_firejet():
    parts = [box("Base", "stone", (0, 0, 0.12), (0.42, 0.42, 0.24), 0.02),
             box("Cap", "sandstone", (0, 0, 0.255), (0.46, 0.46, 0.03), 0.008),
             box("BandFront", "gold", (0, -0.212, 0.12), (0.3, 0.008, 0.04)),
             tube("Neck", "bronze", [(0, 0.06, 0.26), (0, 0.06, 0.36), (0, 0.02, 0.46), (0, -0.03, 0.52)], 0.05, [1.2, 1.0, 0.9, 0.8]),
             sphere("Hood", "bronze", (0, 0.02, 0.47), (0.13, 0.035, 0.11), 16, 8),
             sphere("HoodMark", "gold", (0, -0.013, 0.46), (0.05, 0.008, 0.06), 10, 5),
             sphere("Head", "bronze", (0, -0.06, 0.535), (0.06, 0.09, 0.045), 14, 7),
             cylinder("Nozzle", "bronze", (0, -0.12, 0.525), (0, -0.16, 0.525), 0.026, 0.03, segments=12),
             cylinder("Mouth", "black", (0, -0.155, 0.525), (0, -0.162, 0.525), 0.02, segments=12),
             sphere("EyeL", "ember_glow", (-0.035, -0.115, 0.56), (0.012, 0.01, 0.009), 8, 4),
             sphere("EyeR", "ember_glow", (0.035, -0.115, 0.56), (0.012, 0.01, 0.009), 8, 4),
             torus("Coil", "bronze", (0, 0.06, 0.29), 0.1, 0.03, segments=16)]
    ship("trap_firejet", [join("FireJet", parts)])


def build_trap_floor_tile():
    parts = [box("Tile", "sandstone", (0, 0, 0.125), (1.0, 1.0, 0.25), 0.012)]
    cracks = [[(-0.5, -0.2), (-0.25, -0.1), (-0.05, 0.05), (0.1, 0.0), (0.3, 0.2), (0.5, 0.25)],
              [(-0.05, 0.05), (-0.12, 0.26), (0.0, 0.5)],
              [(0.1, 0.0), (0.2, -0.25), (0.15, -0.5)],
              [(-0.25, -0.1), (-0.3, -0.32), (-0.42, -0.5)]]
    # Keep crack ends just inside the tile so they never poke out of its sides.
    cracks = [[(max(-0.49, min(0.49, x)), max(-0.49, min(0.49, y))) for x, y in line] for line in cracks]
    k = 0
    for line in cracks:
        for (x0, y0), (x1, y1) in zip(line, line[1:]):
            length = math.hypot(x1 - x0, y1 - y0) + 0.014
            seg = box("Crack%d" % k, "black", ((x0 + x1) / 2, (y0 + y1) / 2, 0.24), (length, 0.014, 0.024))
            seg.rotation_euler = (0, 0, math.atan2(y1 - y0, x1 - x0))
            parts.append(seg)
            k += 1
    ship("trap_floor_tile", [join("FloorTile", parts)])


def build_trap_pressure_plate():
    parts = [box("Plate", "stone", (0, 0, 0.03), (0.9, 0.9, 0.06), 0.01),
             cylinder("Sun", "gold", (0, 0, 0.055), (0, 0, 0.066), 0.13, segments=28),
             torus("SunRim", "gold", (0, 0, 0.064), 0.16, 0.007, segments=28)]
    for i in range(12):
        a = i * math.pi / 6
        r = 0.27 if i % 2 == 0 else 0.23
        ray = box("Ray%d" % i, "gold", (r * math.cos(a), r * math.sin(a), 0.062), (0.15 if i % 2 == 0 else 0.08, 0.022, 0.008))
        ray.rotation_euler = (0, 0, a)
        parts.append(ray)
    ship("trap_pressure_plate", [join("PressurePlate", parts)])


# ----- Pickups -----

def build_potion():
    parts = [lathe("Jar", "ivory", [(0, 0), (0.035, 0), (0.05, 0.015), (0.062, 0.06), (0.058, 0.1), (0.04, 0.13),
                                     (0.026, 0.145), (0.03, 0.155), (0.034, 0.162), (0.022, 0.165), (0, 0.16)], 20),
             cylinder("Cork", "velvet", (0, 0, 0.15), (0, 0, 0.195), 0.022, 0.026, segments=12),
             torus("BandGold", "gold", (0, 0, 0.065), 0.062, 0.005, segments=20),
             torus("BandLapis", "lapis", (0, 0, 0.08), 0.061, 0.004, segments=20),
             torus("Tie", "rope", (0, 0, 0.152), 0.031, 0.004, segments=14)]
    ship("pickup_potion", [join("Potion", parts)])


# ----- Run -----

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_spear, build_axe, build_bow, build_arrow, build_flask, build_shield,
                  build_enemy_scarab, build_guardian, build_anubis,
                  build_trap_spikes, build_trap_dart_wall, build_trap_boulder, build_trap_firejet,
                  build_trap_floor_tile, build_trap_pressure_plate, build_potion):
        build()
    print("All v2 models exported to", OUT)
