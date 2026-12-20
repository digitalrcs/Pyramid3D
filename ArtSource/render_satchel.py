"""Render in-game miniatures in their real proportions, with one transparent atlas.

blender -b --factory-startup --python-exit-code 1 --python ArtSource/render_satchel.py -- Builds/Satchel
Copy Satchel.png and its matching Satchel.txt to Assets/Resources/Menu together.
Use --proof for a smaller contact sheet before the final render.
"""
import json
from math import radians
from pathlib import Path
import sys
import bpy
from mathutils import Vector, Matrix, Euler

HERE = Path(__file__).resolve().parent
RES = HERE.parent / "Assets" / "Resources"
sys.path.insert(0, str(HERE))
sys.dont_write_bytecode = True
import build_models as bm
from temple_mesh import SWATCHES

args = sys.argv[sys.argv.index("--")+1:]
out = Path(args[0]).resolve()
out.mkdir(exist_ok=False, parents=True)
proof = "--proof" in args
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
items = {}
for path in sorted((RES / "Levels").glob("level?.json")):
    for relic in json.loads(path.read_text(encoding="utf-8-sig"))["relics"]:
        items[relic] = "Relics/" + relic.replace(" ", "_")
for model in ("lamp bottle grain rope bronze_key stone_weight oil_flask iron_weight "
              "cedar_plank polishing_cloth brass_cog star_chart wooden_mallet reed_flute "
              "tuning_fork feather bronze_mirror stone_cube copper_rod").split():
    items[model.replace("_", " ")] = model
for model in ("copper_deben silver_deben scarab_amulet eye_of_horus tyet_amulet ushabti "
              "gold_ring broad_collar papyrus_scroll canopic_jar gold_coffin gold_mask").split():
    items[model] = model
for model in ("fists weapon_pistol khopesh weapon_axe weapon_bow weapon_shotgun "
              "weapon_flask weapon_dynamite scarabbomb weapon_shield magic_armor "
              "tyet_necklace pickup_potion golden_idol coin_1").split():
    items[model] = model
assert len(items) == 64, items

# Flat objects need a different angle to show the stamped face. Rotation is
# specified as elevation, roll on the sheet and azimuth about the model.
angles = {
    "weapon_pistol": (8, 14, -80), "weapon_shotgun": (8, 37, 79),
    "khopesh": (12, 39, -84), "weapon_axe": (13, 33, -78),
    "weapon_bow": (13, 31, 89), "cedar_plank": (-26, -37, 73),
    "copper_rod": (-12, 40, 10), "weapon_dynamite": (-20, 25, 28),
    "tuning_fork": (12, 31, 18),
    "canopic_jar": (14, 0, -4), "scarab_amulet": (85, 0, 7),
    "wooden_mallet": (-22, 29, 30),
    "papyrus_scroll": (-19, 26, 14),
    "tyet_necklace": (-9, 0, 10),
    "feather": (21, 26, 0),
    "bronze_mirror": (12, 22, 176), "broad_collar": (64, 0, 16), "rope": (63, -15, 23),
    "tyet_amulet": (13, 0, -7), "weapon_shield": (13,0,2),
    "bronze_key": (12, 30, 16), "star_chart": (31, -22, 15), "brass_cog": (67, 0, 15),
    "polishing_cloth": (48, 19, 19), "reed_flute": (13, -33, 72),
    "Relics/golden_scarab": (7, 0, 3), "Relics/ivory_ibis": (8, 0, 7),
    "Relics/solar_heart": (4, 0, 7), "Relics/lapis_tablet": (8, 0, 14),
    "Relics/golden_reed": (11, 0, 10), "grain": (36, 0, 17),
    "gold_coffin": (18, -18, 6), "lamp": (10, 0, -16), "coin_1": (4, 0, 9),
    "Relics/sun_disk": (3, 0, 6), "magic_armor": (8, 0, -14), "golden_idol": (8, 0, 27),
    "stone_weight": (-27, 0, 31), "fists": (-12, -13, -16)
}

