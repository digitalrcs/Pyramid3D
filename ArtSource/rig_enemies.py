# rig_enemies.py
# Rigs and animates the enemy characters (Mummy, Anubis, tomb guardian) and exports each one as a
# single skinned FBX with all of its animations into Assets/Resources/Models. Run it from the
# Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/rig_enemies.py               (all three)
#   blender -b --factory-startup --python ArtSource/rig_enemies.py -- mummy      (just one)
#
# How it works:
# 1. The existing builders (build_characters.build_mummy / build_anubis, build_models_v2.build_guardian)
#    make the six body parts. Their export() is swapped for a function that keeps the objects, and
#    their join() is wrapped so every small piece is tagged with a vertex group "sub_<piece>"; that is
#    how we later find the belt panel, the kilt, the weapon and so on inside the merged mesh.
# 2. The six parts are joined into one mesh, an armature "Rig" is built from the joint positions,
#    and the mesh is skinned with Blender's automatic weights. Each vertex is then only allowed to
#    keep weights for the bones of the part it came from (so an arm never pulls the torso), weapons
#    and belts are made rigid, and the cloth (Mummy panel, Anubis kilt, guardian tassets) gets its
#    own bones.
# 3. The cloth bones are animated from the thighs every frame: the front cloth swings forward as far
#    as the most forward thigh, so a leg never passes through it.
# 4. Animations are written as functions of time. Each pose is a dict of bone -> (x, y, z) rotation
#    in degrees about the armature's axes (X pitch, Y roll, Z yaw), relative to the parent bone, plus
#    a hips offset and foot targets. Feet are placed with a small two-bone leg solver, so they stay
#    planted and do not slide through the floor.
#
# Axis reminders (Blender): the character faces -Y, Z is up, .L bones are on the -X side.
# Rotation signs: +X tips a bone that points down toward the back (+Y) and a bone that points up
# toward the front, so a thigh swinging forward is negative X and a spine bowing forward is positive X.
# +Y on a downward bone moves it toward -X (so it lifts .L arms out sideways, .R arms need -Y).
# +Z turns the front toward +X.

import math
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
from mathutils import Euler, Quaternion, Vector
from mathutils.bvhtree import BVHTree

import build_models
import build_characters
import build_models_v2

FPS = 30
OUT = build_models.OUT
TAU = 2 * math.pi
sin, cos = math.sin, math.cos

BODY = ["root", "hips", "spine", "chest", "neck", "head",
        "upperarm.L", "forearm.L", "hand.L", "upperarm.R", "forearm.R", "hand.R",
        "thigh.L", "shin.L", "foot.L", "thigh.R", "shin.R", "foot.R"]


# ----- Hooking into the builders -----

CAPTURED = []


def capture_export(filename, objects):
    """Stands in for build_models.export: keeps the finished parts instead of writing an FBX."""
    CAPTURED[:] = list(objects)
    print("Captured", filename, [o.name for o in objects])


ORIGINAL_JOIN = build_models.join


def tagged_join(name, objects, pivot=(0, 0, 0)):
    """build_models.join, but first tags each piece with a vertex group named after it."""
    for obj in objects:
        if obj.type == "MESH":
            group = obj.vertex_groups.new(name="sub_" + obj.name)
            group.add(range(len(obj.data.vertices)), 1.0, "REPLACE")
    return ORIGINAL_JOIN(name, objects, pivot)


for module in (build_models, build_characters, build_models_v2):
    module.join = tagged_join
    module.export = capture_export


# ----- Small helpers -----

def clamp(x, lo=0.0, hi=1.0):
    return max(lo, min(hi, x))


def smooth(s):
    s = clamp(s)
    return s * s * (3 - 2 * s)


EASE = {"io": smooth, "lin": lambda s: s, "in": lambda s: s * s, "out": lambda s: 1 - (1 - s) * (1 - s),
        "in3": lambda s: s * s * s}


def rot2(v, deg):
    """Rotates a 2D (y, z) vector by deg degrees about X (same sign as a Blender X rotation)."""
    a = math.radians(deg)
    return Vector((v.x * cos(a) - v.y * sin(a), v.x * sin(a) + v.y * cos(a)))


def ang(v):
    return math.degrees(math.atan2(v.y, v.x))


def yz(v):
    return Vector((v[1], v[2]))


def lerp_pose(a, b, s):
    out = {}
    for k in set(a) | set(b):
        va, vb = a.get(k), b.get(k)
        if va is None:
            va = tuple(0.0 for _ in vb)
        if vb is None:
            vb = tuple(0.0 for _ in va)
        out[k] = tuple(x + (y - x) * s for x, y in zip(va, vb))
    return out


def add(a, b, scale=1.0):
    """Pose a plus pose b (b scaled)."""
    out = dict(a)
    for k, vb in b.items():
        va = out.get(k, tuple(0.0 for _ in vb))
        out[k] = tuple(x + y * scale for x, y in zip(va, vb))
    return out


def P(base, changes):
    """A copy of pose 'base' with some entries replaced."""
    out = dict(base)
    out.update(changes)
    return out


def keyed(t, keys):
    """Pose at time t from a list of (time, pose, ease) key poses. The ease applies to the segment
    that ends at that key."""
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, p0, _), (t1, p1, ease) in zip(keys, keys[1:]):
        if t <= t1:
            return lerp_pose(p0, p1, EASE[ease]((t - t0) / (t1 - t0)))
    return keys[-1][1]


def tremble(t, amount, bones, speed=23.0):
    """Small fast shakes (for the roar)."""
    out = {}
    for i, b in enumerate(bones):
        out[b] = (amount * sin(speed * t + i * 1.7), amount * 0.7 * sin(speed * 1.3 * t + i), amount * 0.5 * sin(speed * 0.8 * t + i * 2.3))
    return out


def foot_cycle(phase, A, lift, stance, strike=-12.0, toeoff=22.0, drag=False):
    """One foot's walk cycle as an IK target (dx, dy, dz, foot pitch). The foot is planted and slides
    back from -A (front) to +A during the stance, then lifts and swings forward."""
    p = phase % 1.0
    if p < stance:
        s = p / stance
        dy = -A + 2 * A * s
        pitch = strike * (1 - s / 0.2) if s < 0.2 else 0.0
        if s > 0.65:
            pitch = toeoff * ((s - 0.65) / 0.35) ** 2
        return (0.0, dy, 0.0, pitch)
    s = (p - stance) / (1 - stance)
    dy = A - 2 * A * smooth(s)
    dz = lift * sin(math.pi * s) * (1.0 if drag else (0.6 + 0.4 * sin(math.pi * s)))
    if drag:
        # The dragged foot stays pointed down so its toes scrape along the floor.
        pitch = toeoff + (strike - toeoff) * smooth((s - 0.65) / 0.35)
    else:
        pitch = toeoff + (strike - toeoff) * smooth(s)
    return (0.0, dy, dz, pitch)


# ----- Characters: joint positions (taken from the builders) -----

def side(x, v):
    return Vector((v[0] * x, v[1], v[2]))


def mirror_joints(J, table):
    for s, x in (("L", -1), ("R", 1)):
        for name, v in table.items():
            J[name + "." + s] = side(x, v)


def mummy_joints():
    J = {"hips": Vector((0, 0.01, 0.95)), "spine": Vector((0, 0.012, 1.10)), "chest": Vector((0, 0.005, 1.33)),
         "neck": Vector((0, -0.035, 1.64)), "head": Vector((0, -0.055, 1.78)), "head_end": Vector((0, -0.065, 2.05))}
    mirror_joints(J, {"shoulder": (0.31, 0, 1.53), "elbow": (0.355, 0.02, 1.25), "wrist": (0.41, -0.015, 1.0),
                      "hip": (0.12, 0, 0.95), "knee": (0.13, -0.02, 0.5), "ankle": (0.13, 0.012, 0.085),
                      "toe": (0.135, -0.15, 0.03), "toetip": (0.135, -0.205, 0.004), "heel": (0.13, 0.085, 0.004)})
    for s in "LR":
        J["hand_end." + s] = J["wrist." + s] + (J["wrist." + s] - J["elbow." + s]).normalized() * 0.17
    return J


def anubis_joints():
    J = {"hips": Vector((0, 0, 1.25)), "spine": Vector((0, 0, 1.42)), "chest": Vector((0, 0.003, 1.68)),
         "neck": Vector((0, -0.01, 2.12)), "head": Vector((0, 0.0, 2.28)), "head_end": Vector((0, 0.0, 2.62))}
    mirror_joints(J, {"shoulder": (0.44, 0, 1.98), "hip": (0.17, 0, 1.25), "knee": (0.18, -0.025, 0.69),
                      "ankle": (0.18, 0.01, 0.1), "toe": (0.185, -0.17, 0.04), "toetip": (0.185, -0.29, 0.02),
                      "heel": (0.18, 0.11, 0.0)})
    J["elbow.R"], J["wrist.R"] = Vector((0.5, 0.05, 1.53)), Vector((0.53, -0.36, 1.49))
    J["elbow.L"], J["wrist.L"] = Vector((-0.5, 0.03, 1.5)), Vector((-0.53, -0.05, 1.1))
    for s in "LR":
        J["hand_end." + s] = J["wrist." + s] + (J["wrist." + s] - J["elbow." + s]).normalized() * 0.2
    return J


