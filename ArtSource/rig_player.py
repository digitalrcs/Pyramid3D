# rig_player.py
# Rigs and animates the player (Oklahoma Smith) and the skeleton warrior and
# exports each as ONE skinned FBX with every animation clip in it:
#
#   blender -b --factory-startup --python ArtSource/rig_player.py               (both)
#   blender -b --factory-startup --python ArtSource/rig_player.py -- oklahoma   (one)
#   blender -b --factory-startup --python ArtSource/rig_player.py -- skeleton
#
# Output: Assets/Resources/Models/anim_oklahoma.fbx and anim_skeleton.fbx.
#
# How it works
# - The models come from build_characters.py (six parts per character). Its
#   export() is swapped for a function that just keeps the parts, and its join()
#   is wrapped so that rigid pieces (hands, boots, satchel, khopesh, shield...)
#   are tagged with the bone they must follow before they vanish into a part.
# - The six parts are joined into one mesh, an armature "Rig" is built from the
#   joint positions the builder used, and the mesh is skinned with Blender's
#   automatic (heat) weights. The weights are then cleaned: every part may only
#   be weighted to the bones of its own limb (so a hanging hand never picks up
#   thigh weights), tagged pieces become 100% rigid on their bone, and anything
#   heat weighting left empty falls back to the nearest allowed bone.
# - Animation is authored as key poses. A pose gives, per bone, a rotation in
#   degrees about the WORLD axes of the rest pose (X, Y, Z; applied X, then Y,
#   then Z, and carried along by the parent bone), a hips offset in metres, and
#   foot targets for a simple two-bone leg IK that keeps planted feet on the
#   floor. Key poses are interpolated with a monotone cubic (no overshoot in
#   holds), sampled on every frame and keyed, so the FBX bake is exact.
#
# Handy sign conventions (character faces -Y, .R side is +X):
#   arms / legs hanging down:   X < 0 swings forward, X > 0 swings back
#   forearm X < 0 bends the elbow,  shin X > 0 bends the knee
#   spine / chest / neck / head: X > 0 leans forward
#   any bone Z > 0 turns it so the front faces +X (the .R shoulder goes back)
#   upperarm.R Y < 0 lifts it out to the side; upperarm.L Y > 0 likewise
#   footnet: angle of the foot to the floor, < 0 toes up, > 0 heel up

import math
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

import build_models
import build_characters as bc

OUT = build_models.OUT
FPS = 30
BONES = ["root", "hips", "spine", "chest", "neck", "head",
         "upperarm.L", "forearm.L", "hand.L", "upperarm.R", "forearm.R", "hand.R",
         "thigh.L", "shin.L", "foot.L", "thigh.R", "shin.R", "foot.R"]


# ----- Capturing the builders' parts -----

_captured = []
_tags = []


def _capture_export(filename, objects):
    _captured[:] = list(objects)
    print("Captured %s: %s" % (filename, ", ".join(o.name for o in objects)))


def _tag(obj, bone):
    if obj.type != "MESH" or any(g.name.startswith("TAG:") for g in obj.vertex_groups):
        return
    vg = obj.vertex_groups.new(name="TAG:" + bone)
    vg.add(range(len(obj.data.vertices)), 1.0, "REPLACE")


_orig_join = bc.join


def _tagging_join(name, objects, pivot=(0, 0, 0)):
    for obj in objects:
        for rx, bone in _tags:
            if rx.match(obj.name):
                _tag(obj, bone)
                break
    return _orig_join(name, objects, pivot)


bc.export = _capture_export
bc.join = _tagging_join


def build_parts(builder, tags):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    _tags[:] = [(re.compile(p), b) for p, b in tags]
    _captured.clear()
    builder()
    return {o.name: o for o in _captured}


def merge(parts, name):
    """Joins the six parts into one mesh at the world origin, remembering which part each vertex came from."""
    for pname, obj in parts.items():
        vg = obj.vertex_groups.new(name="PART:" + pname)
        vg.add(range(len(obj.data.vertices)), 1.0, "REPLACE")
    objs = [parts["Torso"]] + [o for n, o in parts.items() if n != "Torso"]
    build_models.select_only(objs)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return obj


# ----- The armature -----

def rig_layout(J):
    """Bone list (name, head, tail, parent, roll target) from a character's joint positions."""
    V = lambda *a: Vector(a)
    layout = [("root", V(0, 0, 0), V(0, 0, 0.25), None, (0, -1, 0)),
              ("hips", V(0, 0, J["waist"]), V(0, 0, J["spine"]), "root", (0, -1, 0)),
              ("spine", V(0, 0, J["spine"]), V(0, 0, J["chest"]), "hips", (0, -1, 0)),
              ("chest", V(0, 0, J["chest"]), V(0, 0, J["neck_base"]), "spine", (0, -1, 0)),
              ("neck", V(0, 0, J["neck_base"]), V(0, 0, J["neck"]), "chest", (0, -1, 0)),
              ("head", V(0, 0, J["neck"]), V(0, 0, J["head_top"]), "neck", (0, -1, 0))]
    for s, x in (("L", -1), ("R", 1)):
        m = lambda p: Vector((p[0] * x, p[1], p[2]))
        shoulder, elbow = m(J["shoulder"]), m(J["elbow"])
        wrist = m(J["wrist" + s]) if "wrist" + s in J else m(J["wrist"])
        hand_tip = wrist + (wrist - elbow).normalized() * J["hand_len"]
        hip, knee, ankle, toe = m(J["hip"]), m(J["knee"]), m(J["ankle"]), m(J["toe"])
        layout += [("upperarm." + s, shoulder, elbow, "chest", (0, -1, 0)),
                   ("forearm." + s, elbow, wrist, "upperarm." + s, (0, -1, 0)),
                   ("hand." + s, wrist, hand_tip, "forearm." + s, (0, -1, 0)),
                   ("thigh." + s, hip, knee, "hips", (0, -1, 0)),
                   ("shin." + s, knee, ankle, "thigh." + s, (0, -1, 0)),
                   ("foot." + s, ankle, toe, "shin." + s, (0, 0, 1))]
    return layout


