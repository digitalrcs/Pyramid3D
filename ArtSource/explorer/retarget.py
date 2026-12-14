# retarget.py
# Copies the Quaternius Universal Animation Library (CC0) moves onto the
# MakeHuman "game_engine" rig of Oklahoma Smith and names them the way the game
# expects (idle, walk, run, attack_light ...).
#
# Used as a module by export_explorer.py:  retarget.bake_all(target_rig, source_path)
#
# How it works
# - For every bone pair, the target bone's armature-space rotation follows the
#   source bone's change from its own reference pose:
#       R_target = R_source(frame) * R_source(ref)^-1 * R_target(ref)
# - The rigs rest in different poses (T-pose and A-pose), so R_target(ref) is
#   the target's rest rotation turned (shortest arc) so the bone points the same
#   way as the source bone at rest. That keeps arms down where they should be.
# - Rotations are turned into pose-bone local values by hand (parent to child),
#   so no scene updates are needed per bone.
# - The hips move by the source hips' offset, scaled by leg length.

import math
import bpy
from mathutils import Matrix, Vector, Quaternion

BONES = {
    "DEF-hips": "pelvis", "DEF-spine.001": "spine_01", "DEF-spine.002": "spine_02", "DEF-spine.003": "spine_03",
    "DEF-neck": "neck_01", "DEF-head": "head",
    "DEF-thigh.L": "thigh_l", "DEF-shin.L": "calf_l", "DEF-foot.L": "foot_l", "DEF-toe.L": "ball_l",
    "DEF-thigh.R": "thigh_r", "DEF-shin.R": "calf_r", "DEF-foot.R": "foot_r", "DEF-toe.R": "ball_r",
}
for s, t in (("L", "l"), ("R", "r")):
    BONES.update({
        "DEF-shoulder." + s: "clavicle_" + t, "DEF-upper_arm." + s: "upperarm_" + t,
        "DEF-forearm." + s: "lowerarm_" + t, "DEF-hand." + s: "hand_" + t,
    })
    for f, g in (("f_index", "index"), ("f_middle", "middle"), ("f_ring", "ring"), ("f_pinky", "pinky"), ("thumb", "thumb")):
        for i in (1, 2, 3):
            BONES["DEF-%s.0%d.%s" % (f, i, s)] = "%s_0%d_%s" % (g, i, t)

# Game clip name: (source action, first frame, last frame or None, seconds in game or None, loop)
# A seconds value re-times the move (the game's swings are quicker than the library's).
CLIPS = {
    "idle":         ("Idle_Loop", 0, None, None, True),
    "walk":         ("Walk_Loop", 0, None, None, True),
    "run":          ("Jog_Fwd_Loop", 0, None, None, True),
    "sprint":       ("Sprint_Loop", 0, None, None, True),
    "attack_light": ("Sword_Attack", 0, 30, 0.45, False),
    "attack_heavy": ("Sword_Attack", 0, None, 0.85, False),
    "thrust":       ("Punch_Jab", 0, None, 0.5, False),
    "block":        ("Punch_Enter", 0, None, 0.3, False),
    "dodge":        ("Roll", 0, None, 0.6, False),
    "bow_draw":     ("Pistol_Aim_Neutral", 0, None, 0.3, False),
    "bow_release":  ("Pistol_Shoot", 0, None, 0.35, False),
    "throw":        ("Spell_Simple_Shoot", 0, None, 0.6, False),
    "hit":          ("Hit_Chest", 0, None, 0.35, False),
    "death":        ("Death01", 0, None, 1.8, False),
    "use":          ("Interact", 0, None, 0.8, False),
    "pickup":       ("PickUp_Table", 0, None, None, False),
    "swim":         ("Swim_Fwd_Loop", 0, None, None, True),
    "swim_idle":    ("Swim_Idle_Loop", 0, None, None, True),
    "jump":         ("Jump_Start", 0, None, None, False),
    "torch_idle":   ("Idle_Torch_Loop", 0, None, None, True),
    "crouch_idle":  ("Crouch_Idle_Loop", 0, None, None, True),
    "crouch_walk":  ("Crouch_Fwd_Loop", 0, None, None, True),
    "pistol_idle":  ("Pistol_Idle_Loop", 0, None, None, True),
    "pistol_shoot": ("Pistol_Shoot", 0, None, None, False),
}
FPS = 30