def guardian_joints():
    J = {"hips": Vector((0, 0, 1.0)), "spine": Vector((0, 0, 1.18)), "chest": Vector((0, 0, 1.40)),
         "neck": Vector((0, 0.01, 1.72)), "head": Vector((0, 0.02, 1.84)), "head_end": Vector((0, 0.0, 2.15))}
    mirror_joints(J, {"shoulder": (0.37, 0, 1.62), "elbow": (0.36, -0.32, 1.58), "wrist": (0.344, -0.6, 1.548),
                      "hand_end": (0.338, -0.73, 1.535), "hip": (0.14, 0, 1.0), "knee": (0.15, 0, 0.53),
                      "ankle": (0.15, 0, 0.09), "toe": (0.15, -0.15, 0.03), "toetip": (0.15, -0.21, 0.002),
                      "heel": (0.15, 0.07, 0.002)})
    return J


# ----- Building the mesh and the armature -----

def build_mesh(builder, name):
    """Runs a builder, then joins its six parts into one mesh object, keeping the materials."""
    CAPTURED.clear()
    builder()
    parts = list(CAPTURED)
    for obj in parts:
        group = obj.vertex_groups.new(name="part_" + obj.name)
        group.add(range(len(obj.data.vertices)), 1.0, "REPLACE")
    build_models.select_only(parts)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    mesh = bpy.context.view_layer.objects.active
    mesh.name = name
    mesh.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    build_characters.creature_uv(mesh)       # Version 2.8: skin, bone and fur textures in metres.
    print("  %s: %d vertices, %d triangles" % (name, len(mesh.data.vertices), build_characters.triangles([mesh])))
    return mesh


def make_rig(J, extra_bones):
    """Creates the armature object "Rig". extra_bones: list of (name, head, tail, parent)."""
    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    build_models.select_only([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.edit_bones

    def bone(name, head, tail, parent=None):
        b = eb.new(name)
        b.head, b.tail = Vector(head), Vector(tail)
        d = (b.tail - b.head).normalized()
        b.align_roll(Vector((0, 0, 1)) if abs(d.y) > 0.7 else Vector((0, -1, 0)))
        if parent:
            b.parent = eb[parent]
            b.use_connect = (eb[parent].tail - b.head).length < 1e-5
        return b

    bone("root", (0, 0, 0), (0, 0, 0.25))
    bone("hips", J["hips"], J["spine"], "root")
    bone("spine", J["spine"], J["chest"], "hips")
    bone("chest", J["chest"], J["neck"], "spine")
    bone("neck", J["neck"], J["head"], "chest")
    bone("head", J["head"], J["head_end"], "neck")
    for s in "LR":
        bone("upperarm." + s, J["shoulder." + s], J["elbow." + s], "chest")
        bone("forearm." + s, J["elbow." + s], J["wrist." + s], "upperarm." + s)
        bone("hand." + s, J["wrist." + s], J["hand_end." + s], "forearm." + s)
        bone("thigh." + s, J["hip." + s], J["knee." + s], "hips")
        bone("shin." + s, J["knee." + s], J["ankle." + s], "thigh." + s)
        bone("foot." + s, J["ankle." + s], J["toe." + s], "shin." + s)
    for name, head, tail, parent in extra_bones:
        bone(name, head, tail, parent)
    bpy.ops.object.mode_set(mode="OBJECT")
    arm.bones["root"].use_deform = False
    return rig


# ----- Skinning -----

def base_name(group_name):
    """sub_Panel3.001 -> Panel3"""
    return re.sub(r"\.\d+$", "", group_name[4:])


def segment_distance(p, a, b):
    ab = b - a
    t = clamp((p - a).dot(ab) / max(ab.length_squared, 1e-9))
    return (a + ab * t - p).length


def heat_weights(mesh, rig, indices):
    """Blender's automatic (bone heat) weights for a subset of the mesh's vertices, computed on a
    temporary copy holding only those vertices. Returns a list of (position, {bone: weight})."""
    import bmesh
    keep = set(indices)
    copy = mesh.copy()
    copy.data = mesh.data.copy()
    copy.modifiers.clear()
    bpy.context.scene.collection.objects.link(copy)
    bm = bmesh.new()
    bm.from_mesh(copy.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index not in keep], context="VERTS")
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0005)
    bm.to_mesh(copy.data)
    bm.free()
    for g in list(copy.vertex_groups):
        copy.vertex_groups.remove(g)
    build_models.select_only([copy, rig])
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    names = {g.index: g.name for g in copy.vertex_groups}
    out = [(v.co.copy(), {names[g.group]: g.weight for g in v.groups if g.weight > 1e-4}) for v in copy.data.vertices]
    mesh_data = copy.data
    bpy.data.objects.remove(copy, do_unlink=True)
    bpy.data.meshes.remove(mesh_data)
    return out


def skin(mesh, rig, allowed, rules, base_re):
    """Skins the mesh in three steps:
    1. Automatic weights (bone heat) are computed per part on its clean body surfaces only (the
       pieces matching base_re: the lofted torso, limbs, hands and feet). Bone heat fails on the
       whole mesh because bandages, collars and beads are layered over the body and hide it.
    2. Every other vertex (bandage strips, jewellery, headdress) copies the weights of the nearest
       body-surface vertices of the same part, so the layers move with the skin under them.
    3. Each part keeps only the bones it is allowed (allowed: part -> {bone: factor}), and 'rules'
       overrides rigid pieces (weapons, belts) and cloth."""
    from mathutils.kdtree import KDTree
    bones = [b.name for b in rig.data.bones if b.use_deform]
    heads = {b.name: b.head_local.copy() for b in rig.data.bones}
    tails = {b.name: b.tail_local.copy() for b in rig.data.bones}
    names = {g.index: g.name for g in mesh.vertex_groups}

    info = []
    by_part = {}
    for v in mesh.data.vertices:
        part, pieces = None, set()
        for g in v.groups:
            n = names[g.group]
            if n.startswith("part_"):
                part = n[5:]
            elif n.startswith("sub_"):
                pieces.add(base_name(n))
        info.append((part, pieces))
        by_part.setdefault(part, []).append(v.index)

    trees = {}
    for part, idx in by_part.items():
        limits = allowed[part]
        base = [i for i in idx if any(re.fullmatch(base_re, p) for p in info[i][1])]
        samples = []
        for co, w in heat_weights(mesh, rig, base):
            w = {b: x * limits[b] for b, x in w.items() if b in limits}
            if sum(w.values()) > 1e-4:
                samples.append((co, w))
        tree = KDTree(len(samples))
        for k, (co, _) in enumerate(samples):
            tree.insert(co, k)
        tree.balance()
        trees[part] = (tree, samples)
        print("  %-5s automatic weights on %d body vertices, %d usable" % (part, len(base), len(samples)))

    result = []
    counts = {"rule": 0, "auto": 0, "fallback": 0}
    for v in mesh.data.vertices:
        part, pieces = info[v.index]
        w = rules(v.co, pieces, part)
        if w:
            counts["rule"] += 1
        else:
            tree, samples = trees[part]
            w = {}
            if samples:
                near = tree.find_n(v.co, 4)
                if near and near[0][2] < 1e-5:
                    w = dict(samples[near[0][1]][1])
                elif near and near[0][2] < 0.12:
                    for co, k, dist in near:
                        f = 1.0 / max(dist, 1e-4) ** 2
                        for b, x in samples[k][1].items():
                            w[b] = w.get(b, 0.0) + x * f
            if sum(w.values()) > 1e-6:
                counts["auto"] += 1
            else:
                # Nothing usable nearby: weight to the nearest allowed bones.
                counts["fallback"] += 1
                limits = allowed[part]
                d = sorted((segment_distance(v.co, heads[b], tails[b]), b) for b in limits if limits[b] >= 1.0)
                w = {b: 1.0 / max(dist, 0.005) ** 4 for dist, b in d[:2]}
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        total = sum(x for _, x in top)
        kept = [(b, x / total) for b, x in top if x / total > 0.02]
        total = sum(x for _, x in kept)
        result.append([(b, x / total) for b, x in kept])

    # Replace all groups with the cleaned weights (this also drops the tagging groups).
    for g in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(g)
    groups = {b: mesh.vertex_groups.new(name=b) for b in bones}
    for i, weights in enumerate(result):
        for b, x in weights:
            groups[b].add([i], x, "REPLACE")
    build_models.select_only([mesh, rig])
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE")
    print("  skinned %d vertices: %d by rule (rigid/cloth), %d from automatic weights, %d nearest-bone fallback"
          % (len(result), counts["rule"], counts["auto"], counts["fallback"]))