def make_rig(J):
    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    arm.display_type = "STICK"
    build_models.select_only([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    for name, head, tail, parent, up in rig_layout(J):
        eb = arm.edit_bones.new(name)
        eb.head, eb.tail = head, tail
        eb.align_roll(Vector(up))
        if parent:
            eb.parent = arm.edit_bones[parent]
        eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    arm.bones["root"].use_deform = False
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig


# ----- Skinning -----

def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (a + ab * t - p).length


PART_BONES = {"Torso": ["hips", "spine", "chest", "neck", "upperarm.L", "upperarm.R", "thigh.L", "thigh.R"],
              "Head": ["head"]}
for _s in "LR":
    PART_BONES["Arm" + _s] = ["chest", "upperarm." + _s, "forearm." + _s, "hand." + _s]
    PART_BONES["Leg" + _s] = ["hips", "thigh." + _s, "shin." + _s, "foot." + _s]


def islands(me):
    """Loose parts of a mesh as lists of vertex indices."""
    parent = list(range(len(me.vertices)))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    for e in me.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        if a != b:
            parent[a] = b
    groups = {}
    for i in range(len(me.vertices)):
        groups.setdefault(find(i), []).append(i)
    return list(groups.values())


HEAT_MIN_VERTS = 60


def heat_parts(parts, rig):
    """Automatic (heat) weights, per part with only that part's bones deforming. Loose pieces are taken
    largest first: a piece that lies on an already weighted piece (sleeve on arm, vest and belt on torso)
    copies the weights under it, so clothing moves exactly with the skin; any other big piece (the skin,
    a boot shaft) is solved by heat weighting as its own object, so overlapping shells cannot upset the
    solver. Pieces tagged rigid, and tiny ones (buttons, eyelets), are left for skin()."""
    from mathutils.kdtree import KDTree
    stats = {"heat": 0, "copied": 0, "left": 0}
    for pname, obj in parts.items():
        for b in rig.data.bones:
            b.use_deform = b.name in PART_BONES[pname]
        me = obj.data
        mw = obj.matrix_world
        world = [mw @ v.co for v in me.vertices]
        tag_idx = {g.index for g in obj.vertex_groups if g.name.startswith("TAG:")}
        groups = {n: obj.vertex_groups.get(n) or obj.vertex_groups.new(name=n) for n in PART_BONES[pname]}
        weights = {}                                  # vertex index -> {bone: w}
        for isl in sorted(islands(me), key=len, reverse=True):
            tagged = any(g.group in tag_idx for g in me.vertices[isl[0]].groups)
            if tagged or len(isl) < HEAT_MIN_VERTS or len(PART_BONES[pname]) == 1:
                stats["left"] += len(isl)
                continue
            if weights:
                tree = KDTree(len(weights))
                for i in weights:
                    tree.insert(world[i], i)
                tree.balance()
                near = [tree.find_n(world[i], 3) for i in isl]
                if sum(1 for n in near if n and n[0][2] < 0.03) > 0.6 * len(isl):
                    for i, n in zip(isl, near):
                        acc = {}
                        for co, j, d in n:
                            k = 1.0 / max(d, 1e-4)
                            for bn, x in weights[j].items():
                                acc[bn] = acc.get(bn, 0.0) + x * k
                        tot = sum(acc.values())
                        weights[i] = {bn: x / tot for bn, x in acc.items()}
                    stats["copied"] += len(isl)
                    continue
            remap = {old: new for new, old in enumerate(isl)}
            faces = [[remap[v] for v in p.vertices] for p in me.polygons if p.vertices[0] in remap]
            tmp_me = bpy.data.meshes.new("heat_tmp")
            tmp_me.from_pydata([world[i] for i in isl], [], faces)
            tmp = bpy.data.objects.new("heat_tmp", tmp_me)
            bpy.context.scene.collection.objects.link(tmp)
            build_models.select_only([rig])
            tmp.select_set(True)
            bpy.context.view_layer.objects.active = rig
            bpy.ops.object.parent_set(type="ARMATURE_AUTO")
            gname = {g.index: g.name for g in tmp.vertex_groups}
            for v in tmp_me.vertices:
                w = {gname[g.group]: g.weight for g in v.groups if gname[g.group] in groups and g.weight > 1e-4}
                if w:
                    weights[isl[v.index]] = w
                    stats["heat"] += 1
                else:
                    stats["left"] += 1
            bpy.data.objects.remove(tmp, do_unlink=True)
            bpy.data.meshes.remove(tmp_me)
        for i, w in weights.items():
            for bn, x in w.items():
                groups[bn].add([i], x, "REPLACE")
    for b in rig.data.bones:
        b.use_deform = b.name != "root"
    print("Weights before clean-up: %(heat)d vertices by heat weighting, %(copied)d copied onto clothing, "
          "%(left)d left for rigid tags / nearest piece" % stats)


def skin(mesh, rig, J):
    mesh.parent = rig
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    part_bones = PART_BONES
    sh_z, waist, hip_z = J["shoulder"][2], J["waist"], J["hip"][2]
    shoulder = {"L": Vector((-J["shoulder"][0], 0, sh_z)), "R": Vector((J["shoulder"][0], 0, sh_z))}

    def allowed(part, bone, co):
        if bone not in part_bones.get(part, ()):
            return False
        if part == "Torso":
            if bone.startswith("upperarm"):
                return co.z > sh_z - 0.1 and co.x * (1 if bone.endswith("R") else -1) > 0.08
            if bone.startswith("thigh"):
                return co.z < waist and co.x * (1 if bone.endswith("R") else -1) > -0.02
        if part.startswith("Arm") and bone == "chest":
            return (co - shoulder[part[-1]]).length < 0.1
        if part.startswith("Leg") and bone == "hips":
            return co.z > hip_z - 0.04
        return True

    def shoulder_blend(part, co, w):
        """Shares the shoulder between chest and upper arm so a raised arm does not pull its top out of
        the torso: the top of the arm leans on the chest, the torso round the joint follows the arm a bit."""
        tot = sum(w.values()) or 1.0
        w = {k: x / tot for k, x in w.items()}
        if part in ("ArmL", "ArmR"):
            s = part[-1]
            sh = segs["upperarm." + s][0]
            u = (segs["upperarm." + s][1] - sh).normalized()
            t = (co - sh).dot(u)
            c = 0.55 * min(1.0, max(0.0, 1.0 - t / 0.09))
            if c > 0:
                w = {k: x * (1 - c) for k, x in w.items()}
                w["chest"] = w.get("chest", 0.0) + c
        elif part == "Torso":
            for s in "LR":
                sh = segs["upperarm." + s][0]
                d = (co - sh).length
                if d < 0.13 and abs(co.x) > 0.1 and co.z > sh.z - 0.13:
                    a = 0.45 * (1 - d / 0.13)
                    w = {k: x * (1 - a) for k, x in w.items()}
                    w["upperarm." + s] = w.get("upperarm." + s, 0.0) + a
        return w

    from mathutils.kdtree import KDTree
    segs = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in rig.data.bones if b.use_deform}
    names = {g.index: g.name for g in mesh.vertex_groups}
    verts = mesh.data.vertices
    info = []
    for v in verts:
        part, tagb, w = None, None, {}
        for g in v.groups:
            n = names[g.group]
            if n.startswith("PART:"):
                part = n[5:]
            elif n.startswith("TAG:"):
                if g.weight > 0.5:
                    tagb = n[4:]
            elif n in segs:
                w[n] = g.weight
        w = {b: x for b, x in w.items() if x > 1e-4 and allowed(part, b, v.co)}
        info.append((part, tagb, w if sum(w.values()) > 1e-3 else None))

    # Nearest solved vertex of the same part, for pieces the heat solver skipped or failed on.
    trees = {}
    for pname in part_bones:
        idx = [i for i, (p, t, w) in enumerate(info) if p == pname and w and not t]
        tree = KDTree(len(idx))
        for i in idx:
            tree.insert(verts[i].co, i)
        tree.balance()
        trees[pname] = (tree, len(idx))

    final, heat, copied, fallback, tagged = [], 0, 0, 0, 0
    for i, (part, tagb, w) in enumerate(info):
        co = verts[i].co
        if tagb:
            final.append({tagb: 1.0})
            tagged += 1
            continue
        if w:
            heat += 1
        else:
            tree, n = trees[part]
            hit = tree.find(co) if n else None
            if hit and hit[2] < 0.03:
                w = dict(info[hit[1]][2])
                copied += 1
            else:
                # Smooth inverse-distance blend between the nearest allowed bones (rigid away from joints).
                cands = [b for b in segs if allowed(part, b, co)] or part_bones[part]
                d = {b: max(1e-4, seg_dist(co, *segs[b])) for b in cands}
                dmin = min(d.values())
                w = {b: (dmin / x) ** 8 for b, x in d.items()}
                fallback += 1
        w = shoulder_blend(part, co, w)
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        tot = sum(x for _, x in top)
        final.append({b: x / tot for b, x in top})

    for g in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(g)
    groups = {b: mesh.vertex_groups.new(name=b) for b in segs}
    for i, w in enumerate(final):
        for b, x in w.items():
            groups[b].add([i], x, "REPLACE")
    print("Skinned %s: %d verts: %d heat weights, %d rigid (tagged), %d copied from nearest skin, %d by bone distance" %
          (mesh.name, len(final), heat, tagged, copied, fallback))


# ----- Posing -----

class Char:
    def __init__(self, rig, J):
        self.rig = rig
        self.rest = {b.name: b.matrix_local.to_3x3() for b in rig.data.bones}
        self.rest_inv = {n: m.inverted() for n, m in self.rest.items()}
        self.head = {b.name: b.head_local.copy() for b in rig.data.bones}
        self.tail = {b.name: b.tail_local.copy() for b in rig.data.bones}
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in rig.data.bones}
        self.blade_axis = {k: Vector(v) for k, v in J.get("blade_axis", {}).items()}
        self.legs = {}
        for s in "LR":
            hip, knee, ankle = self.head["thigh." + s], self.head["shin." + s], self.head["foot." + s]
            a1 = math.atan2(knee.y - hip.y, -(knee.z - hip.z))
            a2 = math.atan2(ankle.y - knee.y, -(ankle.z - knee.z))
            self.legs[s] = dict(hip=hip, ankle=ankle, L1=(knee - hip).length, L2=(ankle - knee).length, a1=a1, a2=a2)


def leg_ik(ch, s, P):
    """Solves thigh, shin and foot pitch (world-X angles) so that ankle s lands on its rest spot plus
    (ik<s>y, ik<s>z) with the foot at ik<s>f degrees to the floor, given the hips' offset and pitch."""
    lg = ch.legs[s]
    hips_head = ch.head["hips"]
    if ("q:hips", 0) in P:
        pitch = Quaternion([P[("q:hips", i)] for i in range(4)]).normalized().to_euler("XYZ").x
    else:
        pitch = math.radians(P.get(("hips", 0), 0.0))
    off = Vector((P.get(("hipsloc", 0), 0.0), P.get(("hipsloc", 1), 0.0), P.get(("hipsloc", 2), 0.0)))
    hip = hips_head + off + Matrix.Rotation(pitch, 3, "X") @ (lg["hip"] - hips_head)
    target = lg["ankle"] + Vector((0, P.get(("ik" + s, 0), 0.0), P.get(("ik" + s, 1), 0.0)))
    dy, dz = target.y - hip.y, target.z - hip.z
    D = math.hypot(dy, dz)
    L1, L2 = lg["L1"], lg["L2"]
    D = min(D, (L1 + L2) * 0.9995)
    D = max(D, abs(L1 - L2) + 1e-3)
    phid = math.atan2(dy, -dz)
    alpha = math.acos(max(-1, min(1, (L1 * L1 + D * D - L2 * L2) / (2 * L1 * D))))
    knee_in = math.acos(max(-1, min(1, (L1 * L1 + L2 * L2 - D * D) / (2 * L1 * L2))))
    phi1 = phid - alpha                 # knee in front of the hip-ankle line
    phi2 = phi1 + (math.pi - knee_in)
    thigh = phi1 - lg["a1"] - pitch
    shin = (phi2 - lg["a2"]) - (phi1 - lg["a1"])
    foot_net = math.radians(P.get(("ik" + s, 2), 0.0))
    foot = foot_net - (phi2 - lg["a2"])
    P[("thigh." + s, 0)] = math.degrees(thigh)
    P[("shin." + s, 0)] = math.degrees(shin)
    P[("foot." + s, 0)] = math.degrees(foot)


