# export_explorer.py
# Turns a built Oklahoma Smith (.blend from build_explorer.py) into the game's
# animated explorer:
#
#   blender -b <look>.blend --python export_explorer.py -- <Game3D folder>
#
# Writes
#   Assets/Resources/Models/anim_explorer.fbx        rig, 4 levels of detail, all moves
#   Assets/Resources/Textures/Explorer/*.png         colour and normal maps
#
# Levels of detail (Unity builds a LODGroup from the _LOD0.._LOD3 names):
#   LOD0  smoothed once (about 200k triangles): High and Ultra, close up
#   LOD1  the plain MakeHuman meshes (about 50k)
#   LOD2  reduced to 35%, no teeth or tongue
#   LOD3  reduced to 12%, for Low and far away
#
# Material names become explorer_<part>; the game's Art.Named() maps them to the
# material assets made by Assets/Game/Editor/ExplorerMaterials.cs.

import bpy, bmesh, sys, os, math, random
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import retarget

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
GAME = args[0] if args else r"E:/Data/SourceCode/Pyramid3d/Game3D"
TEX_OUT = os.path.join(GAME, "Assets", "Resources", "Textures", "Explorer")
FBX_OUT = os.path.join(GAME, "Assets", "Resources", "Models", "anim_explorer.fbx")
MPFB_DATA = os.path.expandvars(r"%APPDATA%\Blender Foundation\Blender\5.2\extensions\.user\user_default\mpfb\data")
os.makedirs(TEX_OUT, exist_ok=True)
MAX_TEX = 2048

# Which piece is which material, and how its colour map is treated.
#   part: (material name in the game, colour treatment)
#   treatment: None keep, ("tint", rgb) desaturate then multiply, ("felt"/"leather", rgb) new mottled map
PIECES = [
    ("body", "explorer_skin", ("skin", (0.86, 0.74, 0.64))),
    ("casualsuit05", "explorer_jacket", ("tint", (0.62, 0.55, 0.38))),
    ("casualsuit", "explorer_clothes", ("tint", (0.95, 0.80, 0.55))),
    ("fedora", "explorer_hat", ("felt", (0.20, 0.13, 0.075))),
    ("shoes", "explorer_boots", ("leather", (0.05, 0.028, 0.015))),
    ("short", "explorer_hair", ("skin", (0.55, 0.48, 0.42))),      # Darker brown under the lamp.
    ("satchel", "explorer_satchel", ("leather", (0.11, 0.06, 0.03))),
    ("strap", "explorer_satchel", ("leather", (0.11, 0.06, 0.03))),
    ("eyebrow", "explorer_brows", None),
    ("eyelashes", "explorer_lashes", None),
    ("high-poly", "explorer_eyes", ("eyes", None)),
    ("teeth", "explorer_teeth", None),
    ("tongue", "explorer_tongue", None),
]
DROP_AT_LOD2 = ("explorer_teeth", "explorer_tongue")


def piece_of(obj):
    name = obj.name.lower()
    for key, material, treat in PIECES:
        if key in name:
            return material, treat
    return None, None


# ----- Texture helpers (numpy on Blender images) -----

def load_pixels(path):
    img = bpy.data.images.load(path, check_existing=True)
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    return px.reshape(h, w, 4), img