def tags(mesh):
    """Remembers which vertices came from which piece (before skin() removes the tagging groups)."""
    names = {g.index: g.name for g in mesh.vertex_groups}
    pieces = {}
    for v in mesh.data.vertices:
        for g in v.groups:
            n = names[g.group]
            if n.startswith("sub_") or n.startswith("part_"):
                pieces.setdefault(base_name(n) if n.startswith("sub_") else n, []).append(v.index)
    return pieces


def allowed_bones():
    """Which bones each of the six parts may use, and how strongly (1 = fully, below 1 = damped)."""
    a = {"Torso": {"hips": 1, "spine": 1, "chest": 1, "neck": 1, "upperarm.L": 0.35, "upperarm.R": 0.35,
                   "thigh.L": 0.3, "thigh.R": 0.3},
         "Head": {"head": 1, "neck": 1}}
    for s in "LR":
        a["Arm" + s] = {"upperarm." + s: 1, "forearm." + s: 1, "hand." + s: 1, "chest": 0.5}
        a["Leg" + s] = {"thigh." + s: 1, "shin." + s: 1, "foot." + s: 1, "hips": 0.5}
    return a


# ----- Pose solving -----

class Char:
    """Holds a character's joints and the 2D (side view) leg data the foot solver needs."""

    def __init__(self, J, cloth):
        self.J = J
        self.cloth = cloth
        self.legs = {}
        for s in "LR":
            j, k, a = yz(J["hip." + s]), yz(J["knee." + s]), yz(J["ankle." + s])
            self.legs[s] = dict(J=j, K=k, A=a, d1=k - j, d2=a - k, T=yz(J["toetip." + s]) - a, E=yz(J["heel." + s]) - a,
                                x=J["hip." + s].x)
        self.H0 = yz(J["hips"])


def solve(C, p):
    """Turns a pose (with foot targets or world leg angles) into bone rotations relative to the parent,
    in degrees about the armature axes, plus the hips offset. Returns (rotations, offset, world leg pitch)."""
    out = {b: list(p.get(b, (0.0, 0.0, 0.0))) for b in BODY}
    off = Vector(p.get("off", (0.0, 0.0, 0.0)))
    ph = out["hips"][0]
    world = {}
    if "wlL" in p:
        # World leg angles: thigh/shin/foot pitch relative to their rest direction in world space,
        # with the hips placed so the ankles land on their anchor points.
        anc = Vector(p.get("anc", (0.0, 0.0)))
        total = Vector((0, 0))
        for s in "LR":
            L = C.legs[s]
            wt, ws, wf = p["wl" + s]
            jp = C.H0 + rot2(L["J"] - C.H0, ph)
            ap = jp + rot2(L["d1"], wt) + rot2(L["d2"], ws)
            total += (L["A"] + anc) - ap
        shift = total / 2
        off.y += shift.x
        off.z += shift.y
        for s in "LR":
            wt, ws, wf = p["wl" + s]
            world[s] = (wt, ws, wf)
    else:
        for s in "LR":
            L = C.legs[s]
            dx, dy, dz, pf = p.get("ik" + s, (0.0, 0.0, 0.0, 0.0))
            # Keep the toe tip and the heel from sinking into the floor.
            dz = max(dz, L["T"].y - rot2(L["T"], pf).y, L["E"].y - rot2(L["E"], pf).y)
            target = L["A"] + Vector((dy, dz))
            jp = C.H0 + rot2(L["J"] - C.H0, ph) + Vector((off.y, off.z))
            D = target - jp
            l1, l2 = L["d1"].length, L["d2"].length
            dist = min(D.length, 0.9995 * (l1 + l2))
            c = clamp((dist * dist - l1 * l1 - l2 * l2) / (2 * l1 * l2), -1.0, 1.0)
            g0 = (ang(L["d2"]) - ang(L["d1"]) + 180) % 360 - 180
            alpha = math.degrees(math.acos(c)) - g0
            v = L["d1"] + rot2(L["d2"], alpha)
            wt = (ang(D) - ang(v) + 180) % 360 - 180
            world[s] = (wt, wt + alpha, pf)
            # Sideways: lean the leg so the foot stays put when the hips sway.
            lat = math.degrees(math.asin(clamp(-(dx - off.x) / (l1 + l2), -0.5, 0.5)))
            out["thigh." + s][1] += lat
            out["foot." + s][1] -= lat
    for s in "LR":
        wt, ws, wf = world[s]
        out["thigh." + s][0] = wt - ph
        out["shin." + s][0] = ws - wt
        out["foot." + s][0] = wf - ws
    C.cloth(out)
    return out, off, world


def world_legs(C, p):
    """Converts a foot-target pose into the equivalent world-leg-angle pose (for death animations)."""
    _, off, world = solve(C, p)
    q = {k: v for k, v in p.items() if not k.startswith("ik")}
    for s in "LR":
        q["wl" + s] = world[s]
    q["anc"] = (0.0, 0.0)
    q["off"] = (off.x, 0.0, 0.0)
    return q


# ----- Cloth followers -----

def forward_swing(out):
    """How far forward / back the thighs swing relative to the hips (degrees, positive)."""
    fl, fr = -out["thigh.L"][0], -out["thigh.R"][0]
    return max(fl, fr, 0.0), max(-fl, -fr, 0.0)


def mummy_cloth(out):
    fwd, back = forward_swing(out)
    # The panel hangs from the belt in front of the hip joints, so it clears the thighs a little early.
    out["panel"] = [-max(0.0, fwd * 0.95 - 4.0), 0.0, 0.0]


def anubis_cloth(out):
    fwd, back = forward_swing(out)
    out["kilt.F"] = [-(fwd * 1.08), 0.0, 0.0]
    out["kilt.B"] = [back * 1.0, 0.0, 0.0]
    for s in "LR":
        t = out["thigh." + s]
        out["kilt." + s] = [t[0] * 0.85, t[1] * 0.7, 0.0]


def guardian_cloth(out):
    fwd, back = forward_swing(out)
    out["kilt.F"] = [-(fwd * 1.08), 0.0, 0.0]
    for s in "LR":
        t = out["thigh." + s]
        out["kilt." + s] = [t[0] * (1.08 if t[0] < 0 else 0.9), t[1] * 0.7, 0.0]


# ----- Writing actions -----

def write_action(rig, C, name, duration, posefn):
    """Samples posefn every frame and keys every bone."""
    frames = int(round(duration * FPS))
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    pbones = rig.pose.bones
    rest = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
    names = [b.name for b in rig.data.bones]
    rots = {n: [] for n in names}
    locs = []
    last = {}
    for f in range(frames + 1):
        out, off, _ = solve(C, posefn(f / FPS))
        for n in names:
            r = out.get(n, (0.0, 0.0, 0.0))
            q = Euler([math.radians(a) for a in r], "XYZ").to_quaternion()
            R = rest[n]
            ql = R.inverted() @ q @ R
            if n in last and last[n].dot(ql) < 0:
                ql.negate()
            last[n] = ql
            rots[n].append(ql)
        locs.append(rest["hips"].inverted() @ off)
    for n in names:
        pbones[n].rotation_mode = "QUATERNION"
        path = 'pose.bones["%s"].rotation_quaternion' % n
        for i in range(4):
            fc = act.fcurve_ensure_for_datablock(rig, path, index=i, group_name=n)
            fc.keyframe_points.add(frames + 1)
            fc.keyframe_points.foreach_set("co", [c for f in range(frames + 1) for c in (f, rots[n][f][i])])
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"
            fc.update()
    path = 'pose.bones["hips"].location'
    for i in range(3):
        fc = act.fcurve_ensure_for_datablock(rig, path, index=i, group_name="hips")
        fc.keyframe_points.add(frames + 1)
        fc.keyframe_points.foreach_set("co", [c for f in range(frames + 1) for c in (f, locs[f][i])])
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
        fc.update()
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    act.use_cyclic = False
    print("    action %-6s %3d frames (%.2f s)" % (name, frames, frames / FPS))
    return act


# ----- Generic one-shots -----

def hit_pose(B, dur, D):
    """A hit reaction: snaps to B + D in 0.08 s, then eases back to B."""
    def f(t):
        e = EASE["out"](t / 0.08) if t < 0.08 else 1 - smooth((t - 0.08) / (dur - 0.08))
        return add(B, D, e)
    return f


# ===================== The Mummy =====================