def resolve(ch, pose, prev):
    """Turns the aiming forms of a pose into plain rotations (degrees about the rest-world axes):
      'bone': {"dir": d, "up": u}  points the bone along world direction d, its local Z toward u (optional)
      'hand.R': {"blade": b}       a held weapon (local Z of the hand) points along b, knuckles following the forearm
      'armR': {"hand": p, "pole": q}  two-bone IK: the wrist goes to world point p, the elbow bends toward q
    prev holds the previous key's rotations so Euler angles stay continuous."""
    C, pos, out = {}, {}, {}
    for k, v in pose.items():
        if not (k in BONES or k.startswith("arm") or k.endswith("_at")):
            out[k] = v
    for n in BONES:
        par = ch.parent[n]
        Cp = C[par] if par else Matrix.Identity(3)
        pp = pos[par] if par else Vector((0, 0, 0))
        hp = ch.head[par] if par else Vector((0, 0, 0))
        off = pose.get("hips_loc" if n == "hips" else n + "_loc", (0, 0, 0))
        if n + "_at" in pose:
            # Detach the bone and put its head at a world point (as an offset in the parent's carried frame).
            off = Cp.inverted() @ (Vector(pose[n + "_at"]) - (pp + Cp @ (ch.head[n] - hp)))
            out[n + "_loc"] = tuple(off)
        pos[n] = pp + Cp @ (ch.head[n] - hp) + Cp @ Vector(off)
        if n.startswith("upperarm.") and "arm" + n[-1] in pose:
            s = n[-1]
            spec = pose["arm" + s]
            S = pos[n]
            L1 = (ch.tail[n] - ch.head[n]).length
            L2 = (ch.tail["forearm." + s] - ch.head["forearm." + s]).length
            d = Vector(spec["hand"]) - S
            D = max(abs(L1 - L2) + 1e-3, min(d.length, (L1 + L2) * 0.999))
            dn = d.normalized()
            ca = (L1 * L1 + D * D - L2 * L2) / (2 * L1 * D)
            sa = math.sqrt(max(0.0, 1 - ca * ca))
            pole = Vector(spec.get("pole", (0, 0, -1)))
            perp = (pole - dn * pole.dot(dn)).normalized()
            E = S + dn * (L1 * ca) + perp * (L1 * sa)
            pose = dict(pose)
            pose[n] = {"dir": E - S}
            fore = dict(pose.get("forearm." + s) or {}) if isinstance(pose.get("forearm." + s), dict) else {}
            fore["dir"] = S + dn * D - E
            pose["forearm." + s] = fore
        v = pose.get(n)
        if isinstance(v, dict):
            rest = ch.rest[n]
            inv = Cp.inverted()
            if "blade" in v and "dir" not in v:
                # Knuckles follow the forearm as far as the blade allows; when the blade runs along the
                # forearm (wrist fully cocked) they turn toward world up instead, so the hand never flips.
                f = C[par] @ (ch.tail[par] - ch.head[par]).normalized()
                b = Vector(v["blade"]).normalized()
                h = f - b * f.dot(b)
                k = Vector((0, 0, 1)) - b * b.z
                if k.length < 1e-3:
                    k = Vector((0, -1, 0)) - b * -b.y
                w = max(0.0, 0.7 - h.length) / 0.7
                h = (h.normalized() if h.length > 1e-6 else k.normalized()) * (1 - w) + k.normalized() * w
                # Map the held item's rest axis (ch.blade_axis, default the bone's local Z) onto the blade
                # direction and the bone's own axis as near the knuckle direction as that allows.
                k0 = ch.blade_axis.get(n, rest.col[2]).normalized()
                e2 = rest.col[1] - k0 * k0.dot(rest.col[1])
                L = Matrix((k0, e2.normalized(), k0.cross(e2.normalized()))).transposed()
                t1 = (inv @ b).normalized()
                t2 = inv @ h
                t2 = (t2 - t1 * t1.dot(t2)).normalized()
                T = Matrix((t1, t2, t1.cross(t2))).transposed()
                R = T @ L.transposed()
                y = R @ rest.col[1]
            elif "up" in v:
                y = (inv @ Vector(v["dir"])).normalized()
                z = inv @ Vector(v["up"])
                z = (z - y * z.dot(y)).normalized()
                x = y.cross(z)
                R = Matrix((x, y, z)).transposed() @ rest.transposed()
            else:
                y = (inv @ Vector(v["dir"])).normalized()
                R = rest.col[1].normalized().rotation_difference(y).to_matrix()
            if v.get("twist"):
                R = Matrix.Rotation(math.radians(v["twist"]), 3, y) @ R
            e = R.to_euler("XYZ", prev[n]) if n in prev else R.to_euler("XYZ")
            prev[n] = e
            out[n] = tuple(math.degrees(a) for a in e)
        else:
            v = v or (0, 0, 0)
            R = Euler([math.radians(a) for a in v], "XYZ").to_matrix()
            prev[n] = Euler([math.radians(a) for a in v], "XYZ")
            if n in pose:
                out[n] = tuple(v)
        C[n] = Cp @ R
    return out


def apply_pose(ch, P, ik):
    P = dict(P)
    for s in ik:
        w = P.get(("ikw" + s, 0), 1.0)
        if w <= 1e-4:
            continue
        fk = {k: P.get((k + s, 0), 0.0) for k in ("thigh.", "shin.", "foot.")}
        leg_ik(ch, s, P)
        for k in fk:
            P[(k + s, 0)] = fk[k] * (1 - w) + P[(k + s, 0)] * w
    for pb in ch.rig.pose.bones:
        n = pb.name
        if ("q:" + n, 0) in P:
            R = Quaternion([P[("q:" + n, i)] for i in range(4)]).normalized().to_matrix()
        else:
            R = Euler([math.radians(P.get((n, i), 0.0)) for i in range(3)], "XYZ").to_matrix()
        pb.rotation_quaternion = (ch.rest_inv[n] @ R @ ch.rest[n]).to_quaternion()
        loc = Vector([P.get((n + "loc", i), 0.0) for i in range(3)])
        if n == "hips":
            loc = Vector([P.get(("hipsloc", i), 0.0) for i in range(3)])
        pb.location = ch.rest_inv[n] @ loc
        sc = P.get((n + "scale", 0), 1.0)
        pb.scale = (sc, sc, sc)


def flatten(pose):
    """Pose dict -> {(bone, axis): value}. Accepts 'bone': (x, y, z), 'hips_loc' / '<bone>_loc': (x, y, z),
    'ikL' / 'ikR': (dy, dz, foot angle), '<bone>_scale': s."""
    P = {}
    for k, v in pose.items():
        if k == "hips_loc":
            k = "hipsloc"
        elif k.endswith("_loc"):
            k = k[:-4] + "loc"
        elif k.endswith("_scale"):
            P[(k[:-6] + "scale", 0)] = v
            continue
        for i, x in enumerate(v):
            P[(k, i)] = x
    return P


def mirror(pose):
    """Swaps .L and .R and mirrors across X (rotations about Y and Z and X offsets change sign)."""
    out = {}
    for k, v in pose.items():
        if k in ("ikL", "ikR"):
            out["ikR" if k == "ikL" else "ikL"] = v
            continue
        if k in ("armL", "armR") or isinstance(v, dict):
            nk = {"armL": "armR", "armR": "armL"}.get(k) or k.replace(".L", ".TMP").replace(".R", ".L").replace(".TMP", ".R")
            out[nk] = {a: (-b if a == "twist" else (-b[0], b[1], b[2])) for a, b in v.items()}
            continue
        nk = k.replace(".L", ".TMP").replace(".R", ".L").replace(".TMP", ".R")
        if k.endswith("_scale"):
            out[nk] = v
        elif k.endswith("_loc") or k.endswith("_at"):
            out[nk] = (-v[0], v[1], v[2])
        else:
            out[nk] = (v[0], -v[1], -v[2])
    return out


def pchip(ts, ys, loop):
    """Monotone cubic interpolant through (ts, ys); returns f(t)."""
    n = len(ts)
    h = [ts[i + 1] - ts[i] for i in range(n - 1)]
    d = [(ys[i + 1] - ys[i]) / h[i] for i in range(n - 1)]
    m = [0.0] * n
    for i in range(1, n - 1):
        if d[i - 1] * d[i] > 0:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    if loop and n > 2 and d[0] * d[-1] > 0:
        w1, w2 = 2 * h[0] + h[-1], h[0] + 2 * h[-1]
        m[0] = m[-1] = (w1 + w2) / (w1 / d[-1] + w2 / d[0])

    def f(t):
        if t <= ts[0]:
            return ys[0]
        if t >= ts[-1]:
            return ys[-1]
        i = max(k for k in range(n - 1) if ts[k] <= t)
        u = (t - ts[i]) / h[i]
        h00, h10 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u
        h01, h11 = -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
        return h00 * ys[i] + h10 * h[i] * m[i] + h01 * ys[i + 1] + h11 * h[i] * m[i + 1]
    return f


