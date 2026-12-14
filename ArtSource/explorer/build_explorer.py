# build_explorer.py
# Builds Oklahoma Smith from MakeHuman (MPFB) CC0 parts and renders preview shots.
#
#   blender -b --python build_explorer.py -- <look> <outdir>
#
# <look> picks one of the LOOKS below. Output: <outdir>/<look>_front.png,
# <look>_three_quarter.png, <look>_face.png and <look>.blend.

import bpy, sys, os, math, importlib
from mathutils import Vector

from pathlib import Path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from satchel import build_satchel

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if not bpy.app.background or len(args) != 2 or args[0] not in ("shirt", "jacket", "bearded"):
    raise ValueError("Run in Blender background mode with -- <look> <new stage folder>.")
LOOK = args[0]
stage = Path(args[1]).resolve()
if any(p.name.lower() == "assets" for p in (stage, *stage.parents)):
    raise ValueError("Stage the .blend and previews outside Unity's Assets folder.")
stage.mkdir(parents=True, exist_ok=False)
OUT = str(stage)

mp = "bl_ext.user_default.mpfb"
HumanService = importlib.import_module(mp + ".services.humanservice").HumanService
ObjectService = importlib.import_module(mp + ".services.objectservice").ObjectService

# Rugged man in his late thirties, lean and strong, tanned.
PHENOTYPE = {"gender": 1.0, "age": 0.62, "muscle": 0.68, "weight": 0.45, "proportions": 0.75,
             "height": 0.62, "cupsize": 0.5, "firmness": 0.5,
             "race": {"asian": 0.05, "caucasian": 0.85, "african": 0.10}}

# Each look: clothes assets plus colour tints (RGB multipliers) for each clothes piece.
LOOKS = {
    "shirt":  {"clothes": ["male_casualsuit01.mhclo", "shoes03.mhclo", "fedora01.mhclo"],
               "skin": "toigo_light_skin_male_bronze.mhmat", "hair": "short02.mhclo", "age": 0.62},
    "jacket": {"clothes": ["male_casualsuit05.mhclo", "shoes03.mhclo", "fedora01.mhclo"],
               "skin": "middleage_caucasian_male.mhmat", "hair": "short02.mhclo", "age": 0.68},
    "bearded": {"clothes": ["male_casualsuit01.mhclo", "shoes03.mhclo", "fedora01.mhclo"],
               "skin": "jartur69_middleage_slavic_male_with_genitals_and_beard.mhmat", "hair": "short02.mhclo", "age": 0.7},
}
look = LOOKS[LOOK]
PHENOTYPE["age"] = look["age"]

# Explorer colours: khaki shirt, olive-brown trousers, dark leather.
TINTS = {"casualsuit05": (0.62, 0.55, 0.38), "casualsuit": (0.95, 0.80, 0.55)}
# Pieces whose own colour texture is replaced by a plain mottled material (base colour, roughness).
REPLACE = {"fedora": ((0.20, 0.13, 0.075), 0.85), "shoes": ((0.05, 0.028, 0.015), 0.5)}

bpy.ops.wm.read_factory_settings(use_empty=True)

info = HumanService._create_default_human_info_dict()
info["name"] = "Oklahoma"
info["phenotype"] = PHENOTYPE
info["rig"] = "game_engine"
info["eyes"] = "high-poly.mhclo"
info["eyebrows"] = "eyebrow001.mhclo"
info["eyelashes"] = "eyelashes01.mhclo"
info["teeth"] = "teeth_base.mhclo"
info["tongue"] = "tongue01.mhclo"
info["hair"] = look["hair"]
info["clothes"] = look["clothes"]
info["skin_mhmat"] = look["skin"]
# A weathered, square-jawed face.
info["targets"] = [{"target": t, "value": v} for t, v in [
    ("head-square", 0.7), ("chin-width-incr", 0.55), ("chin-prominent-incr", 0.5),
    ("l-cheek-bones-incr", 0.7), ("r-cheek-bones-incr", 0.7), ("eyebrows-trans-down", 0.5),
    ("eyebrows-trans-forward", 0.35), ("nose-hump-incr", 0.5), ("nose-scale-vert-incr", 0.2),
    ("l-cheek-volume-decr", 0.35), ("r-cheek-volume-decr", 0.35)]]
