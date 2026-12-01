# build_icon.py
# Renders the Pyramid 3D application icon in Blender (the pyramid itself, on a
# transparent background). make_icon.py then places it on the icon tile and
# writes the .ico and PNG files.
#
# Run: blender --background --python ArtSource/build_icon.py -- <output.png>

import bpy, bmesh, math, sys

out = sys.argv[sys.argv.index("--") + 1]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 256
scene.cycles.use_denoising = True
scene.render.resolution_x = scene.render.resolution_y = 1024
scene.render.film_transparent = True
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "AgX - Medium High Contrast"
world = bpy.data.worlds.new("World")
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.04, 0.12, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.25


def material(name, colour, rough=0.5, metal=0.0, emit=None, strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = colour + (1,)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emit:
        bsdf.inputs["Emission Color"].default_value = emit + (1,)
        bsdf.inputs["Emission Strength"].default_value = strength
    return mat


def stone():
    # Warm sandstone with horizontal block courses and staggered joints.
    mat = material("Stone", (0.6, 0.38, 0.15), 0.7)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    coords = nodes.new("ShaderNodeUVMap")
    bricks = nodes.new("ShaderNodeTexBrick")
    bricks.inputs["Scale"].default_value = 9.0
    bricks.inputs["Mortar Size"].default_value = 0.025
    bricks.inputs["Brick Width"].default_value = 0.9
    bricks.inputs["Row Height"].default_value = 0.28
    bricks.inputs["Color1"].default_value = (0.62, 0.4, 0.17, 1)
    bricks.inputs["Color2"].default_value = (0.5, 0.31, 0.12, 1)
    bricks.inputs["Mortar"].default_value = (0.18, 0.1, 0.04, 1)
    mapping = nodes.new("ShaderNodeMapping")
    links.new(coords.outputs["UV"], mapping.inputs["Vector"])
    links.new(mapping.outputs["Vector"], bricks.inputs["Vector"])
    links.new(bricks.outputs["Color"], bsdf.inputs["Base Color"])
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.35
    links.new(bricks.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def pyramid(name, base, height, z0, mat, bevel=0.0):
    # Square pyramid (or frustum when cut below the apex).
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    h = base / 2
    b = [bm.verts.new((x, y, z0)) for x, y in ((-h, -h), (h, -h), (h, h), (-h, h))]
    top = bm.verts.new((0, 0, z0 + height))
    bm.faces.new(b[::-1])
    for i in range(4):
        bm.faces.new((b[i], b[(i + 1) % 4], top))
    # UVs: across each face horizontally, and up it, so the stone courses run level.
    uv = bm.loops.layers.uv.new()
    for face in bm.faces:
        a, c = face.verts[0].co, face.verts[1].co
        along = (c - a).normalized()
        for loop in face.loops:
            loop[uv].uv = (loop.vert.co.dot(along), loop.vert.co.z)
    bm.to_mesh(mesh)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 3
    return obj


# The pyramid body, its electrum capstone, and a glowing hidden doorway.
gold = material("Capstone", (1.0, 0.6, 0.12), 0.2, 1.0, (1.0, 0.45, 0.05), 0.9)
body = pyramid("Pyramid", 2.0, 1.55, 0.0, stone(), 0.012)
cap = pyramid("Capstone", 0.42, 0.33, 1.22, gold, 0.004)
cap.scale = (1.06, 1.06, 1.0)

door_mat = material("Door glow", (0.0, 0.01, 0.04), 1.0, 0.0, (0.0, 0.28, 1.0), 0.9)
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -0.985, 0.17))
door = bpy.context.active_object
door.scale = (0.17, 0.012, 0.3)
door.rotation_euler = (math.atan2(1.55, 1.0) - math.radians(90), 0, 0)
door.data.materials.append(door_mat)


# Lights: a warm desert sun from the left, a cool blue rim from behind right.
def light(name, kind, energy, colour, location, rotation, size=1.0):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = colour
    if kind == "AREA":
        data.size = size
    obj = bpy.data.objects.new(name, data)
    obj.location = location
    obj.rotation_euler = [math.radians(a) for a in rotation]
    bpy.context.collection.objects.link(obj)

light("Sun", "SUN", 3.2, (1.0, 0.78, 0.5), (0, 0, 5), (50, 0, 35))
light("Rim", "AREA", 900, (0.35, 0.6, 1.0), (2.5, 2.5, 2.2), (-60, 0, 135), 3.0)
light("Fill", "AREA", 200, (0.12, 0.35, 1.0), (-4.2, -1.5, 1.6), (80, 0, -70), 4.0)

# Camera: a little above, turned so two faces show.
cam_data = bpy.data.cameras.new("Camera")
cam_data.lens = 135
cam = bpy.data.objects.new("Camera", cam_data)
bpy.context.collection.objects.link(cam)
scene.camera = cam
distance = 12.5
yaw, pitch = math.radians(-35), math.radians(9)
target = (0, 0, 0.74)
cam.location = (target[0] + distance * math.sin(yaw) * math.cos(pitch),
                target[1] - distance * math.cos(yaw) * math.cos(pitch),
                target[2] + distance * math.sin(pitch))
direction = [target[i] - cam.location[i] for i in range(3)]
import mathutils
cam.rotation_euler = mathutils.Vector(direction).to_track_quat("-Z", "Y").to_euler()

scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("Rendered", out)
