# render_menu.py
# Version 2.9: carves the menu tablets and the stone buttons in Blender and renders them as
# the textures the menus use (Assets/Resources/Menu).
#
#   Tablets: a dense grid pushed up by the height map from make_menu_art.py (bevelled
#   edges, V-cut lines, cracks, the drilled hole), coloured by its colour map (ivory with
#   black pigment in the cuts). Lit by a low sun from the top left, so every cut throws a
#   real shadow, and rendered straight down with a soft shadow on a see-through background.
#
#   Buttons: raised stone slabs with rounded, bevelled edges, in three looks: plain stone
#   (normal), gilded (mouse over) and bright gold (pressed).
#
# Run (after python ArtSource/make_menu_art.py):
#   blender -b --factory-startup --python ArtSource/render_menu.py

import math
import os

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BUILD = os.path.join(HERE, "menu_build")
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Menu")


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def use_gpu(scene):
    """Render on the graphics card when Blender can find one (OptiX, then CUDA)."""
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP"):
            try:
                prefs.compute_device_type = kind
                prefs.refresh_devices()
                if any(d.type == kind for d in prefs.devices):
                    for d in prefs.devices: d.use = d.type == kind
                    scene.cycles.device = "GPU"
                    return kind
            except TypeError:
                continue
    except Exception:
        pass
    return "CPU"


def setup(width_px, height_px, samples, exposure=0.0):
    scene = bpy.context.scene
    scene.view_settings.exposure = exposure
    scene.render.engine = "CYCLES"
    print("render device:", use_gpu(scene))
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = width_px
    scene.render.resolution_y = height_px
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"      # Keep the colours as painted.
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.9, 0.85, 0.78, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.12
    scene.world = world
    return scene


def camera(span):
    """A camera looking straight down; span is the width (or height) it sees, in metres."""
    data = bpy.data.cameras.new("Camera")
    data.type = "ORTHO"
    data.ortho_scale = span
    cam = bpy.data.objects.new("Camera", data)
    cam.location = (0, 0, 10)
    bpy.context.collection.objects.link(cam)
    bpy.context.scene.camera = cam


def sun(name, direction, strength, softness):
    data = bpy.data.lights.new(name, "SUN")
    data.energy = strength
    data.angle = softness
    obj = bpy.data.objects.new(name, data)
    obj.rotation_euler = Vector((0, 0, -1)).rotation_difference(Vector(direction).normalized()).to_euler()
    bpy.context.collection.objects.link(obj)


def lights():
    # The key light: low from the top left, so the cuts and the bevel catch light and shade.
    sun("Key", (1.0, -0.9, -0.85), 3.6, math.radians(3))
    # A soft fill from straight above, so the shadowed side of a cut is not black.
    sun("Fill", (0.0, 0.0, -1.0), 1.1, math.radians(30))


def shadow_catcher(size):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(0, 0, -0.002))
    plane = bpy.context.active_object
    plane.is_shadow_catcher = True


def node(tree, kind, x, y, **inputs):
    n = tree.nodes.new(kind)
    n.location = (x, y)
    for key, value in inputs.items():
        n.inputs[key].default_value = value
    return n


def grain(tree, bsdf, strength, scale):
    """Fine bump on the surface: the tool marks and pores of old ivory or stone."""
    coord = node(tree, "ShaderNodeTexCoord", -900, -400)
    noise = node(tree, "ShaderNodeTexNoise", -700, -400, Scale=scale, Detail=8.0, Roughness=0.6)
    tree.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    bump = node(tree, "ShaderNodeBump", -400, -400, Strength=strength, Distance=0.002)
    tree.links.new(noise.outputs["Fac"], bump.inputs["Height"])
    tree.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return noise


# ----- Tablets -----

def tablet(name, width_px, height_px):
    reset()
    setup(width_px, height_px, 128, -0.2)
    width = 4.0                                   # Metres across; 400 pixels a metre for the wide tablet.
    height = width * height_px / width_px
    camera(max(width, height))
    lights()
    shadow_catcher(width * 3)

    bpy.ops.mesh.primitive_grid_add(x_subdivisions=width_px, y_subdivisions=height_px, size=1, calc_uvs=True)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = (width, height, 1)
    bpy.ops.object.transform_apply(scale=True)

    relief = bpy.data.images.load(os.path.join(BUILD, name + "_height.png"))
    relief.colorspace_settings.name = "Non-Color"
    texture = bpy.data.textures.new(name + " relief", "IMAGE")
    texture.image = relief
    texture.extension = "EXTEND"
    displace = obj.modifiers.new("Relief", "DISPLACE")
    displace.texture = texture
    displace.texture_coords = "UV"
    displace.strength = 0.07 * width / 4.0        # The tablet's thickness above the table.
    displace.mid_level = 0.0
    bpy.ops.object.shade_smooth()

    material = bpy.data.materials.new(name)
    material.use_nodes = True
    tree = material.node_tree
    tree.nodes.clear()
    out = node(tree, "ShaderNodeOutputMaterial", 400, 0)
    mix = node(tree, "ShaderNodeMixShader", 200, 0)
    clear = node(tree, "ShaderNodeBsdfTransparent", 0, 120)
    bsdf = node(tree, "ShaderNodeBsdfPrincipled", -200, -40)
    bsdf.inputs["Roughness"].default_value = 0.42
    bsdf.inputs["Specular IOR Level"].default_value = 0.35
    bsdf.inputs["Subsurface Weight"].default_value = 0.08     # Ivory lets a little light in.
    bsdf.inputs["Subsurface Radius"].default_value = (0.004, 0.003, 0.002)
    colour = node(tree, "ShaderNodeTexImage", -600, 0)
    colour.image = bpy.data.images.load(os.path.join(BUILD, name + "_albedo.png"))
    colour.interpolation = "Cubic"
    tree.links.new(colour.outputs["Color"], bsdf.inputs["Base Color"])
    tree.links.new(colour.outputs["Alpha"], mix.inputs["Fac"])
    tree.links.new(clear.outputs[0], mix.inputs[1])
    tree.links.new(bsdf.outputs[0], mix.inputs[2])
    tree.links.new(mix.outputs[0], out.inputs["Surface"])
    grain(tree, bsdf, 0.12, 900.0)
    obj.data.materials.append(material)

    bpy.context.scene.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("rendered", name)