info["skin_material_type"] = "ENHANCED_SSS"
info["eyes_material_type"] = "PROCEDURAL_EYES"
settings = HumanService.get_default_deserialization_settings()
settings["subdiv_levels"] = 1
basemesh = HumanService.deserialize_from_dict(info, settings)


# Tint the clothes: multiply the base colour texture by an explorer colour.
def tint_material(mat, rgb):
    if mat is None or not mat.use_nodes:
        return
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        return
    base = bsdf.inputs["Base Color"]
    if not base.is_linked:
        base.default_value = (rgb[0], rgb[1], rgb[2], 1)
        return
    src = base.links[0].from_socket
    hsv = nt.nodes.new("ShaderNodeHueSaturation")
    hsv.inputs["Saturation"].default_value = 0.15     # Strip the original colour, keep the weave.
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs[0].default_value = 1.0
    nt.links.new(src, hsv.inputs["Color"])
    nt.links.new(hsv.outputs["Color"], mix.inputs[6])
    mix.inputs[7].default_value = (rgb[0], rgb[1], rgb[2], 1)
    nt.links.new(mix.outputs[2], base)


# Replace a texture with worn felt or leather: a base colour mottled by noise.
def mottled_material(mat, rgb, rough):
    if mat is None or not mat.use_nodes:
        return
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        return
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 60.0
    noise.inputs["Detail"].default_value = 8.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (rgb[0] * 0.6, rgb[1] * 0.6, rgb[2] * 0.6, 1)
    ramp.color_ramp.elements[1].color = (rgb[0] * 1.5, rgb[1] * 1.45, rgb[2] * 1.4, 1)
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    for link in list(bsdf.inputs["Base Color"].links):
        nt.links.remove(link)
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    for link in list(bsdf.inputs["Roughness"].links):
        nt.links.remove(link)
    bsdf.inputs["Roughness"].default_value = rough
    if "fedora" in mat.name.lower():
        # The stock hat's maps carry a leafy band: drop its normal, alpha and displacement.
        for socket in (bsdf.inputs["Normal"], bsdf.inputs["Alpha"]):
            for link in list(socket.links):
                nt.links.remove(link)
        bsdf.inputs["Alpha"].default_value = 1.0
        for out in [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"]:
            for link in list(out.inputs["Displacement"].links):
                nt.links.remove(link)


for obj in bpy.data.objects:
    if obj.type != "MESH":
        continue
    name = obj.name.lower()
    for key, (rgb, rough) in REPLACE.items():
        if key in name:
            for slot in obj.material_slots:
                mottled_material(slot.material, rgb, rough)
    for key, rgb in TINTS.items():
        if key in name:
            for slot in obj.material_slots:
                tint_material(slot.material, rgb)
            break

# ----- Wide-brimmed explorer's hat: push the fedora's brim outwards -----
for obj in bpy.data.objects:
    if obj.type == "MESH" and "fedora" in obj.name.lower():
        verts = obj.data.vertices
        zs = [v.co.z for v in verts]
        lo, hi = min(zs), max(zs)
        cx = sum(v.co.x for v in verts) / len(verts)
        cy = sum(v.co.y for v in verts) / len(verts)
        for v in verts:
            t = (v.co.z - lo) / (hi - lo)              # 0 at the brim, 1 at the top of the crown.
            grow = 1.0 + 0.42 * max(0.0, 1.0 - t / 0.35)
            v.co.x = cx + (v.co.x - cx) * grow
            v.co.y = cy + (v.co.y - cy) * grow
            v.co.z += 0.018 * t                         # A slightly taller crown.

# ----- Hair stays under the hat: remove hair above the brim -----
hat = next((o for o in bpy.data.objects if o.type == "MESH" and "fedora" in o.name.lower()), None)
hair = next((o for o in bpy.data.objects if o.type == "MESH" and o.name.lower().endswith(look["hair"].split(".")[0])), None)
if hat is not None and hair is not None:
    brim = min(v.co.z for v in hat.data.vertices) + 0.045
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(hair.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > brim], context="VERTS")
    bm.to_mesh(hair.data)
    bm.free()
    # What is left just under the brim is drawn in a little, so none pokes through the crown.
    cx = sum(v.co.x for v in hat.data.vertices) / len(hat.data.vertices)
    cy = sum(v.co.y for v in hat.data.vertices) / len(hat.data.vertices)
    low = brim - 0.06
    for v in hair.data.vertices:
        if v.co.z > low:
            k = 1.0 - 0.12 * min(1.0, (v.co.z - low) / 0.06)
            v.co.x = cx + (v.co.x - cx) * k
            v.co.y = cy + (v.co.y - cy) * k