ACTIONS = []


def make_action(ch, name, keys, loop=False, ik="LR"):
    """keys: [(frame, pose dict)], frames from 0. Samples every frame and keys the result."""
    rig = ch.rig
    prev = {}
    resolved = []
    qprev = {}
    for f, p in keys:
        p = resolve(ch, p, prev)
        for s in ik:
            p["ikw" + s] = (1.0,) if ("ik" + s) in p else (0.0,)
        # Upper body rotations are interpolated as quaternions (shortest way round, no Euler flips);
        # the legs stay as angles because the leg IK works on their pitch.
        for n in BONES:
            if n == "root" or n.split(".")[0] in ("thigh", "shin", "foot"):
                continue
            q = Euler([math.radians(a) for a in p.pop(n, (0, 0, 0))], "XYZ").to_quaternion()
            if n in qprev:
                q.make_compatible(qprev[n])
            qprev[n] = q
            p["q:" + n] = tuple(q)
        resolved.append((f, p))
    flat = [(f, flatten(p)) for f, p in resolved]
    params = sorted({k for _, P in flat for k in P}, key=str)
    defaults = {k: (1.0 if k[0].endswith("scale") else 0.0) for k in params}
    curves = {k: pchip([f for f, _ in flat], [P.get(k, defaults[k]) for _, P in flat], loop) for k in params}
    end = int(round(flat[-1][0]))

    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    prev = {}
    for fr in range(0, end + 1):
        P = {k: c(fr) for k, c in curves.items()}
        apply_pose(ch, P, ik)
        for pb in rig.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev:
                q.make_compatible(prev[pb.name])
                pb.rotation_quaternion = q
            prev[pb.name] = q
            for path in ("location", "rotation_quaternion", "scale"):
                pb.keyframe_insert(path, frame=fr, group=pb.name)
    from bpy_extras import anim_utils
    cb = anim_utils.action_get_channelbag_for_slot(act, rig.animation_data.action_slot)
    for fc in cb.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, end
    act.use_cyclic = loop
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.location, pb.rotation_quaternion, pb.scale = (0, 0, 0), (1, 0, 0, 0), (1, 1, 1)
    ACTIONS.append((name, end))
    print("  action %-12s %3d frames  %.3f s%s" % (name, end, end / FPS, "  (loop)" if loop else ""))
    return act


def P(*parts, **kw):
    """Merges pose dicts left to right; a value of None removes that entry."""
    out = {}
    for p in parts:
        out.update(p)
    out.update(kw)
    return {k: v for k, v in out.items() if v is not None}


def export_fbx(mesh, rig, filename):
    build_models.select_only([rig])
    mesh.select_set(True)
    path = os.path.join(OUT, filename + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        add_leaf_bones=False, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, primary_bone_axis="Y", secondary_bone_axis="X",
        use_armature_deform_only=False, mesh_smooth_type="FACE", use_mesh_modifiers=False)
    print("Exported", path)


# ----- Oklahoma Smith -----

OK_JOINTS = dict(waist=1.0, spine=1.12, chest=1.3, neck_base=1.5, neck=1.6, head_top=1.86,
                 shoulder=(0.22, 0, 1.5), elbow=(0.245, 0.015, 1.2), wrist=(0.26, -0.035, 0.94), hand_len=0.17,
                 hip=(0.1, 0, 0.95), knee=(0.105, -0.015, 0.52), ankle=(0.11, 0.005, 0.095), toe=(0.115, -0.17, 0.035))

OK_TAGS = [(r"^HL(Palm|Finger|Thumb)", "hand.L"), (r"^HR(Palm|Finger|Thumb)", "hand.R"),
           (r"^Watch", "forearm.L"),
           (r"^(Satchel|StrapDrop|Compass|Needle)", "hips"),
           (r"^(BootL|SoleL|HeelL)($|\.)", "foot.L"), (r"^(BootR|SoleR|HeelR)($|\.)", "foot.R")]

# Relaxed standing pose: elbows soft, arms a touch away from the body, knees unlocked.
OK_BASE = {"spine": (2, 0, 0), "neck": (-1, 0, 0), "head": (-1, 0, 0),
           "upperarm.L": (2, 5, 0), "upperarm.R": (2, -5, 0), "forearm.L": (-10, 0, -4), "forearm.R": (-10, 0, 4),
           "hand.L": (0, 0, 0), "hand.R": (0, 0, 0),
           "hips_loc": (0, 0, -0.012), "ikL": (0, 0, 0), "ikR": (0, 0, 0)}