def mummy_idle(t):
    w = TAU * t / 3.0
    return {
        "off": (0.012 * sin(w), 0.0, -0.012 + 0.005 * sin(2 * w)),
        "hips": (3, 2.5 * sin(w), 3 * sin(w + 1)),
        "spine": (6 + 2 * sin(2 * w + 0.5), -1.5 * sin(w), 2 * sin(w + 0.3)),
        "chest": (8 + 2 * sin(2 * w + 1), -2 * sin(w + 0.4), 2 * sin(w + 0.6)),
        "neck": (8, 0, 3 * sin(w + 0.8)),
        "head": (6 + 5 * sin(2 * w + 2), 12 * sin(w + 1.2), 6 * sin(w + 0.5)),
        "upperarm.L": (-28 + 4 * sin(w + 0.7), 6, 0), "forearm.L": (-25 + 5 * sin(w + 1.2), 0, 0),
        "hand.L": (25 + 6 * sin(w + 1.6), 0, 0),
        "upperarm.R": (-16 + 4 * sin(w + 1.9), -6, 0), "forearm.R": (-15 + 5 * sin(w + 2.4), 0, 0),
        "hand.R": (20 + 6 * sin(w + 2.8), 0, 0),
        "thigh.R": (0, 0, 6),
        "ikL": (0, 0, 0, 0), "ikR": (0, 0, 0, 0),
    }


MB = mummy_idle(0.0)


def mummy_walk(t):
    T = 1.4
    ph = t / T
    w = TAU * ph
    A = 0.16
    return {
        "ikL": foot_cycle(ph, A, 0.11, 0.6),
        # The right foot drags: barely lifted, toes pointed down and scraping.
        "ikR": foot_cycle(ph + 0.5, A, 0.03, 0.6, strike=-4, toeoff=34, drag=True),
        "off": (-0.03 * sin(w - 0.1 * math.pi), 0.0,
                -0.018 - 0.012 * cos(2 * (w - 0.05 * TAU)) - 0.012 * smooth(sin(w - 0.5 * TAU) * 0.5 + 0.5)),
        "hips": (4, 4 * sin(w - 0.1 * math.pi), 7 * cos(w)),
        "spine": (9, -2 * sin(w), -4 * cos(w)),
        "chest": (12 + 2 * sin(2 * w + 0.8), -3 * sin(w + 0.5), -8 * cos(w)),
        "neck": (10, 0, 2 * cos(w)),
        "head": (-2 + 5 * sin(2 * w + 1.5), 10 * sin(w + 0.5), 4 * cos(w + 0.4)),
        "upperarm.L": (-78 + 6 * sin(w + 1) - 3 * sin(2 * w + 0.6), 8, 4), "forearm.L": (-8 + 5 * sin(2 * w + 1.0), 0, 0),
        "hand.L": (40 + 8 * sin(2 * w + 1.4), 0, -5),
        "upperarm.R": (-55 + 10 * sin(w + 2.2) - 3 * sin(2 * w + 0.9), -12, -4), "forearm.R": (-25 + 8 * sin(w + 2.8), 0, 0),
        "hand.R": (35 + 8 * sin(2 * w + 2.0), 0, 5),
        "thigh.R": (0, 0, 10),
    }


def mummy_rise():
    S = P(MB, {"off": (0, 0.05, -0.13), "hips": (14, 0, 0), "spine": (24, 0, 5), "chest": (26, 6, 0), "neck": (22, 0, 0),
               "head": (42, 16, 0), "upperarm.L": (10, 4, 0), "upperarm.R": (14, -3, 0), "forearm.L": (-5, 0, 0),
               "forearm.R": (-3, 0, 0), "hand.L": (12, 0, 0), "hand.R": (8, 0, 0)})
    twitch = P(S, {"head": (36, 28, 6), "hand.L": (30, 0, 0)})
    lurch1 = P(S, {"off": (0, 0.03, -0.075), "hips": (8, 0, 0), "spine": (10, -2, 3), "chest": (12, 3, 0), "head": (38, 12, 0),
                   "upperarm.L": (-8, 6, 0), "upperarm.R": (-4, -5, 0)})
    sag = P(lurch1, {"spine": (15, -2, 3), "chest": (17, 3, 0), "off": (0, 0.03, -0.085)})
    upright = P(MB, {"off": (0, 0.0, -0.01), "spine": (-6, 0, 0), "chest": (-8, 0, 0), "neck": (14, 0, 0), "head": (32, 10, 0),
                     "upperarm.L": (-12, 10, 0), "upperarm.R": (-8, -8, 0), "forearm.L": (-10, 0, 0), "forearm.R": (-10, 0, 0)})
    snap = P(upright, {"neck": (-2, 0, 0), "head": (-16, -4, 0), "spine": (2, 0, 0), "chest": (2, 0, 0),
                       "upperarm.L": (-48, 10, 0), "upperarm.R": (-30, -10, 0), "forearm.L": (-35, 0, 0), "forearm.R": (-30, 0, 0)})
    keys = [(0.0, S, "io"), (0.2, S, "io"), (0.28, twitch, "out"), (0.38, S, "io"), (0.58, lurch1, "out"), (0.72, sag, "io"),
            (0.98, upright, "out"), (1.16, snap, "out"), (1.45, P(MB, {"head": (12, 8, 0)}), "io"), (2.0, MB, "io")]
    return lambda t: keyed(t, keys)


def mummy_attack():
    wind = P(MB, {"off": (0, 0.03, -0.06), "spine": (12, 0, 0), "chest": (16, 0, 0), "head": (12, 0, 0),
                  "upperarm.L": (-10, 10, 0), "upperarm.R": (-5, -10, 0), "forearm.L": (-40, 0, 0), "forearm.R": (-40, 0, 0)})
    high = P(MB, {"off": (0, 0.04, 0.0), "hips": (0, 0, 0), "spine": (-5, 0, 0), "chest": (-12, 0, 0), "neck": (0, 0, 0),
                  "head": (-10, 0, 0), "upperarm.L": (-160, 16, 0), "upperarm.R": (-160, -16, 0), "forearm.L": (-45, 0, 0),
                  "forearm.R": (-45, 0, 0), "hand.L": (-25, 0, 0), "hand.R": (-25, 0, 0)})
    peak = P(high, {"upperarm.L": (-170, 18, 0), "upperarm.R": (-170, -18, 0), "chest": (-15, 0, 0), "head": (-14, 0, 0)})
    strike = P(MB, {"off": (0, -0.07, -0.09), "hips": (6, 0, 0), "spine": (12, 0, 0), "chest": (26, 0, 0), "neck": (6, 0, 0),
                    "head": (14, 0, 0), "upperarm.L": (-48, 6, 0), "upperarm.R": (-44, -6, 0), "forearm.L": (-6, 0, 0),
                    "forearm.R": (-6, 0, 0), "hand.L": (40, 0, 0), "hand.R": (40, 0, 0)})
    follow = P(strike, {"off": (0, -0.08, -0.11), "chest": (30, 0, 0), "upperarm.L": (-30, 6, 0), "upperarm.R": (-28, -6, 0),
                        "hand.L": (50, 0, 0), "hand.R": (50, 0, 0), "head": (20, 0, 0)})
    keys = [(0.0, MB, "io"), (0.14, wind, "io"), (0.45, high, "out"), (0.55, peak, "io"), (0.66, strike, "in3"),
            (0.75, follow, "out"), (1.0, MB, "io")]
    return lambda t: keyed(t, keys)


def mummy_hit():
    D = {"off": (0, 0.06, -0.02), "spine": (-6, 0, 3), "chest": (-14, 4, 0), "neck": (-8, 0, 0), "head": (-22, 10, 6),
         "upperarm.L": (18, 20, 0), "upperarm.R": (10, -24, 0), "forearm.L": (-25, 0, 0), "forearm.R": (-30, 0, 0)}
    return hit_pose(MB, 0.4, D)


def mummy_stun(t):
    w = TAU * t / 1.2
    return {
        "off": (0.04 * sin(w), 0.03 * cos(w), -0.075 + 0.015 * sin(2 * w)),
        "hips": (6, 5 * sin(w + 0.5), 4 * sin(w)),
        "spine": (12 + 4 * sin(w + 1), -6 * sin(w + 1), 0),
        "chest": (10, -6 * sin(w + 1.5), 5 * sin(w)),
        "neck": (15, 0, 0),
        "head": (22 + 8 * sin(2 * w), 20 * sin(w + 2), 10 * sin(w + 1)),
        "upperarm.L": (6 + 8 * sin(w + 2.5), 8 + 5 * sin(w + 1), 0), "forearm.L": (-12 + 6 * sin(w + 3), 0, 0), "hand.L": (15, 0, 0),
        "upperarm.R": (4 + 8 * sin(w + 0.5), -8 - 5 * sin(w + 2), 0), "forearm.R": (-10 + 6 * sin(w + 1), 0, 0), "hand.R": (15, 0, 0),
        "thigh.R": (0, 0, 6),
        "ikL": (0, -0.04 * smooth(1 - abs(((t / 1.2) % 1) - 0.25) / 0.12), 0.035 * smooth(1 - abs(((t / 1.2) % 1) - 0.25) / 0.12), 0),
        "ikR": (0, 0, 0, 0),
    }


