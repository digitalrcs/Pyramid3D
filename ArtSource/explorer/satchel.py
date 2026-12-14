"""Fit the game satchel to an unposed MPFB character in Blender."""
import bpy
from mathutils import Vector


# ----- Leather satchel at the left hip, strap over the right shoulder -----
# Made here (our own geometry) and skinned to the rig: the bag rides on the pelvis,
# the strap follows the chest and shoulder.
def build_satchel():
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    shirt = next((o for o in bpy.data.objects if o.type == "MESH" and "casualsuit" in o.name.lower()), None)
    if rig is None or shirt is None:
        raise ValueError("Fit the satchel after creating the MPFB rig and shirt.")
    import bmesh
    from mathutils.bvhtree import BVHTree
    deps = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(shirt, deps)
    bones = rig.data.bones
    def head(name):
        return rig.matrix_world @ bones[name].head_local
    hip_l = head("thigh_l")
    pelvis = head("pelvis")
    shoulder_r = head("clavicle_r").lerp(head("upperarm_r"), 0.55)
    leather = bpy.data.materials.new("satchel")
    if not leather.node_tree:
        leather.use_nodes = True

    # The bag: a bevelled box hanging at the left hip, a little forward.
    bpy.ops.mesh.primitive_cube_add(size=1)
    bag = bpy.context.object
    bag.name = "Oklahoma.satchel"
    bag_centre = Vector((hip_l.x + 0.135, hip_l.y - 0.03, hip_l.z - 0.1))
    bag.scale = (0.075, 0.25, 0.21)
    bag.location = bag_centre
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bev = bag.modifiers.new("round", "BEVEL")
    bev.width = 0.03
    bev.segments = 5
    bpy.ops.object.modifier_apply(modifier="round")
    # A flap over the top front.
    bpy.ops.mesh.primitive_cube_add(size=1)
    flap = bpy.context.object
    flap.scale = (0.012, 0.255, 0.13)
    flap.location = bag_centre + Vector((0.042, 0, 0.045))
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    fb = flap.modifiers.new("round", "BEVEL")
    fb.width = 0.01
    fb.segments = 2
    bpy.ops.object.modifier_apply(modifier="round")
    bpy.ops.object.select_all(action="DESELECT")
    flap.select_set(True)
    bag.select_set(True)
    bpy.context.view_layer.objects.active = bag
    bpy.ops.object.join()

    # The strap: a ribbon laid on the shirt from the right shoulder to the bag.
    top = Vector((shoulder_r.x, shoulder_r.y + 0.02, shoulder_r.z + 0.09))
    end = Vector((hip_l.x + 0.06, hip_l.y - 0.05, hip_l.z + 0.06))
    front, back = [], []
    steps = 40
    for i in range(steps + 1):
        t = i / steps
        p = top.lerp(end, t)
        # Look for the shirt surface from in front of the body (or from above at the shoulder).
        ray_from = Vector((p.x, p.y - 0.6, p.z)) if t > 0.08 else Vector((p.x, p.y - 0.15, p.z + 0.4))
        direction = (Vector((p.x, p.y + 0.5, p.z)) - ray_from).normalized() if t > 0.08 else Vector((0, 0.3, -1)).normalized()
        hit, normal, _, _ = tree.ray_cast(ray_from, direction)
        if hit is None:
            hit, normal = p, Vector((0, -1, 0))
        q = hit + normal * 0.007
        front.append(q)
    # Over the shoulder and down the back a little.
    for i in range(1, 7):
        t = i / 6
        q = Vector((top.x, top.y + 0.02 + 0.16 * t, top.z + 0.01 - 0.25 * t * t))
        hit, normal, _, _ = tree.ray_cast(Vector((q.x, q.y + 0.5, q.z + 0.2)), Vector((0, -0.6, -0.2)).normalized())
        back.append(hit + normal * 0.007 if hit is not None else q)
    # From the front of the hip, straight on to the top of the bag.
    bag_top = bag_centre + Vector((-0.01, 0, 0.105))
    tail = [front[-1].lerp(bag_top, k / 4) for k in range(1, 5)]
    path = list(reversed(back)) + front + tail
    bm = bmesh.new()
    rows = []
    for i, q in enumerate(path):
        nxt = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]
        hit, normal, _, _ = tree.find_nearest(q)
        side = nxt.cross(normal if normal is not None else Vector((0, -1, 0))).normalized() * 0.024
        rows.append((bm.verts.new(q - side), bm.verts.new(q + side)))
    for a, b in zip(rows, rows[1:]):
        bm.faces.new((a[0], a[1], b[1], b[0]))
    me = bpy.data.meshes.new("Oklahoma.strap")
    bm.to_mesh(me)
    bm.free()
    strap = bpy.data.objects.new("Oklahoma.strap", me)
    bpy.context.scene.collection.objects.link(strap)
    sol = strap.modifiers.new("thick", "SOLIDIFY")
    sol.thickness = 0.004
    bpy.context.view_layer.objects.active = strap
    bpy.ops.object.modifier_apply(modifier="thick")

    for obj in (bag, strap):
        for poly in obj.data.polygons:
            poly.use_smooth = True
    # Skin: the bag to the pelvis; the strap to the spine and shoulder by height.
    for obj in (bag, strap):
        obj.data.materials.clear()
        obj.data.materials.append(leather)
        obj.parent = rig
        obj.matrix_parent_inverse = rig.matrix_world.inverted()
        arm = obj.modifiers.new("Armature", "ARMATURE")
        arm.object = rig
        groups = {n: obj.vertex_groups.new(name=n) for n in ("pelvis", "spine_01", "spine_02", "spine_03", "clavicle_r")}
        for v in obj.data.vertices:
            z = v.co.z
            if obj is bag:
                groups["pelvis"].add([v.index], 1.0, "REPLACE")
                continue
            chest = head("spine_03").z
            mid = head("spine_02").z
            low = head("spine_01").z
            if z > chest + 0.12 and v.co.x < pelvis.x - 0.08:
                groups["clavicle_r"].add([v.index], 0.6, "REPLACE")
                groups["spine_03"].add([v.index], 0.4, "REPLACE")
            elif z > chest:
                groups["spine_03"].add([v.index], 1.0, "REPLACE")
            elif z > mid:
                w = (z - mid) / max(chest - mid, 0.01)
                groups["spine_03"].add([v.index], w, "REPLACE")
                groups["spine_02"].add([v.index], 1 - w, "REPLACE")
            elif z > low:
                w = (z - low) / max(mid - low, 0.01)
                groups["spine_02"].add([v.index], w, "REPLACE")
                groups["spine_01"].add([v.index], 1 - w, "REPLACE")
            else:
                groups["pelvis"].add([v.index], 1.0, "REPLACE")
    return leather