def oklahoma_actions(ch):
    B = OK_BASE

    # idle: a slow breath; the chest lifts, shoulders rise and the arms drift out a little.
    inhale = P(B, {"spine": (1, 0, 0), "chest": (-2.5, 0, 0), "neck": (0, 0, 0), "head": (0.5, 0, 1.5),
                   "upperarm.L": (2, 7, 0), "upperarm.R": (2, -7, 0), "forearm.L": (-12, 0, -4), "forearm.R": (-12, 0, 4),
                   "hips_loc": (0.006, 0, -0.016)})
    mid = P(B, {"head": (-1.5, 0, -1), "hips_loc": (0.003, 0, -0.014)})
    make_action(ch, "idle", [(0, B), (26, inhale), (40, mid), (60, B)], loop=True)

    # walk: 1 s, two steps. Feet run on a treadmill under the IK; stride 0.6 m.
    def walk_half(lead):  # poses for the first half-cycle with leg 'R' leading (mirror for 'L')
        k = {}
        k[0] = {"ikR": (-0.29, 0.035, -14), "ikL": (0.29, 0.095, 38), "hips_loc": (0, 0, -0.058), "hips": (0, 0, -5),
                "spine": (4, 0, 4), "chest": (0, 0, 4), "neck": (-2, 0, -2), "head": (-1, 0, -1),
                "upperarm.R": (20, -6, 0), "forearm.R": (-10, 0, 4), "upperarm.L": (-22, 6, 0), "forearm.L": (-28, 0, -4)}
        k[4] = {"ikR": (-0.17, 0.0, 0), "ikL": (0.22, 0.13, 40), "hips_loc": (0.008, 0, -0.066), "hips": (0, -1, -3),
                "spine": (5, 1, 3), "chest": (0, 0, 3), "neck": (-2, 0, -2), "head": (-1, 0, -1),
                "upperarm.R": (14, -6, 0), "forearm.R": (-12, 0, 4), "upperarm.L": (-15, 6, 0), "forearm.L": (-25, 0, -4)}
        k[8] = {"ikR": (-0.04, 0.0, 0), "ikL": (0.02, 0.15, 5), "hips_loc": (0.018, 0, -0.022), "hips": (0, -3, 0),
                "spine": (4, 3, 0), "chest": (0, 0, 0), "neck": (-2, -1, 0), "head": (-1, 0, 0),
                "upperarm.R": (2, -6, 0), "forearm.R": (-14, 0, 4), "upperarm.L": (-2, 6, 0), "forearm.L": (-16, 0, -4)}
        k[11] = {"ikR": (0.07, 0.0, 2), "ikL": (-0.15, 0.08, -8), "hips_loc": (0.014, 0, -0.018), "hips": (0, -2, 2),
                 "spine": (4, 2, -2), "chest": (0, 0, -2), "neck": (-2, 0, 1), "head": (-1, 0, 1),
                 "upperarm.R": (-8, -6, 0), "forearm.R": (-20, 0, 4), "upperarm.L": (10, 6, 0), "forearm.L": (-12, 0, -4)}
        return k

    first = walk_half("R")
    keys = []
    for f in (0, 4, 8, 11):
        keys.append((f, P(B, first[f])))
    for f in (0, 4, 8, 11):
        keys.append((f + 15, P(B, mirror(first[f]))))
    keys.append((30, P(B, first[0])))
    make_action(ch, "walk", keys, loop=True)

    # run: 0.7 s (21 frames), flight phase, forward lean, elbows bent, big arm pump.
    half = 10.5
    r = {}
    r[0] = {"ikR": (-0.24, 0.015, -8), "ikL": (0.3, 0.3, 75), "hips_loc": (0, 0, -0.06), "hips": (4, 0, -8),
            "spine": (8, 0, 6), "chest": (3, 0, 6), "neck": (-6, 0, -2), "head": (-8, 0, -2),
            "upperarm.R": (38, -10, 0), "forearm.R": (-70, 0, 8), "hand.R": (10, 0, 0),
            "upperarm.L": (-45, 10, 0), "forearm.L": (-95, 0, -8), "hand.L": (10, 0, 0)}
    r[2.5] = {"ikR": (-0.1, 0.0, 0), "ikL": (0.12, 0.38, 50), "hips_loc": (0, 0, -0.095), "hips": (5, -2, -5),
              "spine": (9, 1, 4), "chest": (3, 0, 4), "neck": (-6, 0, -1), "head": (-8, 0, -1),
              "upperarm.R": (28, -10, 0), "forearm.R": (-75, 0, 8), "hand.R": (10, 0, 0),
              "upperarm.L": (-35, 10, 0), "forearm.L": (-95, 0, -8), "hand.L": (10, 0, 0)}
    r[5] = {"ikR": (0.07, 0.035, 18), "ikL": (-0.12, 0.33, 10), "hips_loc": (0, 0, -0.065), "hips": (5, -2, 0),
            "spine": (9, 1, 0), "chest": (3, 0, 0), "neck": (-6, 0, 0), "head": (-8, 0, 0),
            "upperarm.R": (5, -10, 0), "forearm.R": (-85, 0, 8), "hand.R": (5, 0, 0),
            "upperarm.L": (-8, 10, 0), "forearm.L": (-85, 0, -8), "hand.L": (5, 0, 0)}
    r[7.5] = {"ikR": (0.24, 0.1, 50), "ikL": (-0.27, 0.2, -10), "hips_loc": (0, 0, -0.02), "hips": (4, 0, 6),
              "spine": (8, 0, -5), "chest": (3, 0, -5), "neck": (-6, 0, 2), "head": (-8, 0, 2),
              "upperarm.R": (-30, -10, 0), "forearm.R": (-95, 0, 8), "hand.R": (10, 0, 0),
              "upperarm.L": (32, 10, 0), "forearm.L": (-72, 0, -8), "hand.L": (10, 0, 0)}
    keys = [(f, P(B, r[f])) for f in (0, 2.5, 5, 7.5)]
    keys += [(f + half, P(B, mirror(r[f]))) for f in (0, 2.5, 5, 7.5)]
    keys.append((21, P(B, r[0])))
    make_action(ch, "run", keys, loop=True)

    # attack_light: 0.45 s. Blade cocked up behind the right shoulder (anticipation), a fast diagonal
    # cut down and across to the left hip with the torso unwinding behind it, then recovery.
    wind = P(B, {"hips": (0, 0, 10), "spine": (-3, 0, 10), "chest": (-4, 3, 12), "neck": (0, 0, -15), "head": (2, 0, -16),
                 "armR": {"hand": (0.42, 0.18, 1.72), "pole": (1, 0.2, -0.6)}, "hand.R": {"blade": (-0.3, 0.7, 0.65)},
                 "armL": {"hand": (-0.12, -0.32, 1.12), "pole": (-1, 0.3, -0.6)},
                 "hips_loc": (0.0, 0.03, -0.035), "ikR": (-0.04, 0, 0)})
    wind2 = P(wind, {"armR": {"hand": (0.42, 0.22, 1.75), "pole": (1, 0.3, -0.6)}, "chest": (-5, 3, 14), "hips_loc": (0.0, 0.035, -0.035)})
    cut = P(B, {"hips": (4, 0, -12), "spine": (10, 0, -12), "chest": (6, -4, -14), "neck": (-6, 0, 14), "head": (-6, 0, 14),
                "armR": {"hand": (0.06, -0.55, 1.2), "pole": (1, 0.2, -1)}, "hand.R": {"blade": (-0.6, -0.55, -0.6)},
                "armL": {"hand": (-0.32, 0.12, 1.0), "pole": (-1, 0.5, -0.4)},
                "hips_loc": (0.0, -0.04, -0.07), "ikR": (-0.04, 0, 0)})
    follow = P(cut, {"hips": (6, 0, -16), "spine": (13, 0, -16), "chest": (6, -4, -16),
                     "armR": {"hand": (-0.22, -0.38, 0.92), "pole": (1, 0, -0.6)}, "hand.R": {"blade": (-0.6, 0.1, -0.8)},
                     "hips_loc": (0.0, -0.045, -0.08)})
    make_action(ch, "attack_light", [(0, B), (4, wind), (5, wind2), (7, cut), (9, follow), (14, B)])

    # attack_heavy: 0.8 s. Two-handed overhead chop: a long wind-up to high behind the head, a held beat,
    # then the whole body drops into the blow, knees bending, and settles before recovering.
    def two_hands(grip, blade, poleR=(1, -0.4, -0.3), poleL=(-1, -0.4, -0.3)):
        g, b = Vector(grip), Vector(blade).normalized()
        return {"armR": {"hand": tuple(g), "pole": poleR}, "hand.R": {"blade": tuple(b)},
                "armL": {"hand": tuple(g - b * 0.1), "pole": poleL}, "hand.L": {"blade": tuple(b)}}
    raise_ = P(B, {"hips": (-3, 0, 0), "spine": (-8, 0, 0), "chest": (-8, 0, 0), "neck": (4, 0, 0), "head": (6, 0, 0),
                   "hips_loc": (0, 0.03, 0.0), "ikR": (-0.05, 0, 0)},
               two_hands((0.03, 0.12, 1.98), (0.05, 0.75, -0.65), (1, 0, 0.2), (-1, 0, 0.2)))
    peak = P(raise_, {"spine": (-11, 0, 0), "chest": (-10, 0, 0), "hips_loc": (0, 0.035, 0.008)},
             two_hands((0.03, 0.16, 1.98), (0.05, 0.6, -0.8), (1, 0, 0.2), (-1, 0, 0.2)))
    chop = P(B, {"hips": (12, 0, 0), "spine": (18, 0, 0), "chest": (10, 0, 0), "neck": (-14, 0, 0), "head": (-12, 0, 0),
                 "hips_loc": (0, -0.04, -0.15), "ikR": (-0.05, 0, 0)},
             two_hands((0.02, -0.55, 0.95), (0.0, -0.75, -0.65)))
    settle = P(chop, {"hips": (14, 0, 0), "spine": (22, 0, 0), "hips_loc": (0, -0.04, -0.17)},
               two_hands((0.02, -0.5, 0.8), (0.0, -0.55, -0.85)))
    make_action(ch, "attack_heavy", [(0, B), (8, raise_), (11, peak), (15, chop), (18, settle), (24, B)])

    # thrust: 0.5 s. Spear (along the right hand's blade axis) drawn back at the hip, the left hand guiding,
    # then driven straight forward in a short lunge; holds a beat and recovers.
    draw = P(B, {"hips": (0, 0, 16), "spine": (0, 0, 8), "chest": (0, 0, 8), "neck": (0, 0, -16), "head": (0, 0, -16),
                 "armR": {"hand": (0.22, 0.16, 1.04), "pole": (0.6, 1, -0.4)}, "hand.R": {"blade": (-0.08, -1, 0.12)},
                 "armL": {"hand": (0.0, -0.28, 1.1), "pole": (-1, 0, -0.8)}, "hand.L": {"blade": (-0.08, -1, 0.12)},
                 "hips_loc": (0, 0.06, -0.06), "ikR": (-0.14, 0, 0)})
    lunge = P(B, {"hips": (4, 0, -10), "spine": (10, 0, -6), "chest": (4, 0, -6), "neck": (-6, 0, 11), "head": (-8, 0, 11),
                  "armR": {"hand": (0.08, -0.62, 1.3), "pole": (1, 0, -0.5)}, "hand.R": {"blade": (-0.02, -1, 0.02)},
                  "armL": {"hand": (-0.3, 0.1, 1.02), "pole": (-1, 0.4, -0.3)},
                  "hips_loc": (0, -0.12, -0.11), "ikR": (-0.32, 0.0, 0)})
    make_action(ch, "thrust", [(0, B), (5, draw), (8, lunge), (10, lunge), (15, B)])

    # block: 0.3 s and hold. Left forearm raised across the face, weapon hand ready, knees bent.
    guard = P(B, {"hips": (4, 0, 6), "spine": (6, 0, 3), "chest": (4, 0, 3), "neck": (-6, 0, -6), "head": (-6, 0, -6),
                  "armL": {"hand": (0.1, -0.36, 1.6), "pole": (-1, -0.2, -0.4)}, "hand.L": {"dir": (1, -0.2, 0.3)},
                  "armR": {"hand": (0.26, -0.32, 1.16), "pole": (1, 0.3, -0.5)}, "hand.R": {"blade": (0, -0.6, 0.8)},
                  "hips_loc": (0, 0.02, -0.07), "ikR": (-0.08, 0, 0), "ikL": (0.04, 0, 0)})
    over = P(guard, {"armL": {"hand": (0.1, -0.38, 1.66), "pole": (-1, -0.2, -0.4)}, "hips_loc": (0, 0.025, -0.08)})
    make_action(ch, "block", [(0, B), (5, over), (9, guard)])

    # dodge: 0.4 s quick sidestep crouch toward the character's .L side (Blender -X), back to stance.
    duck = P(B, {"hips": (12, 10, 0), "spine": (12, 8, 0), "chest": (6, 4, 0), "neck": (-10, -8, 0), "head": (-10, -8, 0),
                 "upperarm.L": (-20, 35, 0), "forearm.L": (-50, 0, 0), "upperarm.R": (-25, -20, 0), "forearm.R": (-60, 0, 0),
                 "thigh.L": (0, 12, 0), "thigh.R": (0, -6, 0),
                 "hips_loc": (-0.14, 0, -0.26), "ikL": (0, 0.0, 0), "ikR": (0, 0.03, 10)})
    low = P(duck, {"hips_loc": (-0.16, 0, -0.28), "spine": (14, 10, 0)})
    make_action(ch, "dodge", [(0, B), (3, duck), (7, low), (12, B)])

    # bow_draw: 0.7 s and hold. Turns side-on, raises the bow arm straight at the target (bow stave along
    # the left hand's local Z, upright), the right hand draws the string back to the cheek, elbow high.
    side = {"hips": (0, 0, 18), "spine": (0, -2, 18), "chest": (-3, -2, 20), "neck": (0, 0, -26), "head": (-2, 2, -30),
            "thigh.L": (0, 0, -12), "thigh.R": (0, 0, -12), "hips_loc": (0, 0, -0.03)}
    nock = P(B, side, {"armL": {"hand": (-0.2, -0.5, 1.38), "pole": (-1, 0.2, -0.6)}, "hand.L": {"blade": (0.1, -0.1, 1)},
                       "armR": {"hand": (-0.12, -0.42, 1.38), "pole": (1, 0, -0.6)}})
    pull = P(B, side, {"armL": {"hand": (-0.17, -0.62, 1.5), "pole": (-1, 0.3, -0.3)}, "hand.L": {"blade": (0.05, -0.05, 1)},
                       "armR": {"hand": (0.0, -0.22, 1.55), "pole": (1, 0.6, 0.1)}})
    full = P(B, side, {"armL": {"hand": (-0.16, -0.66, 1.52), "pole": (-1, 0.3, -0.3)}, "hand.L": {"blade": (0.05, -0.05, 1)},
                       "armR": {"hand": (0.07, -0.06, 1.6), "pole": (1, 0.8, 0.15)}, "hand.R": {"dir": (-0.4, -0.6, 0.2), "up": (0, 0, 1)}})
    make_action(ch, "bow_draw", [(0, B), (7, nock), (15, pull), (21, full)])

    # bow_release: 0.25 s. The string hand flies back past the ear, the bow arm kicks a little.
    after = P(full, {"armR": {"hand": (0.2, 0.16, 1.62), "pole": (1, 0.6, -0.3)}, "hand.R": None,
                     "armL": {"hand": (-0.16, -0.66, 1.56), "pole": (-1, 0.3, -0.3)}, "chest": (-4, -2, 22)})
    settle = P(after, {"armR": {"hand": (0.24, 0.14, 1.5), "pole": (1, 0.4, -0.6)},
                       "armL": {"hand": (-0.17, -0.64, 1.48), "pole": (-1, 0.3, -0.3)}})
    make_action(ch, "bow_release", [(0, full), (2, after), (8, settle)])

    # throw: 0.6 s overhand. Weight back, throwing hand cocked behind the head, other arm aims; whip through.
    cock = P(B, {"hips": (-2, 0, 18), "spine": (-6, 0, 12), "chest": (-6, 0, 10), "neck": (2, 0, -20), "head": (2, 0, -20),
                 "armR": {"hand": (0.32, 0.26, 1.68), "pole": (1, 0.1, -0.6)}, "hand.R": {"dir": (0, 0.5, 0.85), "up": (0, 0.85, -0.5)},
                 "armL": {"hand": (-0.12, -0.55, 1.5), "pole": (-1, 0, -0.5)},
                 "hips_loc": (0, 0.06, -0.045), "ikR": (0.08, 0, 0), "ikL": (-0.12, 0, 0)})
    release = P(B, {"hips": (4, 0, -14), "spine": (12, 0, -12), "chest": (8, 0, -8), "neck": (-10, 0, 17), "head": (-10, 0, 17),
                    "armR": {"hand": (0.14, -0.42, 1.82), "pole": (1, 0, -0.5)}, "hand.R": {"dir": (0, -0.7, 0.7), "up": (0, -0.7, -0.7)},
                    "armL": {"hand": (-0.3, 0.12, 1.12), "pole": (-1, 0.4, -0.3)},
                    "hips_loc": (0, -0.05, -0.06), "ikR": (0.08, 0.02, 15), "ikL": (-0.12, 0, 0)})
    through = P(release, {"spine": (18, 0, -16), "armR": {"hand": (-0.18, -0.4, 0.98), "pole": (1, 0, -0.3)},
                          "hand.R": {"dir": (-0.3, -0.5, -0.8)}, "hips_loc": (0, -0.07, -0.08)})
    make_action(ch, "throw", [(0, B), (7, cock), (10, release), (13, through), (18, B)])

    # hit: 0.35 s flinch backwards from a blow to the front.
    flinch = P(B, {"hips": (-6, 0, 4), "spine": (-10, 2, 4), "chest": (-8, 0, 0), "neck": (-10, 0, 0), "head": (-14, 0, 6),
                   "upperarm.L": (-25, 20, 0), "forearm.L": (-40, 0, 0), "upperarm.R": (-25, -20, 0), "forearm.R": (-40, 0, 0),
                   "hips_loc": (0, 0.05, -0.04)})
    make_action(ch, "hit", [(0, B), (2, flinch), (5, P(flinch, {"spine": (-6, 2, 4), "head": (-8, 0, 6)})), (11, B)])

    # death: 1.5 s. Struck and rocked back, the knees give and he drops to kneel, slumps, topples forward
    # onto his front with a small bounce, head turned to the side. Feet stay planted (IK) until he kneels.
    struck = P(B, {"hips": (-6, 0, 0), "spine": (-10, 0, 0), "chest": (-6, 0, 0), "head": (-15, 0, 0),
                   "upperarm.L": (-30, 25, 0), "upperarm.R": (-30, -25, 0), "forearm.L": (-40, 0, 0), "forearm.R": (-40, 0, 0),
                   "hips_loc": (0, 0.04, -0.03)})
    buckle = P(B, {"hips": (5, 0, 0), "spine": (18, 0, 0), "chest": (10, 0, 0), "neck": (10, 0, 0), "head": (10, 0, 0),
                   "upperarm.L": (5, 10, 0), "upperarm.R": (5, -10, 0), "forearm.L": (-15, 0, 0), "forearm.R": (-15, 0, 0),
                   "hips_loc": (0, 0.0, -0.3), "ikL": (0, 0, 0), "ikR": (0, 0, 0)})
    drop = P(B, {"hips": (5, 0, 0), "spine": (20, 0, 0), "chest": (11, 0, 0), "neck": (12, 0, 0), "head": (10, 0, 0),
                 "upperarm.L": (6, 8, 0), "upperarm.R": (6, -8, 0), "forearm.L": (-12, 0, 0), "forearm.R": (-12, 0, 0),
                 "hips_loc": (0, -0.02, -0.42), "ikL": (0.18, 0.09, 60), "ikR": (0.16, 0.09, 60)})
    kneel = P(drop, {"spine": (22, 0, 0), "chest": (12, 0, 0), "neck": (15, 0, 0),
                     "hips_loc": (0, -0.03, -0.45), "ikL": (0.33, 0.03, 160), "ikR": (0.31, 0.03, 160)})
    topple = P(B, {"hips": (45, 0, 0), "spine": (15, 0, 0), "chest": (5, 0, 0), "neck": (5, 0, 0), "head": (0, 0, 20),
                   "upperarm.L": (-30, 20, 0), "upperarm.R": (-35, -25, 0), "forearm.L": (-20, 0, 0), "forearm.R": (-20, 0, 0),
                   "hips_loc": (0, -0.15, -0.52), "ikL": (0.33, 0.03, 160), "ikR": (0.31, 0.03, 160)})
    down = P(B, {"hips": (88, 0, 0), "spine": (2, 0, 0), "chest": (0, 0, 0), "neck": (-8, 0, 0), "head": (-10, 0, 70),
                 "upperarm.L": (0, 20, 0), "forearm.L": (-5, 0, 0),
                 "upperarm.R": (0, -115, 0), "forearm.R": (0, -40, 0),
                 "thigh.L": (2, 14, 0), "shin.L": (8, 0, 0), "foot.L": (70, 0, 0),
                 "thigh.R": (-2, -6, 0), "shin.R": (4, 0, 0), "foot.R": (70, 0, 0),
                 "hips_loc": (0, -0.1, -0.86), "ikL": None, "ikR": None})
    land = P(down, {"hips": (76, 0, 0), "hips_loc": (0, -0.1, -0.8), "spine": (8, 0, 0), "head": (5, 0, 40),
                    "upperarm.R": (0, -90, 0), "upperarm.L": (0, 70, 0),
                    "thigh.L": (-5, 10, 0), "shin.L": (95, 0, 0), "foot.L": (60, 0, 0),
                    "thigh.R": (-8, -6, 0), "shin.R": (100, 0, 0), "foot.R": (60, 0, 0)})
    bounce = P(down, {"hips": (84, 0, 0), "hips_loc": (0, -0.1, -0.835), "spine": (0, 0, 0), "head": (-14, 0, 70),
                      "shin.L": (25, 0, 0), "shin.R": (20, 0, 0)})
    make_action(ch, "death", [(0, B), (4, struck), (10, buckle), (13, drop), (16, kneel), (23, topple), (26, land), (29, down), (32, bounce), (36, down), (45, down)])

    # use: 0.6 s. Bend knees and hips, reach forward and down with the right hand, close it, bring it up.
    reach = P(B, {"hips": (28, 0, 0), "spine": (20, 0, 0), "chest": (10, 0, 0), "neck": (-15, 0, 0), "head": (-12, 0, 0),
                  "armR": {"hand": (0.18, -0.5, 0.4), "pole": (1, 0.5, 0)},
                  "armL": {"hand": (-0.14, -0.38, 0.62), "pole": (-1, 0.3, 0)},
                  "hips_loc": (0, 0.1, -0.3), "ikR": (-0.06, 0, 0)})
    grab = P(reach, {"armR": {"hand": (0.17, -0.48, 0.42), "pole": (1, 0.5, 0)}, "hand.R": (20, 0, 0)})
    rise = P(B, {"hips": (8, 0, 0), "spine": (8, 0, 0), "armR": {"hand": (0.18, -0.35, 1.15), "pole": (1, 0.3, -0.5)},
                 "hand.R": (0, 0, 0), "hips_loc": (0, 0.03, -0.06)})
    make_action(ch, "use", [(0, B), (6, reach), (9, grab), (13, rise), (18, B)])