def mummy_death(C):
    B = world_legs(C, MB)

    def legs(lt, ls, lf, rt, rs, rf):
        return {"wlL": (lt, ls, lf), "wlR": (rt, rs, rf)}
    recoil = P(B, {"spine": (-4, 0, 0), "chest": (-16, 0, 4), "neck": (-8, 0, 0), "head": (-26, 10, 0),
                   "upperarm.L": (-30, 35, 0), "upperarm.R": (-25, -38, 0), "forearm.L": (-30, 0, 0), "forearm.R": (-35, 0, 0)})
    buckle = P(recoil, {"hips": (-6, 0, 4), **legs(-16, 14, 0, -10, 8, 0), "anc": (0.0, 0.0), "chest": (-10, 0, 0),
                        "head": (-14, 6, 0), "upperarm.L": (-62, 42, 0), "upperarm.R": (-55, -45, 0)})
    falling = P(buckle, {"hips": (-50, 0, 6), **legs(-52, -40, -40, -60, -38, -38), "chest": (-8, 0, 0), "head": (6, 0, 0),
                         "upperarm.L": (-110, 45, 0), "upperarm.R": (-95, -50, 0), "forearm.L": (-25, 0, 0), "forearm.R": (-20, 0, 0)})
    floor = P(falling, {"hips": (-90, 0, 4), **legs(-92, -90, -85, -116, -72, -70), "anc": (0.0, 0.03), "spine": (-4, 0, 0),
                        "chest": (-4, 0, 0), "neck": (4, 0, 0), "head": (10, 0, 0), "upperarm.L": (-8, 72, 0), "upperarm.R": (-10, -76, 0),
                        "forearm.L": (-20, 0, 0), "forearm.R": (-30, 0, 0), "hand.L": (10, 0, 0), "hand.R": (10, 0, 0)})
    bounce = P(floor, {"hips": (-84, 0, 4), "anc": (0.0, 0.07), "head": (16, 0, 0), "upperarm.L": (-20, 65, 0), "upperarm.R": (-22, -68, 0),
                       "chest": (2, 0, 0)})
    rest = P(floor, {"head": (18, 10, 32), "neck": (8, 0, 6), **legs(-92, -90, -84, -112, -76, -74)})
    keys = [(0.0, B, "io"), (0.12, recoil, "out"), (0.45, buckle, "io"), (0.85, falling, "in"), (1.12, floor, "in"),
            (1.25, bounce, "out"), (1.42, floor, "in"), (1.75, rest, "io"), (2.0, rest, "io")]
    return lambda t: keyed(t, keys)


# ===================== Anubis =====================

def staff_upright(p, tilt=0.0):
    """Sets hand.R so the was-sceptre (rigid in the right fist) stays upright, plus 'tilt' degrees."""
    chain = sum(p.get(b, (0, 0, 0))[0] for b in ("hips", "spine", "chest", "upperarm.R", "forearm.R"))
    h = p.get("hand.R", (0, 0, 0))
    p["hand.R"] = (tilt - chain, h[1], h[2])
    return p


def anubis_idle(t):
    w = TAU * t / 3.0
    p = {
        "off": (0.01 * sin(w), 0.0, -0.025 + 0.008 * sin(2 * w)),
        "hips": (4, 0, 3 * sin(w)),
        "spine": (4 + 1.5 * sin(2 * w), 0, -2 * sin(w)),
        "chest": (2 - 3 * sin(2 * w + 0.3), 0, -2 * sin(w + 0.2)),
        "neck": (4, 0, 0),
        "head": (-1 + 1.5 * sin(2 * w + 1), 2 * sin(w), 9 * sin(w + 0.3)),
        "upperarm.L": (-8 + 2 * sin(2 * w + 0.5), 12 + 2 * sin(2 * w), 0), "forearm.L": (-25 + 3 * sin(2 * w + 0.9), 0, 0),
        "hand.L": (10, 0, 0),
        "upperarm.R": (-8 + 2 * sin(2 * w + 0.7), -5, 0), "forearm.R": (-7, 0, 0),
        "ikL": (0, 0, 0, 0), "ikR": (0, 0, 0, 0),
    }
    return staff_upright(p, 2 * sin(w + 0.5))


AB = anubis_idle(0.0)


def anubis_walk(t):
    T = 1.4
    ph = t / T
    w = TAU * ph
    A = 0.32
    p = {
        "ikL": foot_cycle(ph, A, 0.15, 0.62, strike=-16, toeoff=26),
        "ikR": foot_cycle(ph + 0.5, A, 0.15, 0.62, strike=-16, toeoff=26),
        "off": (-0.04 * sin(w - 0.12 * math.pi), 0.0, -0.035 - 0.022 * cos(2 * (w - 0.07 * TAU))),
        "hips": (6, 3 * sin(w - 0.12 * math.pi), 8 * cos(w)),
        "spine": (5, -1.5 * sin(w), -5 * cos(w)),
        "chest": (4 - 2 * sin(2 * w + 0.6), -2 * sin(w), -8 * cos(w)),
        "neck": (6, 0, 0),
        "head": (2 + 3 * sin(2 * w + 1.2), 2 * sin(w), 4 * cos(w)),
        "upperarm.L": (-5 + 22 * cos(w), 12, 0), "forearm.L": (-22 - 14 * max(0.0, -cos(w - 0.3)), 0, 0), "hand.L": (10, 0, 0),
        "upperarm.R": (-8 - 10 * cos(w), -6, 0), "forearm.R": (-10 - 4 * max(0.0, cos(w)), 0, 0),
    }
    return staff_upright(p, 4 * cos(w + 0.4))


def anubis_attack():
    gather = staff_upright(P(AB, {"off": (0.02, 0.04, -0.1), "hips": (2, 0, 10), "spine": (2, 0, 6), "chest": (-4, 0, 10),
                                  "head": (2, 0, -14), "upperarm.R": (-60, -14, 0), "forearm.R": (30, 0, 0),
                                  "upperarm.L": (-25, 25, 0), "forearm.L": (-35, 0, 0)}), -10)
    wind = P(AB, {"off": (0.03, 0.06, -0.09), "hips": (0, 0, 15), "spine": (-5, 0, 10), "chest": (-10, 0, 15), "neck": (0, 0, -8),
                  "head": (-4, 0, -18), "upperarm.R": (-166, -12, 0), "forearm.R": (70, 0, 0), "hand.R": (30, 0, 0),
                  "upperarm.L": (-42, 35, 0), "forearm.L": (-40, 0, 0)})
    peak = P(wind, {"hips": (0, 0, 18), "chest": (-14, 0, 16), "upperarm.R": (-176, -12, 0), "hand.R": (34, 0, 0)})
    strike = P(AB, {"off": (-0.02, -0.1, -0.17), "hips": (5, 0, -12), "spine": (10, 0, -10), "chest": (15, 0, -12), "neck": (4, 0, 6),
                    "head": (10, 0, 10), "upperarm.R": (-61, 5, 0), "forearm.R": (80, 0, 0), "hand.R": (66, 0, 0),
                    "upperarm.L": (30, 22, 0), "forearm.L": (-30, 0, 0)})
    follow = P(strike, {"off": (-0.02, -0.11, -0.18), "chest": (20, 0, -14), "upperarm.R": (-50, 5, 0), "hand.R": (72, 0, 0)})
    keys = [(0.0, AB, "io"), (0.3, gather, "io"), (0.66, wind, "out"), (0.85, peak, "io"), (0.97, strike, "in3"),
            (1.05, follow, "out"), (1.2, AB, "io")]
    return lambda t: keyed(t, keys)


def anubis_slam():
    crouch = staff_upright(P(AB, {"off": (0, 0.02, -0.12), "spine": (6, 0, 0), "chest": (10, 0, 0), "head": (14, 0, 0),
                                  "upperarm.R": (-40, -5, 0), "forearm.R": (10, 0, 0), "upperarm.L": (-50, -15, 0),
                                  "forearm.L": (-50, 0, 0)}))
    raised = P(AB, {"off": (0, 0.0, 0.02), "hips": (0, 0, 0), "spine": (-4, 0, 0), "chest": (-6, 0, 0), "neck": (-6, 0, 0),
                    "head": (-14, 0, 0), "upperarm.R": (-131, -5, 0), "forearm.R": (91, 0, 0), "hand.R": (50, 0, 0),
                    "upperarm.L": (-140, -22, 0), "forearm.L": (40, 0, 0), "hand.L": (20, 0, 0),
                    "ikL": (0, 0, 0, 8), "ikR": (0, 0, 0, 8)})
    peak = P(raised, {"off": (0, 0.01, 0.04), "spine": (-6, 0, 0), "chest": (-9, 0, 0), "head": (-20, 0, 0),
                      "upperarm.R": (-138, -5, 0), "hand.R": (54, 0, 0), "upperarm.L": (-146, -22, 0),
                      "ikL": (0, 0, 0, 14), "ikR": (0, 0, 0, 14)})
    impact = P(AB, {"off": (0, -0.04, -0.26), "hips": (0, 0, 0), "spine": (12, 0, 0), "chest": (18, 0, 0), "neck": (2, 0, 0),
                    "head": (12, 0, 0), "upperarm.R": (-76, -5, 0), "forearm.R": (41, 0, 0), "hand.R": (5, 0, 0),
                    "upperarm.L": (-74, -26, 0), "forearm.L": (20, 0, 0), "hand.L": (10, 0, 0)})
    hold = P(impact, {"off": (0, -0.04, -0.23), "chest": (15, 0, 0), "head": (6, 0, 0)})
    keys = [(0.0, AB, "io"), (0.3, crouch, "io"), (0.95, raised, "out"), (1.1, peak, "io"), (1.22, impact, "in3"),
            (1.38, hold, "out"), (1.6, AB, "io")]
    return lambda t: keyed(t, keys)