def save_pixels(px, name, colorspace="sRGB"):
    h, w = px.shape[:2]
    if max(w, h) > MAX_TEX:                       # Halve big maps until they fit.
        step = int(math.ceil(max(w, h) / MAX_TEX))
        px = px[::step, ::step]
        h, w = px.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.colorspace_settings.name = colorspace
    img.pixels.foreach_set(np.ascontiguousarray(px, dtype=np.float32).ravel())
    path = os.path.join(TEX_OUT, name + ".png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return path


def mottled(rgb, size=1024, seed=1):
    # Soft value noise at a few scales: worn felt or leather.
    rng = np.random.default_rng(seed)
    total = np.zeros((size, size), np.float32)
    for cells, weight in ((8, 0.45), (32, 0.3), (128, 0.17), (512, 0.08)):
        grid = rng.random((cells + 1, cells + 1)).astype(np.float32)
        x = np.linspace(0, cells, size, endpoint=False)
        i = x.astype(int)
        f = x - i
        f = f * f * (3 - 2 * f)
        a = grid[i][:, i] * (1 - f)[None, :] + grid[i][:, i + 1] * f[None, :]
        b = grid[i + 1][:, i] * (1 - f)[None, :] + grid[i + 1][:, i + 1] * f[None, :]
        total += (a * (1 - f)[:, None] + b * f[:, None]) * weight
    shade = 0.6 + 0.9 * total
    px = np.ones((size, size, 4), np.float32)
    for c in range(3):
        px[..., c] = np.clip(rgb[c] * shade, 0, 1)
    return px


def first_image(mat, words):
    # Looks through the material and any node groups inside it (the MakeHuman skin uses groups).
    if not (mat and mat.use_nodes):
        return None
    trees, seen = [mat.node_tree], set()
    while trees:
        tree = trees.pop(0)
        if tree in seen:
            continue
        seen.add(tree)
        for n in tree.nodes:
            if n.type == "TEX_IMAGE" and n.image and any(w in n.image.name.lower() for w in words):
                return bpy.path.abspath(n.image.filepath)
            if n.type == "GROUP" and n.node_tree:
                trees.append(n.node_tree)
    return None


def write_textures(mat, game_name, treat):
    """Writes <game_name>_albedo.png (and _normal.png) for one material."""
    colour = first_image(mat, ("diffuse", "dif", "_eye", "teeth", "tongue", "eyebrow", "eyelash", "short"))
    normal = first_image(mat, ("normal", "nrm"))
    kind = treat[0] if treat else None
    if kind in ("felt", "leather"):
        save_pixels(mottled(treat[1], seed=3 if kind == "felt" else 7), game_name + "_albedo")
        normal = None if kind == "felt" else normal
    elif kind == "eyes":
        px, _ = load_pixels(os.path.join(MPFB_DATA, "eyes", "materials", "brown_eye.png"))
        save_pixels(px, game_name + "_albedo")
    elif colour:
        px, _ = load_pixels(colour)
        if kind == "tint":
            grey = (px[..., 0] * 0.3 + px[..., 1] * 0.59 + px[..., 2] * 0.11)[..., None]
            rgb = px[..., :3] * 0.15 + grey * 0.85           # Keep 15% of the original colour.
            px[..., :3] = np.clip(rgb * np.array(treat[1], np.float32), 0, 1)
        elif kind == "skin":
            px[..., :3] = px[..., :3] * np.array(treat[1], np.float32)
        ao = first_image(mat, ("_ao",))
        if ao and os.path.exists(ao):                      # Bake the folds' shading into the colour.
            ao_px, _ = load_pixels(ao)
            if ao_px.shape == px.shape:
                px[..., :3] *= 0.35 + 0.65 * ao_px[..., :1]
        save_pixels(px, game_name + "_albedo")
    if normal and os.path.exists(normal):
        px, _ = load_pixels(normal)
        save_pixels(px, game_name + "_normal", "Non-Color")
    # Replace the Blender material with a plain one carrying the game's name.
    m = bpy.data.materials.get(game_name) or bpy.data.materials.new(game_name)
    return m


# ----- Scene clean-up -----

for o in list(bpy.data.objects):
    if o.type in ("LIGHT", "CAMERA") or (o.type == "MESH" and o.parent is None):
        bpy.data.objects.remove(o, do_unlink=True)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for pb in rig.pose.bones:
    pb.matrix_basis.identity()
rig.name = "Explorer"
rig.data.name = "Explorer"

# ----- Moves -----
made = retarget.bake_all(rig)

# ----- Materials and textures -----
originals = [o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig]
done = {}
for o in originals:
    game_name, treat = piece_of(o)
    if game_name is None:
        print("SKIP", o.name)
        bpy.data.objects.remove(o, do_unlink=True)
        continue
    if game_name not in done:
        done[game_name] = write_textures(o.material_slots[0].material, game_name, treat)
    o.data.materials.clear()
    o.data.materials.append(done[game_name])
originals = [o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig]


# ----- Levels of detail -----

def bake_mesh(o, subdiv):
    """A copy of o with shape keys and every modifier but the armature applied."""
    c = o.copy()
    c.data = o.data.copy()
    bpy.context.scene.collection.objects.link(c)
    if c.data.shape_keys:
        bpy.context.view_layer.objects.active = c
        c.shape_key_add(name="final", from_mix=True)
        keys = c.data.shape_keys.key_blocks
        final = c.data.vertices
        co = np.empty(len(final) * 3, np.float32)
        keys["final"].data.foreach_get("co", co)
        for k in list(keys):
            c.shape_key_remove(k)
        c.data.vertices.foreach_set("co", co)
    for m in list(c.modifiers):
        if m.type == "ARMATURE":
            continue
        if m.type == "SUBSURF":
            if subdiv == 0:
                c.modifiers.remove(m)
                continue
            m.levels = subdiv
        bpy.context.view_layer.objects.active = c
        bpy.ops.object.modifier_apply(modifier=m.name)
    return c


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active
    j.name = name
    j.data.name = name
    return j


def decimate(o, ratio):
    bpy.context.view_layer.objects.active = o
    m = o.modifiers.new("reduce", "DECIMATE")
    m.ratio = ratio
    m.use_collapse_triangulate = True
    bpy.ops.object.modifier_move_to_index(modifier="reduce", index=0)
    bpy.ops.object.modifier_apply(modifier="reduce")


lods = []
for level, (subdiv, ratio, drop) in enumerate([(1, 1.0, False), (0, 1.0, False), (0, 0.35, True), (0, 0.12, True)]):
    parts = []
    for o in originals:
        if drop and o.data.materials[0].name in DROP_AT_LOD2:
            continue
        if level == 3 and o.data.materials[0].name in ("explorer_lashes",):
            continue
        parts.append(bake_mesh(o, subdiv))
    mesh = join(parts, "Explorer_LOD%d" % level)
    if ratio < 1.0:
        decimate(mesh, ratio)
    # Keep only the armature modifier, pointing at the rig.
    for m in mesh.modifiers:
        if m.type == "ARMATURE":
            m.object = rig
    mesh.parent = rig
    tris = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
    print("LOD%d %d triangles" % (level, tris))
    lods.append(mesh)
for o in originals:
    bpy.data.objects.remove(o, do_unlink=True)

# ----- Export -----
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
for m in lods:
    m.select_set(True)
# Each action needs to be playable on the rig for the FBX bake.
for a in bpy.data.actions:
    a.use_fake_user = True
bpy.ops.export_scene.fbx(
    filepath=FBX_OUT, use_selection=True, object_types={"ARMATURE", "MESH"},
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    add_leaf_bones=False, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, primary_bone_axis="Y", secondary_bone_axis="X",
    use_armature_deform_only=True, mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="STRIP")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews", "explorer_export.blend"))
print("EXPORTED", FBX_OUT, len(made), "moves")