# ----- Skeleton warrior -----

def _khopesh_axis():
    """Rest direction (grip toward blade) of the khopesh the builder puts in the skeleton's right hand."""
    elbow, wrist = Vector((0.22, 0.02, 1.19)), Vector((0.25, -0.06, 0.95))
    M = Matrix.Rotation(math.radians(30), 3, "X") @ bc.hand_matrix(elbow - wrist, (1, 0, 0))
    return tuple(-(M @ Vector((0, 1, 0))))


SK_JOINTS = dict(waist=0.98, spine=1.1, chest=1.28, neck_base=1.47, neck=1.58, head_top=1.82,
                 shoulder=(0.19, 0, 1.47), elbow=(0.22, 0.02, 1.19), wristR=(0.25, -0.06, 0.95), wristL=(0.24, -0.02, 0.94),
                 wrist=(0.25, -0.06, 0.95), hand_len=0.15,
                 hip=(0.095, 0, 0.92), knee=(0.105, -0.01, 0.5), ankle=(0.11, 0.01, 0.08), toe=(0.11, -0.15, 0.01),
                 blade_axis={"hand.R": _khopesh_axis()})

SK_TAGS = [(r"^Khopesh", "hand.R"), (r"^(Shield|Rivet)", "forearm.L"),
           (r"^HL(Palm|Finger|Thumb)", "hand.L"), (r"^HR(Palm|Finger|Thumb)", "hand.R"),
           (r"^(ShoulderBall|Humerus)L", "upperarm.L"), (r"^(ShoulderBall|Humerus)R", "upperarm.R"),
           (r"^(Radius|Ulna)L", "forearm.L"), (r"^(Radius|Ulna)R", "forearm.R"),
           (r"^(FemurHead|Femur)L", "thigh.L"), (r"^(FemurHead|Femur)R", "thigh.R"),
           (r"^(Kneecap|Tibia|Fibula)L", "shin.L"), (r"^(Kneecap|Tibia|Fibula)R", "shin.R"),
           (r"^(Heel|Ankle|Toe)L", "foot.L"), (r"^(Heel|Ankle|Toe)R", "foot.R"),
           (r"^(Rib|Sternum|Clavicle|Scapula|Strap|Boss)", "chest"),
           (r"^(Ilium|HipSocket|Pubis|Sacrum|Rope)", "hips")]