def anubis_roar():
    gather = staff_upright(P(AB, {"off": (0, 0.02, -0.1), "spine": (8, 0, 0), "chest": (15, 0, 0), "neck": (10, 0, 0),
                                  "head": (20, 0, 0), "upperarm.L": (-20, -5, 0), "forearm.L": (-50, 0, 0),
                                  "upperarm.R": (-30, 0, 0), "forearm.R": (-10, 0, 0)}))
    roar = P(AB, {"off": (0, 0.03, 0.0), "hips": (-3, 0, 0), "spine": (-8, 0, 0), "chest": (-15, 0, 0), "neck": (-20, 0, 0),
                  "head": (-30, 0, 0), "upperarm.L": (-35, 75, 0), "forearm.L": (-20, 0, 0), "hand.L": (-15, 0, 0),
                  "upperarm.R": (-35, -72, 0), "forearm.R": (20, 0, 0), "hand.R": (5, 62, 0)})
    roar2 = P(roar, {"neck": (-17, 0, 0), "head": (-26, 0, 0), "upperarm.L": (-33, 70, 0), "upperarm.R": (-33, -68, 0)})
    keys = [(0.0, AB, "io"), (0.3, gather, "io"), (0.48, roar, "out"), (1.1, roar2, "io"), (1.5, AB, "io")]

    def f(t):
        p = keyed(t, keys)
        env = smooth((t - 0.45) / 0.08) * (1 - smooth((t - 1.05) / 0.15))
        return add(p, tremble(t, 1.6, ["chest", "neck", "head", "upperarm.L", "upperarm.R"]), env)
    return f


def anubis_depart():
    # Acknowledge the victor, draw up to full height and call in the veil.
    # Planted feet and a vertical sceptre keep a firm silhouette in the smoke.
    salute = staff_upright(P(AB, {
        "off": (0,0,-.018), "hips": (2,0,0), "spine": (5,0,0), "chest": (5,0,0),
        "neck": (8,0,0), "head": (18,0,0), "upperarm.L": (-16,26,0),
        "forearm.L": (-53,0,0), "hand.L": (-14,0,0),
        "upperarm.R": (-5,-9,0), "forearm.R": (1,0,0)}))
    unfurl = staff_upright(P(salute, {
        "off": (0,.01,-.006), "hips": (0,0,0), "spine": (-3,0,0), "chest": (-5,0,0),
        "neck": (-6,0,0), "head": (-9,0,0), "upperarm.L": (-24,56,0),
        "forearm.L": (-31,0,0), "hand.L": (-20,0,0),
        "upperarm.R": (-12,-14,0), "forearm.R": (4,0,0)}))
    return lambda t: keyed(t, [(0, AB, "io"), (.63, salute, "io"), (.86, salute, "io"),
                               (1.91, unfurl, "io"), (2.5, unfurl, "io")])


def anubis_hit():
    D = {"off": (0, 0.05, -0.03), "spine": (-5, 0, 3), "chest": (-12, 3, 0), "neck": (-6, 0, 0), "head": (-18, 10, 6),
         "upperarm.L": (10, 28, 0), "forearm.L": (-15, 0, 0), "upperarm.R": (8, -10, 0)}
    return hit_pose(AB, 0.5, D)


def anubis_stun(t):
    w = TAU * t / 1.5
    p = {
        "off": (0.05 * sin(w), 0.03 * cos(w), -0.1 + 0.02 * sin(2 * w)),
        "hips": (8, 4 * sin(w + 0.5), 5 * sin(w)),
        "spine": (10 + 3 * sin(w + 1), -5 * sin(w + 1), 0),
        "chest": (12, -5 * sin(w + 1.5), 5 * sin(w)),
        "neck": (15, 0, 0),
        "head": (25 + 6 * sin(2 * w), 15 * sin(w + 1.5), 12 * sin(w)),
        "upperarm.L": (5 + 5 * sin(w + 2), 8 + 3 * sin(w), 0), "forearm.L": (-15, 0, 0), "hand.L": (10, 0, 0),
        "upperarm.R": (-28 + 4 * sin(w + 0.5), -6, 0), "forearm.R": (-15, 0, 0),
        "ikL": (0, 0, 0, 0),
        "ikR": (0, 0.05 * smooth(1 - abs(((t / 1.5) % 1) - 0.6) / 0.12), 0.04 * smooth(1 - abs(((t / 1.5) % 1) - 0.6) / 0.12), 0),
    }
    return staff_upright(p, -18 + 6 * sin(w))


def kneel_and_fall(C, B, dur, held_hand_pitch=0.0, wide=1.0, staff=False):
    """Shared death for the big enemies: recoil, knees buckle to the floor, then topple forward.
    staff=True keeps Anubis's long sceptre (rigid in the right fist) nearly level once he is low,
    so it does not stab through the floor."""
    k = dur / 2.5
    B = world_legs(C, B)
    kneel_anc = (C.legs["L"]["d2"].length * 0.98, 0.0)

    def legs(lt, ls, lf, rt, rs, rf):
        return {"wlL": (lt, ls, lf), "wlR": (rt, rs, rf)}
    recoil = P(B, {"hips": (-6, 0, 0), "spine": (-4, 0, 0), "chest": (-15, 0, 4), "neck": (-10, 0, 0), "head": (-25, 8, 0),
                   "upperarm.L": (-60, 50 * wide, 0), "forearm.L": (-30, 0, 0), "upperarm.R": (-50, -40 * wide, 0),
                   "forearm.R": (10, 0, 0)})
    buckle = P(recoil, {"hips": (-3, 0, 0), **legs(-20, 20, 0, -22, 18, 0), "chest": (-8, 0, 0), "head": (-15, 0, 0),
                        "upperarm.L": (-20, 30, 0), "upperarm.R": (-25, -25, 0)})
    kneel = P(buckle, {"hips": (5, 0, 0), **legs(0, 90, 160, 4, 90, 160), "anc": kneel_anc, "spine": (5, 0, 0), "chest": (6, 0, 0),
                       "neck": (6, 0, 0), "head": (15, 0, 0), "upperarm.L": (0, 15, 0), "forearm.L": (-10, 0, 0),
                       "upperarm.R": (-20, -12, 0), "forearm.R": (20, 0, 0), "hand.R": (held_hand_pitch, 0, 0)})
    sway = P(kneel, {"hips": (12, 0, 0), "chest": (10, 0, 0), "head": (25, 0, 0), "upperarm.L": (4, 12, 0)})
    prone = P(sway, {"hips": (84, 0, 0), **legs(82, 90, 160, 84, 90, 160), "spine": (6, 0, 0), "chest": (6, 0, 0),
                     "neck": (-20, 0, 0), "head": (-15, 0, 40), "upperarm.L": (8, 35, 0), "forearm.L": (-20, 0, 0),
                     "upperarm.R": (-150, -20, 0), "forearm.R": (60, 0, 0), "hand.R": (held_hand_pitch, 0, 0)})
    bounce = P(prone, {"hips": (78, 0, 0), "anc": (kneel_anc[0], 0.03), "head": (-24, 0, 36)})
    rest = P(prone, {"hips": (86, 0, 0), "head": (-12, 0, 44), "anc": (kneel_anc[0], 0.05)})
    if staff:
        # Kneeling: sceptre tipped forward 70 degrees. Lying: arm along the body, sceptre flat beside it.
        staff_upright(kneel, 70)
        staff_upright(sway, 74)
        for pose in (prone, bounce, rest):
            pose["upperarm.R"], pose["forearm.R"] = (10, -15, 0), (80, 0, 0)
            staff_upright(pose, 90)
    else:
        # Arms that rest pointing forward (the guardian's) are laid out along the floor past the head.
        for pose in (prone, bounce, rest):
            pose["upperarm.L"], pose["forearm.L"] = (-95, 30, 0), (-10, 0, 0)
            pose["upperarm.R"], pose["forearm.R"] = (-100, -20, 0), (-10, 0, 0)
    keys = [(0.0, B, "io"), (0.15 * k, recoil, "out"), (0.45 * k, buckle, "io"), (0.95 * k, kneel, "in"), (1.08 * k, P(kneel, {"anc": (kneel_anc[0], 0.02)}), "out"),
            (1.3 * k, sway, "io"), (1.75 * k, prone, "in"), (1.88 * k, bounce, "out"), (2.05 * k, rest, "in"), (2.5 * k, rest, "io")]
    return lambda t: keyed(t, keys)