# The next bone down each chain, used to find which way a bone points.
CHAIN = {"spine_01": "spine_02", "spine_02": "spine_03", "spine_03": "neck_01", "neck_01": "head",
         "thigh_l": "calf_l", "calf_l": "foot_l", "foot_l": "ball_l",
         "thigh_r": "calf_r", "calf_r": "foot_r", "foot_r": "ball_r"}
for t in ("l", "r"):
    CHAIN.update({"clavicle_" + t: "upperarm_" + t, "upperarm_" + t: "lowerarm_" + t,
                  "lowerarm_" + t: "hand_" + t, "hand_" + t: "middle_01_" + t})
    for g in ("index", "middle", "ring", "pinky", "thumb"):
        CHAIN["%s_01_%s" % (g, t)] = "%s_02_%s" % (g, t)
        CHAIN["%s_02_%s" % (g, t)] = "%s_03_%s" % (g, t)


def load_source(path):
    before = set(bpy.data.objects)
    if bpy.data.actions:
        raise ValueError("Open the unanimated MPFB preview in a fresh background session.")
    bpy.ops.import_scene.fbx(filepath=str(path))
    new = [o for o in bpy.data.objects if o not in before]
    rigs = [o for o in new if o.type == "ARMATURE"]
    if len(rigs) != 1:
        raise ValueError("The animation file must contain one skeleton.")
    rig = rigs[0]
    for o in new:
        if o.type == "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    actions = {}
    for a in bpy.data.actions:
        key = a.name.split("|")[-1]
        if key in actions:
            raise ValueError("Ambiguous source action " + key)
        actions[key] = a
    absent = sorted({c[0] for c in CLIPS.values()} - actions.keys())
    if absent:
        raise ValueError("Missing animation clips: " + ", ".join(absent))
    return rig, actions


def world_rot(obj, mat):
    return (obj.matrix_world.to_3x3() @ mat.to_3x3()).to_quaternion()


# The library's rig faces +Y and Oklahoma faces -Y. Every source rotation, direction
# and position is turned half a circle about the vertical so the two rigs agree.
# (The library's actions key the rig object's own transform, so the object itself
# cannot simply be turned.)
TURN = Quaternion((0, 0, 1), math.pi)


def src_rot(obj, mat):
    return TURN @ world_rot(obj, mat)


def src_pos(obj, local_point):
    return TURN @ (obj.matrix_world @ local_point)