# ----- Sun-tanned skin: warm the skin colour texture -----
body = next((o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith(".body")), None)
if body is not None:
    for slot in body.material_slots:
        nt = slot.material.node_tree if slot.material and slot.material.use_nodes else None
        if nt is None:
            continue
        trees = [nt] + [n.node_tree for n in nt.nodes if n.type == "GROUP" and n.node_tree]
        for tree in trees:
            for tex in [n for n in tree.nodes if n.type == "TEX_IMAGE" and n.image and "dif" in n.image.name.lower()]:
                links = list(tex.outputs["Color"].links)
                if not links:
                    continue
                mix = tree.nodes.new("ShaderNodeMix")
                mix.data_type = "RGBA"
                mix.blend_type = "MULTIPLY"
                mix.inputs[0].default_value = 1.0
                mix.inputs[7].default_value = (0.86, 0.74, 0.64, 1)
                tree.links.new(tex.outputs["Color"], mix.inputs[6])
                for link in links:
                    tree.links.new(mix.outputs[2], link.to_socket)

mottled_material(build_satchel(), (0.11, 0.06, 0.03), 0.5)

# ----- Relaxed pose for the previews: arms down from the A-pose -----
rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
if rig is not None:
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="POSE")
    from mathutils import Matrix
    for side, sign in (("l", 1), ("r", -1)):
        pb = rig.pose.bones.get("upperarm_" + side)
        if pb is None:
            continue
        head = pb.head.copy()
        rot = Matrix.Translation(head) @ Matrix.Rotation(math.radians(38 * sign), 4, "Y") @ Matrix.Translation(-head)
        pb.matrix = rot @ pb.matrix
        bpy.context.view_layer.update()
        fa = rig.pose.bones.get("lowerarm_" + side)
        if fa is not None:
            h2 = fa.head.copy()
            fa.matrix = Matrix.Translation(h2) @ Matrix.Rotation(math.radians(12), 4, "X") @ Matrix.Translation(-h2) @ fa.matrix
            bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")

# ----- Preview renders -----
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.device = "GPU"
prefs = bpy.context.preferences.addons["cycles"].preferences
for kind in ("OPTIX", "CUDA"):
    try:
        prefs.compute_device_type = kind
        prefs.get_devices()
        for d in prefs.devices:
            d.use = True
        break
    except Exception:
        pass
scene.cycles.samples = 160
scene.cycles.use_denoising = True
scene.render.resolution_x = 1000
scene.render.resolution_y = 1300
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "AgX - Medium High Contrast"

world = bpy.data.worlds.new("w")
scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.035, 0.022, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.6

# Sandstone floor.
bpy.ops.mesh.primitive_plane_add(size=20)
floor = bpy.context.object
fm = bpy.data.materials.new("floor")
fm.use_nodes = True
fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.35, 0.25, 0.15, 1)
fm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
floor.data.materials.append(fm)


def light(name, loc, energy, color, size):
    l = bpy.data.objects.new(name, bpy.data.lights.new(name, "AREA"))
    l.data.energy = energy
    l.data.color = color
    l.data.size = size
    l.location = loc
    l.rotation_euler = (Vector((0, 0, 1.2)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(l)


light("torch_key", (1.8, -2.2, 2.4), 450, (1.0, 0.72, 0.45), 0.8)     # Warm torch from front right.
light("fill", (-2.5, -1.5, 1.6), 90, (0.55, 0.65, 1.0), 2.5)           # Cool bounce.
light("rim", (-0.8, 2.5, 2.6), 380, (1.0, 0.8, 0.55), 1.0)             # Rim from behind.

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
scene.camera = cam


def shot(name, loc, target, lens):
    cam.location = Vector(loc)
    cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(OUT, LOOK + "_" + name + ".png")
    bpy.ops.render.render(write_still=True)


# MPFB characters face -Y.
shot("front", (0, -4.6, 1.05), (0, 0, 0.95), 50)
shot("three_quarter", (2.4, -3.6, 1.5), (0, 0, 1.0), 55)
shot("face", (0.35, -1.0, 1.72), (0, 0, 1.66), 85)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, LOOK + ".blend"))
print("DONE", LOOK)