def prop(name):
    # Several pickups in the game are made from primitives at runtime.
    if name == "lamp":
        # Runtime brass hurricane light, including the suspended wooden grip.
        for z,h,r,tip,metal in ((0,.012,.074,.071,"gold"),(.012,.034,.071,.072,"bronze"),
            (.046,.022,.073,.033,"brass"),(.068,.01,.036,.036,"gold"),(.078,.016,.017,.012,"bronze"),
            (.207,.012,.042,.053,"bronze"),(.219,.014,.056,.033,"gold"),(.233,.018,.028,.024,"bronze"),
            (.251,.015,.035,.012,"gold")):
            bm.cylinder("Brass",metal,(0,0,z),(0,0,z+h),r,tip,32)
        bm.sphere("Glow","wick",(0,0,.147),(.046,.046,.07))
        for sign in (-1,1):
            x = sign*.072
            p = [(x*.76,0,.036),(x,0,.064),(x,0,.211),(x*.34,0,.237)]
            for a,b in zip(p,p[1:]):
                bm.cylinder("Frame","bronze",a,b,.006)
            bm.cylinder("Hoop","gold",(x,0,.204),(x*.8,0,.334),.004)
            bm.cylinder("Cage","bronze",(x*.44,-.036,.085),(-x*.52,-.033,.207),.0025)
        bm.cylinder("Handle","wood",(-.058,0,.334),(.058,0,.334),.013)
    elif name == "bronze_key":
        bm.torus("Bow", "bronze", (0,0,.21), .118, .027, (90,0,0))
        bm.cylinder("Stem", "bronze", (0,0,.1), (0,0,-.31), .028)
        for z in (-.06, -.09, -.31):
            bm.cylinder("Collar", "gold", (0,0,z), (0,0,z+.025), .04)
        for z in (-.17, -.255):
            bm.box("Ward", "bronze", (.065,0,z), (.12,.062,.054), .009)
    elif name == "stone_weight":
        bm.box("Block", "basalt", (0,0,.17), (.34,.34,.34), .018)
        bm.torus("Handle", "bronze", (0,0,.386), .07, .014, (90,0,0))
    elif name == "scarabbomb":
        bm.sphere("Vessel", "jade", (0,0,.105), (.115,.115,.109))
        bm.cylinder("Cap", "gold", (0,0,.19), (0,0,.213), .064)
        bm.sphere("Scarab", "lapis", (0,0,.219), (.041,.03,.024))
        bm.cylinder("Fuse", "rope", (.04,0,.212), (.072,.01,.279), .01)
        for z in (.092,.116):
            bm.torus("Twine", "gold", (0,0,z), .112, .006)
    elif name == "fists":
        bm.box("Palm", "hide", (0,0,0), (.32,.24,.29), .07)
        for i in range(4):
            x = -.127 + i*.084
            bm.box("Knuckle", "hide", (x,-.116,.062-.013*abs(1-i)), (.082,.137,.19), .032)
        t = bm.box("Thumb", "hide", (.057,-.163,-.041), (.222,.084,.101), .033)
        t.rotation_euler.y = radians(-17)
        bm.box("Cuff", "bronze", (0,0,-.14), (.28,.24,.08), .02)
    else:
        path = (RES / "Models" / name).with_suffix(".fbx")
        if not path.exists():
            raise FileNotFoundError(path)
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)