def bake_all(target, source_path):
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1
    source, actions = load_source(source_path)
    for arm, names in ((target, BONES.values()), (source, BONES.keys())):
        absent = sorted(set(names) - set(arm.data.bones.keys()))
        if absent:
            raise ValueError("Missing bones on " + arm.name + ": " + ", ".join(absent))
    if source.animation_data is None:
        source.animation_data_create()

    # Reference rotations at rest (world space).
    src_ref, tgt_ref = {}, {}
    for s, t in BONES.items():
        sb, tb = source.data.bones.get(s), target.data.bones.get(t)
        rs = src_rot(source, sb.matrix_local)
        rt = world_rot(target, tb.matrix_local)
        # Turn the target rest so the bone points like the source rest bone. FBX bones
        # have no real tails, so a bone's direction is taken from its head to the head
        # of the next bone down the chain (bones at the end of a chain are left as they are).
        align = Quaternion()
        nxt = CHAIN.get(t)
        inv = {v: k for k, v in BONES.items()}
        if nxt and inv.get(nxt) in source.data.bones and nxt in target.data.bones:
            sdir = src_pos(source, source.data.bones[inv[nxt]].head_local) - src_pos(source, sb.head_local)
            tdir = target.matrix_world.to_3x3() @ (target.data.bones[nxt].head_local - tb.head_local)
            if sdir.length > 1e-5 and tdir.length > 1e-5:
                align = tdir.normalized().rotation_difference(sdir.normalized())
        src_ref[s] = rs
        tgt_ref[t] = align @ rt

    # Leg lengths for the hips movement.
    def leg(rig, thigh, shin):
        a, b = rig.data.bones[thigh], rig.data.bones[shin]
        return (a.tail_local - a.head_local).length + (b.tail_local - b.head_local).length
    scale = (leg(target, "thigh_l", "calf_l") * target.matrix_world.to_scale().x) / \
            (leg(source, "DEF-thigh.L", "DEF-shin.L") * source.matrix_world.to_scale().x)
    src_hips_rest = src_pos(source, source.data.bones["DEF-hips"].head_local)

    # Target bones in parent-first order.
    order = []
    def walk(b):
        order.append(b)
        for c in b.children:
            walk(c)
    for b in target.data.bones:
        if b.parent is None:
            walk(b)
    pairs = {t: s for s, t in BONES.items() if s in src_ref and t in tgt_ref}

    tgt_world3 = target.matrix_world.to_3x3()
    tgt_world3_inv = tgt_world3.inverted()
    if target.animation_data is None:
        target.animation_data_create()
    made = []

    for clip, (src_name, first, last, seconds, loop) in CLIPS.items():
        act_src = actions[src_name]
        source.animation_data.action = act_src
        if hasattr(source.animation_data, "action_slot") and act_src.slots:
            source.animation_data.action_slot = act_src.slots[0]
        lo, hi = int(act_src.frame_range[0]) + first, int(act_src.frame_range[1]) if last is None else int(act_src.frame_range[0]) + last
        src_len = hi - lo
        if src_len < 1 or hi > act_src.frame_range[1]:
            raise ValueError(f"{src_name} has no usable animation for {clip} ({lo}..{hi}).")
        out_frames = max(2, round(seconds * FPS)) if seconds else src_len
        act = bpy.data.actions.new(clip)
        act.use_fake_user = True
        target.animation_data.action = act
        for pb in target.pose.bones:
            pb.rotation_mode = "QUATERNION"
        previous = {}
        for f in range(out_frames + 1):
            sf = lo + src_len * f / out_frames
            scene.frame_set(int(math.floor(sf)), subframe=sf - math.floor(sf))
            arm = {}   # target bone name -> desired armature-space 4x4
            for b in order:
                pb = target.pose.bones[b.name]
                parent = b.parent
                rest_rel = (parent.matrix_local.inverted() @ b.matrix_local) if parent else b.matrix_local
                parent_arm = arm[parent.name] if parent else Matrix.Identity(4)
                default = parent_arm @ rest_rel           # Where the bone sits with no pose of its own.
                s = pairs.get(b.name)
                if s is not None:
                    rs = src_rot(source, source.pose.bones[s].matrix)
                    want_world = rs @ src_ref[s].inverted() @ tgt_ref[b.name]
                    want = (tgt_world3_inv @ want_world.to_matrix()).to_4x4()
                    want.translation = default.translation
                    if b.name == "pelvis":
                        now = src_pos(source, source.pose.bones["DEF-hips"].head)
                        offset = tgt_world3_inv @ ((now - src_hips_rest) * scale)
                        want.translation = default.translation + offset
                else:
                    want = default
                arm[b.name] = want
                basis = rest_rel.inverted() @ parent_arm.inverted() @ want
                loc, rot, _ = basis.decompose()
                # Keep adjacent samples on the same quaternion hemisphere.
                if b.name in previous and rot.dot(previous[b.name]) < 0:
                    rot.negate()
                previous[b.name] = rot.copy()
                pb.rotation_quaternion = rot
                pb.location = loc if b.name == "pelvis" else Vector()
                pb.keyframe_insert("rotation_quaternion", frame=f)
                if b.name == "pelvis":
                    pb.keyframe_insert("location", frame=f)
        made.append((clip, out_frames))
        print("CLIP %-13s from %-20s %3d frames%s" % (clip, src_name, out_frames, " loop" if loop else ""))

    target.animation_data.action = None
    for pb in target.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.data.objects.remove(source, do_unlink=True)
    for a in actions.values():
        bpy.data.actions.remove(a)
    return made