# ----- Buttons -----

def stone(name, colour, metallic, roughness, vary):
    """A stone (or gilded stone) material: the colour mottled by noise, with pits."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    tree = material.node_tree
    bsdf = tree.nodes["Principled BSDF"]
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    coord = node(tree, "ShaderNodeTexCoord", -1100, 0)
    mottle = node(tree, "ShaderNodeTexNoise", -900, 100, Scale=6.0, Detail=6.0)
    tree.links.new(coord.outputs["Object"], mottle.inputs["Vector"])
    ramp = tree.nodes.new("ShaderNodeValToRGB")
    ramp.location = (-600, 100)
    dark = tuple(c * (1 - vary) for c in colour)
    ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].color = (*colour, 1)
    tree.links.new(mottle.outputs["Fac"], ramp.inputs["Fac"])
    pits = node(tree, "ShaderNodeTexVoronoi", -900, -150, Scale=34.0)
    tree.links.new(coord.outputs["Object"], pits.inputs["Vector"])
    pit_ramp = tree.nodes.new("ShaderNodeValToRGB")
    pit_ramp.location = (-600, -150)
    pit_ramp.color_ramp.elements[0].position = 0.0
    pit_ramp.color_ramp.elements[0].color = (0.25, 0.2, 0.15, 1)
    pit_ramp.color_ramp.elements[1].position = 0.12
    pit_ramp.color_ramp.elements[1].color = (1, 1, 1, 1)
    tree.links.new(pits.outputs["Distance"], pit_ramp.inputs["Fac"])
    multiply = tree.nodes.new("ShaderNodeMix")
    multiply.data_type = "RGBA"
    multiply.blend_type = "MULTIPLY"
    multiply.location = (-300, 0)
    multiply.inputs["Factor"].default_value = 1.0
    tree.links.new(ramp.outputs["Color"], multiply.inputs["A"])
    tree.links.new(pit_ramp.outputs["Color"], multiply.inputs["B"])
    tree.links.new(multiply.outputs["Result"], bsdf.inputs["Base Color"])
    grain(tree, bsdf, 0.7, 45.0)           # A rough, hand-dressed face.
    return material


def button(name, colour, metallic, roughness, vary):
    reset()
    setup(256, 128, 160, -0.7)
    camera(2.0)                                   # 128 pixels a metre: the slab is about 1.94 x 0.94.
    lights()
    shadow_catcher(6)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0.06))
    slab = bpy.context.active_object
    slab.scale = (2.0 - 10 / 128, 1.0 - 10 / 128, 0.12)    # The cube is 1 m a side; the view is 2 x 1 m.
    bpy.ops.object.transform_apply(scale=True)
    bevel = slab.modifiers.new("Bevel", "BEVEL")
    bevel.width = 0.05
    bevel.segments = 5
    bevel.profile = 0.6
    # Chisel marks: the slab is cut into fine faces and pushed in and out a little by a
    # cell pattern, so the face looks dressed by hand rather than machined flat.
    fine = slab.modifiers.new("Fine", "SUBSURF")
    fine.subdivision_type = "SIMPLE"
    fine.levels = fine.render_levels = 6
    chisel = bpy.data.textures.new("Chisel", "VORONOI")
    chisel.noise_scale = 0.09
    chisel.distance_metric = "DISTANCE"
    rough = bpy.data.textures.new("Rough", "CLOUDS")
    rough.noise_scale = 0.05
    for texture, strength in ((chisel, 0.008), (rough, 0.004)):
        push = slab.modifiers.new(texture.name, "DISPLACE")
        push.texture = texture
        push.texture_coords = "GLOBAL"
        push.strength = strength
    bpy.ops.object.shade_smooth()
    slab.data.materials.append(stone(name, colour, metallic, roughness, vary))
    bpy.context.scene.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("rendered", name)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    import sys
    if "--buttons" not in sys.argv:
        tablet("tablet_wide", 1600, 1200)
        tablet("tablet_tall", 1000, 1500)
    button("button_normal", (0.68, 0.55, 0.36), 0.0, 0.7, 0.34)
    button("button_hover", (0.86, 0.58, 0.18), 0.25, 0.4, 0.15)
    button("button_active", (0.98, 0.7, 0.28), 0.3, 0.36, 0.12)