bm.COLOURS.update({"brass": (.81,.4,.1), "wick": (1,.64,.16), "jade": (.05,.59,.26), "hide": (.38,.18,.076)})
for index, name in enumerate(items.values()):
    before = set(scene.objects)
    prop(name)
    bpy.context.view_layer.update()
    group = [ob for ob in scene.objects if ob not in before and ob.type == "MESH"]
    pitch,roll,turn = angles.get(name,(14,0,18))
    rotate = Euler(tuple(radians(a) for a in (abs(pitch), roll, turn)), "ZXY").to_matrix().to_4x4()
    coords = [rotate @ ob.matrix_world @ pt.co for ob in group for pt in ob.data.vertices]
    low = Vector(min(p[j] for p in coords) for j in range(3))
    high = Vector(max(p[j] for p in coords) for j in range(3))
    span = high - low
    centre = (low+high) * .5
    dest = Vector((index % 8 - 3.5,0,3.5-index//8))
    print(index,name,"dimensions",tuple(round(s,3) for s in span))
    placement = Matrix.Translation(dest) @ Matrix.Scale(.84/max(span.x,span.z),4) @ Matrix.Translation(-centre) @ rotate
    for ob in group:
        matrix = ob.matrix_world.copy()
        ob.parent = None
        ob.matrix_world = placement @ matrix

palette = {
    **SWATCHES,
    "amber": (.91,.33,.043), "velvet": (.61,.022,.051), "wick": (1,.7,.21),
    "dyn_paper": (.66,.034,.012), "reed": (.66,.42,.13), "teal_glow": (.015,.55,.64),
    "linen_cloth": (.74,.58,.34), "flame_glow": (1,.31,.012), "bronze_bright": (.93,.59,.21),
    "cord": (.53,.31,.11), "blued": (.066,.08,.107), "red_cloth": (.55,.025,.01),
    "oldwood": (.37,.168,.066), "brass": (.78,.44,.113), "linen": (.64,.51,.34),
    "copper": (.62,.22,.075), "stone": (.24,.205,.15), "papyrus": (.61,.47,.22),
    "grain": (.8,.48,.19), "clay": (.51,.224,.097), "faience": (.005,.39,.42),
    "crystal": (.01,.48,.66), "sapphire": (.02,.067,.56), "jasper": (.56,.023,.005),
    "gold": (.98,.55,.105), "gilt": (.95,.47,.07), "bronze": (.63,.283,.084),
    "lapis": (.017,.091,.48), "jade": (.022,.39,.172), "turquoise": (.02,.49,.44),
    "carnelian": (.73,.072,.024), "obsidian": (.026,.027,.035), "silver": (.63,.74,.87),
    "walnut": (.21,.072,.028), "wood": (.38,.19,.073), "steel": (.16,.19,.23),
    "iron": (.111,.129,.15), "basalt": (.11,.105,.109), "hide": (.41,.22,.085),
    "rope": (.6,.36,.15), "garnet": (.56,.028,.008), "ivory": (.91,.81,.59),
    "scarlet": (.63,.019,.012), "leather": (.24,.067,.024), "electrum": (1,.77,.32)
}
for mat in bpy.data.materials:
    name = mat.name.split(".")[0].lower().removeprefix("w_")
    original = mat.diffuse_color[:3]
    mat.use_nodes = True
    mat.node_tree.nodes.clear()
    shader = mat.node_tree.nodes.new("ShaderNodeBsdfPrincipled")
    output = mat.node_tree.nodes.new("ShaderNodeOutputMaterial")
    mat.node_tree.links.new(shader.outputs[0], output.inputs[0])
    shader.inputs["Base Color"].default_value = (*palette.get(name,original),1)
    if name in ("wick","flame_glow"):
        shader.inputs["Emission Color"].default_value = (1,.33,.025,1)
        shader.inputs["Emission Strength"].default_value = 2.6
    if any(m in name for m in ("gold","silver","bronze","brass","iron","electrum","steel","gilt","copper")):
        shader.inputs["Metallic"].default_value = .79
        shader.inputs["Roughness"].default_value = .27
    elif name in ("jade","turquoise","lapis","glass","crystal","garnet","carnelian"):
        shader.inputs["Roughness"].default_value = .18
        shader.inputs["Coat Weight"].default_value = .26
    else:
        shader.inputs["Roughness"].default_value = .53

def light(pos, energy, color, size):
    data = bpy.data.lights.new("Softbox","AREA")
    data.energy, data.color, data.size = energy, color, size
    obj = bpy.data.objects.new(data.name, data)
    scene.collection.objects.link(obj)
    obj.location = pos
    obj.rotation_euler = (-Vector(pos)).to_track_quat("-Z","Y").to_euler()

light((-7,-9,10), 3300, (1,.87,.72), 6)
light((8,-7,3), 1380, (.67,.83,1), 7)
light((3,4,10), 3400, (1,.9,.69), 5)
light((-4,-4,-8), 660, (1,.66,.37), 6)
scene.world = bpy.data.worlds.new("Linen")
scene.world.color = (.37,.38,.41)
data = bpy.data.cameras.new("Atlas")
data.type, data.ortho_scale = "ORTHO", 8
camera = bpy.data.objects.new("Atlas",data)
scene.collection.objects.link(camera)
camera.location = (0,-12,0)
camera.rotation_euler = (radians(90),0,0)
scene.camera = camera
scene.render.engine = "CYCLES"
scene.cycles.samples = 4 if proof else 40
scene.cycles.max_bounces = 3
scene.cycles.use_denoising = True
scene.render.film_transparent = True
scene.render.resolution_percentage = 100
scene.render.resolution_x = scene.render.resolution_y = 1024 if proof else 2048
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.filepath = str(out / "Satchel.png")
scene.view_settings.view_transform = "AgX"
scene.view_settings.exposure = -.84
scene.view_settings.look = "AgX - Medium High Contrast"
bpy.ops.render.render(write_still=True)
(out / "Satchel.txt").write_text("\n".join(items) + "\n",encoding="utf-8")