# ===================== Tomb guardian =====================

def guardian_idle(t):
    w = TAU * t / 3.0
    return {
        "off": (0.006 * sin(w), 0, -0.018 + 0.006 * sin(2 * w)),
        "hips": (3, 0, 2 * sin(w)),
        "spine": (2, 0, -1 * sin(w)),
        "chest": (2 + 1.5 * sin(2 * w), 0, -2 * sin(w)),
        "neck": (2, 0, 0),
        "head": (3, 3 * sin(w), 8 * sin(w + 0.5)),
        "upperarm.L": (8 + 2 * sin(2 * w + 0.5), 6, 0), "forearm.L": (-4, 0, 0), "hand.L": (0, 0, 0),
        "upperarm.R": (6 + 2 * sin(2 * w + 0.8), -4, 0), "forearm.R": (-8, 0, 0), "hand.R": (-4 + 2 * sin(2 * w + 1.2), 0, 0),
        "ikL": (0, 0, 0, 0), "ikR": (0, 0, 0, 0),
    }


GB = guardian_idle(0.0)


def guardian_walk(t):
    T = 1.3
    ph = t / T
    w = TAU * ph
    A = 0.24
    return {
        "ikL": foot_cycle(ph, A, 0.11, 0.6, strike=-14, toeoff=24),
        "ikR": foot_cycle(ph + 0.5, A, 0.11, 0.6, strike=-14, toeoff=24),
        "off": (-0.035 * sin(w - 0.1 * math.pi), 0, -0.026 - 0.016 * cos(2 * (w - 0.06 * TAU))),
        "hips": (4, 3 * sin(w - 0.1 * math.pi), 7 * cos(w)),
        "spine": (3, -1.5 * sin(w), -4 * cos(w)),
        "chest": (3 - 1.5 * sin(2 * w + 0.6), -2 * sin(w), -7 * cos(w)),
        "neck": (2, 0, 0),
        "head": (2 + 2.5 * sin(2 * w + 1.2), 2 * sin(w), 4 * cos(w)),
        "upperarm.L": (12 + 10 * cos(w) + 3 * sin(2 * w + 1), 6, 0), "forearm.L": (-8, 0, 0),
        "upperarm.R": (8 - 6 * cos(w) + 3 * sin(2 * w + 1.3), -4, 0), "forearm.R": (-10, 0, 0), "hand.R": (-4 + 3 * sin(2 * w + 1.8), 0, 0),
    }


def guardian_attack():
    gather = P(GB, {"off": (0, 0.03, -0.07), "chest": (6, 0, 4), "upperarm.R": (16, -6, 0), "forearm.R": (-25, 0, 0),
                    "upperarm.L": (14, 8, 0)})
    wind = P(GB, {"off": (0.02, 0.05, -0.05), "hips": (0, 0, 12), "spine": (-5, 0, 8), "chest": (-7, 0, 10), "neck": (0, 0, -6),
                  "head": (-3, 0, -15), "upperarm.R": (-75, -10, 0), "forearm.R": (-70, 0, 0), "hand.R": (0, 0, 0),
                  "upperarm.L": (22, 12, 0), "forearm.L": (-15, 0, 0)})
    peak = P(wind, {"hips": (0, 0, 14), "chest": (-9, 0, 12), "upperarm.R": (-82, -10, 0), "forearm.R": (-76, 0, 0)})
    strike = P(GB, {"off": (-0.01, -0.08, -0.12), "hips": (4, 0, -10), "spine": (8, 0, -8), "chest": (12, 0, -12), "neck": (2, 0, 4),
                    "head": (6, 0, 8), "upperarm.R": (13, 5, 0), "forearm.R": (0, 0, 0), "hand.R": (50, 0, 0),
                    "upperarm.L": (45, 15, 0), "forearm.L": (-20, 0, 0)})
    follow = P(strike, {"off": (-0.01, -0.09, -0.13), "chest": (15, 0, -13), "upperarm.R": (20, 5, 0), "hand.R": (55, 0, 0)})
    keys = [(0.0, GB, "io"), (0.2, gather, "io"), (0.6, wind, "out"), (0.75, peak, "io"), (0.85, strike, "in3"),
            (0.93, follow, "out"), (1.1, GB, "io")]
    return lambda t: keyed(t, keys)


def guardian_hit():
    D = {"off": (0, 0.05, -0.02), "spine": (-5, 0, 3), "chest": (-12, 3, 0), "neck": (-6, 0, 0), "head": (-18, 10, 6),
         "upperarm.L": (25, 18, 0), "upperarm.R": (22, -14, 0), "forearm.R": (-15, 0, 0)}
    return hit_pose(GB, 0.4, D)


def guardian_stun(t):
    w = TAU * t / 1.2
    return {
        "off": (0.04 * sin(w), 0.03 * cos(w), -0.09 + 0.015 * sin(2 * w)),
        "hips": (7, 4 * sin(w + 0.5), 4 * sin(w)),
        "spine": (10 + 3 * sin(w + 1), -5 * sin(w + 1), 0),
        "chest": (10, -5 * sin(w + 1.5), 5 * sin(w)),
        "neck": (12, 0, 0),
        "head": (22 + 6 * sin(2 * w), 16 * sin(w + 1.5), 10 * sin(w)),
        "upperarm.L": (60 + 6 * sin(w + 2), 10, 0), "forearm.L": (-10, 0, 0),
        "upperarm.R": (55 + 6 * sin(w + 0.5), -10, 0), "forearm.R": (-15, 0, 0), "hand.R": (20, 0, 0),
        "ikL": (0, -0.04 * smooth(1 - abs(((t / 1.2) % 1) - 0.3) / 0.12), 0.035 * smooth(1 - abs(((t / 1.2) % 1) - 0.3) / 0.12), 0),
        "ikR": (0, 0, 0, 0),
    }


# ----- Skinning rules per character -----

def blend_top(z, top, depth):
    """0 at the top edge of a hanging piece, 1 once 'depth' below it."""
    return smooth((top - z) / depth)


def mummy_rules(info):
    top = info["panel_top"]

    def rules(co, pieces, part):
        if any(re.fullmatch(r"Panel\d+|PanelTip", p) for p in pieces):
            c = blend_top(co.z, top, 0.05)
            return {"panel": c, "hips": 1 - c} if c < 1 else {"panel": 1.0}
        if any(re.fullmatch(r"Belt|BeltStud\d+", p) for p in pieces):
            return {"hips": 1.0}
        for strip, bone in (("LooseW1", "thigh.L"), ("LooseW2", "thigh.R")):
            if strip in pieces:
                c = blend_top(co.z, 1.0, 0.1)
                return {bone: max(c, 0.001), "hips": 1 - c}
        return None
    return rules


def anubis_rules(info):
    def rules(co, pieces, part):
        if part == "Head":
            return {"head": 1.0}
        if part == "Torso" and any(p.startswith(("Broad", "Collar", "Faience", "Feather", "Scarab", "Pectoral", "Sun", "Elytron")) for p in pieces):
            return {"chest": 1.0}
        if part == "ArmR" and any(p.startswith("Inlay") for p in pieces):
            return {"hand.R": 1.0}
        if part == "ArmR" and any(re.fullmatch(r"Shaft|ForkA|ForkB|Beast|BeastEarA|BeastEarB|StaffRing\d+", p) for p in pieces):
            return {"hand.R": 1.0}
        if any(re.fullmatch(r"Belt|BeltInlay\d+", p) for p in pieces):
            return {"hips": 1.0}
        if any(re.fullmatch(r"Kilt|KiltHem|Apron|ApronStripe\d+", p) for p in pieces):
            c = smooth((1.31 - co.z) / 0.16)
            psi = math.degrees(math.atan2(co.x, -co.y))
            wf = clamp(1 - (abs(psi) - 14) / 14)
            wb = clamp(1 - ((180 - abs(psi)) - 20) / 20)
            ws = max(0.0, 1 - wf - wb)
            w = {"hips": 1 - c, "kilt.F": c * wf, "kilt.B": c * wb, ("kilt.L" if psi < 0 else "kilt.R"): c * ws}
            return {b: x for b, x in w.items() if x > 1e-4} or {"hips": 1.0}
        return None
    return rules