def sk_arms(r_hand=(0.3, -0.36, 1.0), r_blade=(0.05, -0.85, 0.5), l_hand=(-0.1, -0.36, 1.1), r_pole=(1, 0.6, -0.3)):
    """The skeleton's weapon and shield arms: khopesh aimed by its blade, shield forearm kept face-forward."""
    return {"armR": {"hand": r_hand, "pole": r_pole}, "hand.R": {"blade": r_blade},
            "armL": {"hand": l_hand, "pole": (-1, 0.2, -0.6)}, "forearm.L": {"up": (0.3, 0, 1)}}


# Hunched combat stance: knees bent, head pushed forward, khopesh up at the enemy, shield across the belly.
SK_BASE = P({"hips": (6, 0, 0), "spine": (8, 0, 0), "chest": (8, 0, 0), "neck": (6, 0, 0), "head": (-14, 0, 0),
             "hips_loc": (0, 0.02, -0.07), "ikL": (0.03, 0, 0), "ikR": (-0.05, 0, 0)}, sk_arms())


def skeleton_actions(ch):
    B = SK_BASE

    # idle: a slow lopsided sway with sudden little twitches of the skull and the weapon hand.
    sway_l = P(B, {"hips": (6, 2, 3), "spine": (9, 2, 3), "chest": (8, 2, 0), "head": (-14, 6, -4),
                   "hips_loc": (-0.015, 0.02, -0.075)}, sk_arms((0.29, -0.35, 1.02), l_hand=(-0.12, -0.35, 1.08)))
    twitch = P(sway_l, {"head": (-22, -10, 14), "neck": (10, 0, 0)}, sk_arms((0.31, -0.38, 1.05), (0.15, -0.85, 0.45)))
    sway_r = P(B, {"hips": (6, -2, -3), "spine": (9, -2, -3), "chest": (8, -2, 0), "head": (-12, -5, 5),
                   "hips_loc": (0.015, 0.02, -0.07)}, sk_arms((0.31, -0.37, 0.98), l_hand=(-0.08, -0.37, 1.12)))
    twitch2 = P(sway_r, {"head": (-4, 5, -12), "chest": (12, -2, 0)}, sk_arms((0.3, -0.37, 0.97), l_hand=(-0.08, -0.4, 1.18)))
    make_action(ch, "idle", [(0, B), (14, sway_l), (16, twitch), (20, sway_l), (36, sway_r), (39, twitch2), (42, sway_r), (60, B)],
                loop=True)

    # walk: 1 s aggressive stalk: deep knees, low hunched torso, weapon arm pumping, skull thrust forward.
    w = {}
    w[0] = {"ikR": (-0.3, 0.012, -12), "ikL": (0.28, 0.07, 40), "hips_loc": (0, 0.0, -0.1), "hips": (10, 0, -8),
            "spine": (10, 0, 6), "chest": (10, 0, 6), "neck": (8, 0, -2), "head": (-20, 0, -2)}
    w[4] = {"ikR": (-0.17, 0.0, 0), "ikL": (0.2, 0.15, 40), "hips_loc": (0.01, 0, -0.13), "hips": (12, -2, -5),
            "spine": (11, 2, 4), "chest": (10, 0, 4), "neck": (8, 0, -1), "head": (-22, 0, -1)}
    w[8] = {"ikR": (-0.04, 0.0, 0), "ikL": (0.0, 0.18, 5), "hips_loc": (0.025, 0, -0.08), "hips": (10, -4, 0),
            "spine": (10, 4, 0), "chest": (10, 0, 0), "neck": (8, -2, 0), "head": (-20, 0, 0)}
    w[11] = {"ikR": (0.08, 0.0, 2), "ikL": (-0.16, 0.1, -8), "hips_loc": (0.02, 0, -0.08), "hips": (10, -3, 4),
             "spine": (10, 3, -3), "chest": (10, 0, -3), "neck": (8, 0, 1), "head": (-20, 0, 1)}

    def stalk(f, k, mirror_it):
        """Legs and torso mirror each half step; the weapon and shield arms keep their roles and pump in
        opposition to the legs (right hand back when the right foot is forward)."""
        out = P(B, mirror(k) if mirror_it else k)
        c = math.cos(2 * math.pi * f / 30)
        out.update(sk_arms((0.3, -0.42 + 0.12 * c, 1.0 + 0.03 * c * c), (0.05, -0.85, 0.5 - 0.15 * c),
                           l_hand=(-0.1, -0.42 - 0.06 * c, 1.08)))
        return out
    keys = [(f, stalk(f, w[f], False)) for f in (0, 4, 8, 11)]
    keys += [(f + 15, stalk(f + 15, w[f], True)) for f in (0, 4, 8, 11)]
    keys.append((30, stalk(30, w[0], False)))
    make_action(ch, "walk", keys, loop=True)

    # attack_light: 0.5 s. Khopesh hooked back behind the shoulder, then ripped down and across the body.
    wind = P(B, {"hips": (4, 0, 12), "spine": (2, 0, 12), "chest": (-2, 2, 12), "neck": (6, 0, -14), "head": (-14, 0, -12),
                 "hips_loc": (0, 0.03, -0.08)},
             sk_arms((0.38, 0.14, 1.6), (-0.2, 0.6, 0.75), (-0.14, -0.4, 1.16), r_pole=(1, 0.3, -0.6)))
    cut = P(B, {"hips": (8, 0, -12), "spine": (14, 0, -14), "chest": (10, -4, -14), "neck": (2, 0, 14), "head": (-20, 0, 14),
                "hips_loc": (0, -0.04, -0.12)},
            sk_arms((0.04, -0.5, 1.05), (-0.65, -0.6, -0.45), (-0.24, -0.12, 1.02), r_pole=(1, 0.2, -1)))
    follow = P(cut, {"hips": (10, 0, -16), "spine": (18, 0, -16), "hips_loc": (0, -0.04, -0.13)},
               sk_arms((-0.2, -0.34, 0.84), (-0.6, 0.1, -0.8), (-0.24, -0.1, 1.0), r_pole=(1, 0, -0.6)))
    make_action(ch, "attack_light", [(0, B), (4, wind), (6, wind), (8, cut), (10, follow), (15, B)])

    # attack_heavy: 0.8 s. Rears up with the khopesh high over the skull, hangs there, then slams it down
    # with the whole body, shield arm thrown back for balance.
    raise_ = P(B, {"hips": (-4, 0, 4), "spine": (-8, 0, 4), "chest": (-10, 0, 0), "neck": (0, 0, 0), "head": (-4, 0, 0),
                   "hips_loc": (0, 0.03, -0.03)},
               sk_arms((0.16, 0.04, 1.95), (0.0, 0.7, -0.7), (-0.24, -0.36, 1.25), r_pole=(1, -0.2, 0.2)))
    peak = P(raise_, {"spine": (-12, 0, 4), "chest": (-12, 0, 0), "hips_loc": (0, 0.035, -0.02)},
             sk_arms((0.16, 0.1, 1.96), (0.0, 0.5, -0.85), (-0.25, -0.38, 1.28), r_pole=(1, -0.2, 0.2)))
    slam = P(B, {"hips": (14, 0, -4), "spine": (22, 0, -4), "chest": (12, 0, 0), "neck": (0, 0, 0), "head": (-22, 0, 0),
                 "hips_loc": (0, -0.06, -0.2)},
             sk_arms((0.12, -0.55, 0.78), (0.0, -0.55, -0.83), (-0.35, 0.05, 0.98), r_pole=(1, 0.3, -0.3)))
    settle = P(slam, {"spine": (26, 0, -4), "hips_loc": (0, -0.06, -0.22)},
               sk_arms((0.12, -0.5, 0.66), (0.0, -0.35, -0.94), (-0.35, 0.05, 0.96), r_pole=(1, 0.3, -0.3)))
    make_action(ch, "attack_heavy", [(0, B), (8, raise_), (11, peak), (15, slam), (18, settle), (24, B)])

    # block: 0.3 s and hold. Shield swung up in front of the ribs and skull, khopesh cocked back, crouched.
    guard = P(B, {"hips": (10, 0, 8), "spine": (10, 0, 4), "chest": (8, 0, 4), "neck": (4, 0, -6), "head": (-16, 0, -6),
                  "hips_loc": (0, 0.03, -0.13),
                  "armL": {"hand": (0.12, -0.34, 1.36), "pole": (-1, -0.3, -0.4)}, "forearm.L": {"up": (0, 0, 1)},
                  "armR": {"hand": (0.32, 0.02, 1.15), "pole": (1, 0.4, -0.6)}, "hand.R": {"blade": (0.0, -0.6, 0.8)}})
    over = P(guard, {"armL": {"hand": (0.12, -0.38, 1.42), "pole": (-1, -0.3, -0.4)}, "hips_loc": (0, 0.035, -0.14)})
    make_action(ch, "block", [(0, B), (5, over), (9, guard)])

    # hit: 0.35 s. Rattled backwards, skull snapping back, arms flung out.
    flinch = P(B, {"hips": (-4, 0, 6), "spine": (-8, 3, 6), "chest": (-8, 0, 0), "neck": (-10, 0, 0), "head": (-20, 0, 10),
                   "hips_loc": (0, 0.06, -0.08)},
               sk_arms((0.42, -0.12, 1.12), (0.4, -0.6, 0.7), (-0.4, -0.15, 1.12), r_pole=(1, 0.5, -0.5)))
    recoil = P(flinch, {"head": (-12, 0, 10), "spine": (-4, 3, 6)})
    make_action(ch, "hit", [(0, B), (2, flinch), (5, recoil), (11, B)])

    # death: 1.5 s. Stagger, the knees give, it drops onto its pelvis and the bones come apart: the skull
    # falls off and rolls, the arms detach and clatter down, the ribcage folds onto the legs.
    free = {"armL": None, "armR": None, "hand.R": (0, 0, 0), "forearm.L": (-50, 0, 0)}
    struck = P(B, free, {"hips": (-4, 0, 0), "spine": (-10, 0, 0), "chest": (-6, 0, 0), "head": (-24, 0, 0),
                         "upperarm.L": (-40, 30, 0), "upperarm.R": (-40, -30, 0), "forearm.R": (-30, 0, 0),
                         "hips_loc": (0, 0.05, -0.08)})
    sag = P(B, free, {"hips": (8, 0, 0), "spine": (25, 0, 6), "chest": (18, 0, 0), "head": (-5, 10, 0),
                      "upperarm.L": (5, 10, 0), "upperarm.R": (5, -8, 0), "forearm.L": (-15, 0, 0), "forearm.R": (-25, 0, 0),
                      "hips_loc": (0, 0.0, -0.4), "ikL": (0.0, 0.0, 0), "ikR": (0.0, 0.0, 0),
                      "armR": {"hand": (0.32, -0.32, 0.78), "pole": (1, 0.4, -0.3)}, "hand.R": {"blade": (0.2, -0.9, 0.15)}})
    squat = P(sag, {"hips": (0, 0, 0), "spine": (35, 0, 8), "chest": (24, 0, 0), "neck": (15, 0, 0), "head": (0, 15, 0),
                    "hips_loc": (0, 0.06, -0.62), "ikL": (-0.06, 0.0, 0), "ikR": (-0.08, 0.0, 0),
                    "armR": {"hand": (0.33, -0.4, 0.55), "pole": (1, 0.4, -0.2)}, "hand.R": {"blade": (0.3, -0.9, 0.12)}})
    slump = P(B, free, {"hips": (-10, 0, 0), "spine": (45, 0, 10), "chest": (30, 0, 0), "neck": (20, 0, 0), "head": (10, 20, 0),
                        "upperarm.L": (5, 25, 0), "forearm.L": (-20, 0, 0),
                        "armR": {"hand": (0.3, -0.42, 0.4), "pole": (1, 0.5, 0)}, "hand.R": {"blade": (0.4, -0.75, 0.1)},
                        "thigh.L": (0, 25, 0), "thigh.R": (0, -25, 0),
                        "hips_loc": (0, 0.08, -0.8), "ikL": (-0.33, 0.0, 0), "ikR": (-0.3, 0.0, 0)})
    # Final heap: the pelvis on the floor, legs splayed, the ribcage folded onto them; the skull and both
    # arms come off their joints and lie on the floor beside it (shield face up).
    heap = P(B, free, {"hips": (-15, 0, 4), "spine": (60, 0, 15), "chest": (40, 10, 0), "neck": (30, 0, 0),
                       "head_at": (0.3, -0.42, 0.085), "head": {"dir": (1, -0.3, 0.05), "up": (0.2, 0.4, 1)},
                       "upperarm.L_at": (-0.36, -0.02, 0.05), "upperarm.L": {"dir": (-0.25, -1, -0.02)},
                       "forearm.L": {"dir": (0.35, -1, 0.0), "up": (1, 0.35, 0)}, "hand.L": {"dir": (0.3, -1, 0)},
                       "upperarm.R_at": (0.42, 0.12, 0.04), "upperarm.R": {"dir": (0.3, -1, -0.03)},
                       "forearm.R": {"dir": (-0.2, -1, 0.0)}, "hand.R": {"blade": (0.7, -0.7, 0.0)},
                       "thigh.L": (-88, 35, 0), "shin.L": (25, 0, 0), "foot.L": (30, 0, 0),
                       "thigh.R": (-88, -40, 0), "shin.R": (60, 0, -20), "foot.R": (20, 0, 0),
                       "hips_loc": (0, 0.1, -0.8), "ikL": None, "ikR": None})
    bounce = P(heap, {"head_at": (0.27, -0.38, 0.12), "hips_loc": (0, 0.1, -0.78), "chest": (36, 10, 0)})
    make_action(ch, "death", [(0, B), (4, struck), (10, sag), (14, squat), (18, slump), (24, heap), (29, bounce), (33, heap), (45, heap)])


# ----- Main -----

def build_character(builder, tags, joints, mesh_name, actions, filename):
    ACTIONS.clear()
    parts = build_parts(builder, tags)
    rig = make_rig(joints)
    heat_parts(parts, rig)
    mesh = merge(parts, mesh_name)
    bc.creature_uv(mesh)                     # Version 2.8: bone texture in metres (the skeleton).
    skin(mesh, rig, joints)
    ch = Char(rig, joints)
    actions(ch)
    export_fbx(mesh, rig, filename)
    print("%s: bones %s" % (filename, [b.name for b in rig.data.bones]))
    return mesh, rig


if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not which or "oklahoma" in which:
        build_character(bc.build_oklahoma, OK_TAGS, OK_JOINTS, "Oklahoma", oklahoma_actions, "anim_oklahoma")
    if not which or "skeleton" in which:
        build_character(bc.build_skeleton, SK_TAGS, SK_JOINTS, "Skeleton", skeleton_actions, "anim_skeleton")
