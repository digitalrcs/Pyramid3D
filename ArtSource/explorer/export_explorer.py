# export_explorer.py
# Turns a built Oklahoma Smith (.blend from build_explorer.py) into the game's
# animated explorer:
#
#   blender -b <look>.blend --python export_explorer.py -- \
#       --ual <library.fbx> --mpfb-data <data> --stage <new folder>
#
# Writes Models/anim_explorer.fbx and Textures/Explorer/ under the staging
# folder. explorer.json is written only after a successful FBX round trip.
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

import argparse
import hashlib
import json
from pathlib import Path
from satchel import build_satchel

cli = argparse.ArgumentParser()
cli.add_argument("--stage", type=Path, required=True)
cli.add_argument("--ual", type=Path, required=True)
cli.add_argument("--mpfb-data", type=Path, required=True)
cli.add_argument("--save-blend", action="store_true")
args = cli.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
if not bpy.app.background or not bpy.data.filepath:
    raise ValueError("Run Blender in background with the original character .blend file.")
stage = args.stage.resolve()
if stage.exists() or any(p.name.lower() == "assets" for p in (stage, *stage.parents)):
    raise ValueError("Use a new staging directory outside Unity's Assets tree.")
ual = args.ual.resolve(strict=True)
if not ual.is_file() or ual.suffix.lower() != ".fbx":
    raise ValueError("Expected the Unity version of the Universal Animation Library (.fbx).")
MPFB_DATA = args.mpfb_data.resolve(strict=True)
eye = MPFB_DATA / "eyes/materials/brown_eye.png"
if not eye.is_file():
    raise ValueError("Missing " + str(eye))
TEX_OUT = stage / "Textures" / "Explorer"
FBX_OUT = str(stage / "Models" / "anim_explorer.fbx")
source = Path(bpy.data.filepath)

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
    if w < 1 or h < 1:
        raise ValueError("Unreadable texture " + str(path))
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
    if not (mat and mat.node_tree):
        return None
    trees, seen = [mat.node_tree], set()
    while trees:
        tree = trees.pop(0)
        if tree in seen:
            continue
        seen.add(tree)
        for n in tree.nodes:
            if n.type == "TEX_IMAGE" and n.image and any(w in n.image.name.lower() for w in words):
                # Resolve original MPFB files also when a preview changes machines.
                path = Path(bpy.path.abspath(n.image.filepath))
                parts = str(path).replace("\\", "/").split("/")
                for i in range(len(parts) - 2, -1, -1):
                    if parts[i].lower() == "data" and i and parts[i-1].lower() == "mpfb":
                        rel = parts[i+1:]
                        if ".." not in rel:
                            path = MPFB_DATA.joinpath(*rel)
                        break
                if not path.is_file():
                    raise ValueError("Missing material image " + path.name)
                return str(path)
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
rig, = [o for o in bpy.data.objects if o.type == "ARMATURE"]
for pb in rig.pose.bones:
    pb.matrix_basis.identity()
rig.name = "Explorer"
rig.data.name = "Explorer"

bpy.context.view_layer.update()
def parts():
    return [o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig]

# Early preview .blends predate the leather bag. Fit the same two pieces
# used by build_explorer, after removing the preview shoulder pose.
def check_pack():
    return tuple(sum(1 for o in parts() if token in o.name.lower()) for token in ("satchel", "strap"))

if check_pack() == (0, 0):
    build_satchel()
if check_pack() != (1, 1):
    raise ValueError("The explorer needs exactly one satchel and one strap.")

originals = parts()
expected = {mat for key, mat, _ in PIECES if mat != "explorer_jacket"}
found = {piece_of(o)[0] for o in originals}
if "explorer_jacket" in found:
    expected.remove("explorer_clothes")
    expected.add("explorer_jacket")
if found != expected:
    raise ValueError(f"Missing materials {expected-found}, unexpected {found-expected}")
if any(not o.material_slots or not o.material_slots[0].material for o in originals):
    raise ValueError("One or more meshes lack a source material.")

made = retarget.bake_all(rig, ual)
if set(dict(made)) != set(retarget.CLIPS):
    raise ValueError("Incomplete animation set")
stage.mkdir(parents=True, exist_ok=False)
TEX_OUT.mkdir(parents=True)
Path(FBX_OUT).parent.mkdir()
done = {}
for o in originals:
    game_name, treat = piece_of(o)
    if game_name not in done:
        done[game_name] = write_textures(o.material_slots[0].material, game_name, treat)
    o.data.materials.clear()
    o.data.materials.append(done[game_name])
for mat in expected:
    if not (TEX_OUT / (mat + "_albedo.png")).is_file():
        raise ValueError("No albedo written for " + mat)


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
        # Keep skinning for runtime. Apply topology in rest space before the armature.
        bpy.ops.object.modifier_move_to_index(modifier=m.name, index=0)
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
if args.save_blend:
    bpy.ops.wm.save_as_mainfile(filepath=str(stage / "explorer_export.blend"), copy=True)

# Check the file Unity will actually see. A successful FBX writer alone
# doesn't prove the exported takes, weighted fingers or LOD materials exist.
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX_OUT)
exported, = [o for o in bpy.data.objects if o.type == "ARMATURE"]
clips = {a.name.split("|")[-1] for a in bpy.data.actions}
if len(bpy.data.actions) != len(retarget.CLIPS) or clips != set(retarget.CLIPS):
    raise ValueError(f"Clip mismatch after FBX import: {clips ^ set(retarget.CLIPS)}")
if any(a.frame_range[1] <= a.frame_range[0] for a in bpy.data.actions):
    raise ValueError("Empty animation after FBX import")
need = set(retarget.BONES.values())
if need - set(exported.data.bones.keys()):
    raise ValueError("Missing joints after FBX import")
counts = []
for level in range(4):
    obj = bpy.data.objects["Explorer_LOD%d" % level]
    want = expected - (set(DROP_AT_LOD2) if level >= 2 else set())
    if level == 3:
        want.discard("explorer_lashes")
    actual = {obj.material_slots[f.material_index].material.name for f in obj.data.polygons}
    if want != actual or obj.find_armature() != exported:
        raise ValueError(f"LOD {level} material or rig mismatch: {want ^ actual}")
    if level == 0:
        weighted = {obj.vertex_groups[g.group].name for v in obj.data.vertices for g in v.groups if g.weight > 0}
        missing = {b for b in need if b.startswith(("hand_", "thumb_", "index_", "middle_", "ring_", "pinky_"))} - weighted
        if missing:
            raise ValueError(f"Unweighted hand joints: {missing}")
    count = sum(len(p.vertices)-2 for p in obj.data.polygons)
    if count < 500 or counts and count >= counts[-1]:
        raise ValueError("Invalid LOD triangle count")
    counts.append(count)

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

manifest = {"source": sha(source), "animation_library": sha(ual), "blender": bpy.app.version_string,
            "materials": sorted(expected), "clips": dict(made), "fps": retarget.FPS, "triangles": counts,
            "outputs": {p.relative_to(stage).as_posix(): sha(p)
                        for p in [Path(FBX_OUT), *sorted(TEX_OUT.glob("*.png"))]}}
(stage / "explorer.json").write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8")
print("VERIFIED", FBX_OUT, len(made), "moves,", counts, "triangles per LOD")