def guardian_rules(info):
    def rules(co, pieces, part):
        if part == "ArmR" and "KhopeshR" in pieces:
            return {"hand.R": 1.0}
        if "Belt" in pieces and part == "Torso":
            return {"hips": 1.0}
        for p in pieces:
            m = re.fullmatch(r"Tasset(\d)", p)
            if m:
                i = int(m.group(1))
                return {"kilt.L" if i < 3 else "kilt.F" if i == 3 else "kilt.R": 1.0}
        return None
    return rules


# ----- Clipping check -----

def clip_count(mesh, rig, cloth_idx, leg_idx, frames, still_bones=()):
    """For each frame: how many leg vertices poke out through the cloth. A ray is cast from the body's
    centre line (at the vertex's height) out through each leg vertex; if it meets the cloth before it
    reaches the vertex, that part of the leg is showing through the cloth."""
    dg = bpy.context.evaluated_depsgraph_get()
    cloth_set = set(cloth_idx)
    polys = [list(p.vertices) for p in mesh.data.polygons if all(i in cloth_set for i in p.vertices)]
    counts = []
    for f in frames:
        bpy.context.scene.frame_set(f)
        for b in still_bones:
            rig.pose.bones[b].rotation_quaternion = (1, 0, 0, 0)
        dg.update()
        ev = mesh.evaluated_get(dg)
        me = ev.to_mesh()
        co = [v.co.copy() for v in me.vertices]
        ev.to_mesh_clear()
        bvh = BVHTree.FromPolygons(co, polys)
        zs = [co[i].z for i in cloth_idx]
        zlo, zhi = min(zs), max(zs)
        centre = rig.pose.bones["hips"].head
        n = 0
        for i in leg_idx:
            v = co[i]
            if not (zlo < v.z < zhi - 0.04):
                continue
            o = Vector((centre.x, centre.y, v.z))
            d = v - o
            if d.length < 1e-4:
                continue
            hit = bvh.ray_cast(o, d.normalized(), d.length)
            if hit[0] is not None and hit[3] < d.length - 0.004:
                n += 1
        counts.append(n)
    return counts


def clipping_report(mesh, rig, pieces, cloth_re, leg_re, cloth_bones, action):
    cloth_idx = sorted({i for k, v in pieces.items() if re.fullmatch(cloth_re, k) for i in v})
    leg_idx = sorted({i for k, v in pieces.items() if re.fullmatch(leg_re, k) for i in v})
    rig.animation_data.action = action
    frames = range(int(action.frame_range[0]), int(action.frame_range[1]) + 1, 2)
    with_cloth = clip_count(mesh, rig, cloth_idx, leg_idx, frames)
    # Same walk with the cloth bones held still (as before: cloth stuck to the hips).
    without = clip_count(mesh, rig, cloth_idx, leg_idx, frames, cloth_bones)
    print("  clipping check (%s): leg vertices showing through the cloth, every 2nd frame" % action.name)
    print("    with cloth bones   : max %d  %s" % (max(with_cloth), with_cloth))
    print("    cloth on hips only : max %d  %s" % (max(without), without))

# ----- Export -----

def export_fbx(mesh, rig, filename):
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.location = (0, 0, 0)
    bpy.context.scene.frame_set(0)
    bpy.context.scene.render.fps = FPS
    build_models.select_only([rig, mesh])
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(OUT, filename + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    print("Exported", path)


# ----- Per-character drivers -----

def rig_character(name, builder, J, cloth_fn, rules_fn, extra_fn, actions_fn, filename, check, base_re):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    print("=== %s ===" % name)
    mesh = build_mesh(builder, name)
    pieces = tags(mesh)
    info = {}
    extra = extra_fn(mesh, pieces, J, info)
    rig = make_rig(J, extra)
    skin(mesh, rig, allowed_bones(), rules_fn(info), base_re)
    C = Char(J, cloth_fn)
    acts = {}
    for act_name, dur, fn in actions_fn(C):
        acts[act_name] = write_action(rig, C, act_name, dur, fn)
    if check:
        check(mesh, rig, pieces, acts)
    export_fbx(mesh, rig, filename)


def piece_verts(mesh, pieces, pattern):
    return [mesh.data.vertices[i].co for k, v in pieces.items() if re.fullmatch(pattern, k) for i in v]


def mummy_extra(mesh, pieces, J, info):
    co = piece_verts(mesh, pieces, r"Panel\d+|PanelTip")
    top = max(c.z for c in co)
    bottom = min(c.z for c in co)
    head = sum((c for c in co if c.z > top - 0.03), Vector()) / max(1, sum(1 for c in co if c.z > top - 0.03))
    tail = sum((c for c in co if c.z < bottom + 0.03), Vector()) / max(1, sum(1 for c in co if c.z < bottom + 0.03))
    info["panel_top"] = top
    print("  panel bone from (%.3f, %.3f, %.3f) to (%.3f, %.3f, %.3f)" % (*head, *tail))
    return [("panel", head, tail, "hips")]


def anubis_extra(mesh, pieces, J, info):
    z = J["hips"].z
    return [("kilt.F", (0, 0, z), (0, -0.3, 0.88), "hips"), ("kilt.B", (0, 0, z), (0, 0.3, 0.88), "hips"),
            ("kilt.L", (-0.17, 0, z), (-0.37, 0, 0.88), "hips"), ("kilt.R", (0.17, 0, z), (0.37, 0, 0.88), "hips")]


def guardian_extra(mesh, pieces, J, info):
    z = J["hips"].z
    return [("kilt.F", (0, 0, z), (0, -0.2, 0.76), "hips"),
            ("kilt.L", (-0.14, 0, z), (-0.2, -0.15, 0.76), "hips"), ("kilt.R", (0.14, 0, z), (0.2, -0.15, 0.76), "hips")]


def mummy_actions(C):
    return [("idle", 3.0, mummy_idle), ("rise", 2.0, mummy_rise()), ("walk", 1.4, mummy_walk), ("attack", 1.0, mummy_attack()),
            ("hit", 0.4, mummy_hit()), ("stun", 1.2, mummy_stun), ("death", 2.0, mummy_death(C))]


def anubis_actions(C):
    return [("idle", 3.0, anubis_idle), ("walk", 1.4, anubis_walk), ("attack", 1.2, anubis_attack()), ("slam", 1.6, anubis_slam()),
            ("roar", 1.5, anubis_roar()), ("hit", 0.5, anubis_hit()), ("stun", 1.5, anubis_stun),
            ("depart", 2.5, anubis_depart())]


def guardian_actions(C):
    return [("idle", 3.0, guardian_idle), ("walk", 1.3, guardian_walk), ("attack", 1.1, guardian_attack()),
            ("hit", 0.4, guardian_hit()), ("stun", 1.2, guardian_stun), ("death", 2.2, kneel_and_fall(C, GB, 2.2, held_hand_pitch=20, wide=0.7))]


def mummy_check(mesh, rig, pieces, acts):
    clipping_report(mesh, rig, pieces, r"Panel\d+|PanelTip", r"Leg[LR]Base|Foot[LR]", ["panel"], acts["walk"])


def anubis_check(mesh, rig, pieces, acts):
    clipping_report(mesh, rig, pieces, r"Kilt|Apron", r"Leg[LR]Body", ["kilt.F", "kilt.B", "kilt.L", "kilt.R"], acts["walk"])


def guardian_check(mesh, rig, pieces, acts):
    clipping_report(mesh, rig, pieces, r"Tasset\d", r"Thigh[LR]|Knee[LR]|Shin[LR]", ["kilt.F", "kilt.L", "kilt.R"], acts["walk"])


CHARACTERS = {
    "mummy": lambda: rig_character("Mummy", build_characters.build_mummy, mummy_joints(), mummy_cloth, mummy_rules,
                                   mummy_extra, mummy_actions, "anim_mummy", mummy_check,
                                   r"TorsoBody|Skull|Arm[LR]Base|H[LR].*|Leg[LR]Base|Foot[LR]"),
    "anubis": lambda: rig_character("Anubis", build_characters.build_anubis, anubis_joints(), anubis_cloth, anubis_rules,
                                    anubis_extra, anubis_actions, "anim_anubis", anubis_check,
                                    r"TorsoBody|Skull|Snout|Arm[LR]Body|H[LR].*|Leg[LR]Body|Foot[LR]|Toe[LR]\d"),
    "guardian": lambda: rig_character("Guardian", build_models_v2.build_guardian, guardian_joints(), guardian_cloth, guardian_rules,
                                      guardian_extra, guardian_actions, "anim_guardian", guardian_check,
                                      r"TorsoBody|Neck|Skull|Upper[LR]|Fore[LR]|Elbow[LR]|Hand[LR]|Shoulder[LR]|Thigh[LR]|Shin[LR]|Foot[LR]|Knee[LR]"),
}


if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for key, run in CHARACTERS.items():
        if which and key not in which:
            continue
        run()
    print("Enemy rigs done.")