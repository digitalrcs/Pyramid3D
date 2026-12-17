"""Build only the rearing Egyptian cobra. Run from Game3D with
blender -b --factory-startup --python ArtSource/build_cobra.py
Blender -Y is forward. The hood and face share a pivot, so a strike keeps
the throat, hood margins, eyes and jaw aligned. No external textures.
"""
from bisect import bisect_right
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import COLOURS, OUT, link, material, select_only, sphere

# Blender's diffuse_color is linear. Art.Named supplies the game materials.
SAND, RUSSET, CREAM, BAND, UMBER, EYE = (
    "cobra_sand", "cobra_russet", "cobra_cream", "cobra_band", "cobra_umber", "cobra_eye")
COLOURS.update({
    SAND: (.33, .17, .09), RUSSET: (.155, .053, .020), CREAM: (.75, .54, .29),
    BAND: (.16, .106, .083), UMBER: (.029, .011, .006), EYE: (.003, .002, .001)
})


def smooth(points, density):
    """Catmull-Rom, retaining the measured ends of each section."""
    points = [Vector(point) for point in points]
    padded = [2 * points[0] - points[1], *points, 2 * points[-1] - points[-2]]
    out = []
    for i in range(len(points) - 1):
        a, b, c, d = padded[i:i + 4]
        for j in range(density):
            t = j / density
            out.append(b + .5 * t * (c - a + t * (2*a - 5*b + 4*c - d + t*(3*(b-c) + d-a))))
    return out + [points[-1]]


class Skin:
    """Closed lofts with shared edges. Scale facets tilt towards the tail."""
    def __init__(self):
        self.points, self.faces, self.slots = [], [], []
        self.names = []
        self.last = None
        self.creases = set()

    def face(self, indices, colour):
        self.faces.append(indices)
        if colour not in self.names:
            self.names.append(colour)
        self.slots.append(self.names.index(colour))

    def row(self, points, colours, seam=False):
        ring = list(range(len(self.points), len(self.points) + len(points)))
        self.points.extend(points)
        if self.last is None:
            self.face(ring[::-1], colours[0])
        else:
            for j, colour in enumerate(colours):
                a, b, c, d = self.last[j-1], self.last[j], ring[j], ring[j-1]
                if seam:
                    self.creases.add(tuple(sorted((a,b))))
                self.face((a,b,c,d), colour)
        self.last = ring

    def scale(self, point, colour):
        # Lay overlapping teardrops on the loft, with each rounded lip
        # catching a thin highlight and its opposite edge buried in the skin.
        shape = [(-.47,.59,-.13), (-.57,-.09,.1),
                 (-.4,-.49,.16), (0,-.78,.24), (.4,-.49,.16),
                 (.57,-.09,.1), (.47,.59,-.13)]
        centre = len(self.points)
        self.points.append(point(0, -.22, 1))
        for x, y, depth in shape:
            self.points.append(point(x, y, depth))
        for j in range(len(shape)):
            self.face((centre, centre+j+1, centre+(j+1)%len(shape)+1), colour)


    def mesh(self, name):
        self.face(self.last, self.names[0])
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.points, [], self.faces)
        for colour in self.names:
            data.materials.append(material(colour))
        data.polygons.foreach_set("material_index", self.slots)
        data.polygons.foreach_set("use_smooth", [True] * len(data.polygons))
        data.update()
        for edge in data.edges:
            if tuple(sorted(edge.vertices)) in self.creases:
                edge.use_edge_sharp = True
        assert not data.validate(), name
        return link(bpy.data.objects.new(name, data))


def pivot(obj, name, position):
    # Keep the mesh in place while the game rotates each part about its joint.
    obj.name = obj.data.name = name
    obj.location = position
    for v in obj.data.vertices:
        v.co -= position
    obj.data.update()
    return obj


def coil(rng):
    # A single continuous resting loop sweeping back to the rising neck.
    control = [(-.51,-.28,.009), (-.48,-.14,.020), (-.37,.165,.035),
               (-.17,.292,.046), (.13,.335,.053), (.363,.218,.06),
               (.403,-.055,.065), (.26,-.265,.067), (.0,-.323,.069),
               (-.272,-.26,.069), (-.344,-.068,.071), (-.236,.113,.075),
               (-.06,.177,.089), (.027,.13,.137), (.027,.076,.188)]
    curve = smooth(control, 9)
    # Bind using the same centreline interpolation that places each vertex.
    # A spatial nearest-bone search could jump across adjoining coils.
    arc = [0.]
    for a,b in zip(curve,curve[1:]):
        arc.append(arc[-1] + (b-a).length)
    distances = []
    skin = Skin()
    count = 24
    frames = []
    for i, p in enumerate(curve):
        t = (curve[min(i+1,len(curve)-1)] - curve[max(i-1,0)]).normalized()
        side = Vector((-t.y,t.x,0)).normalized()
        frames.append((side,t.cross(side)))

    def surface(row, column, depth):
        i = min(int(row), len(curve)-2)
        t = row-i
        distances.append(arc[i] + (arc[i+1]-arc[i])*t)
        p = curve[i].lerp(curve[i+1],t)
        side, up = (a.lerp(b,t).normalized() for a,b in zip(frames[i], frames[i+1]))
        angle = math.tau * column/count
        r = min(p.z - .001,.067) * (1 + depth * .047)
        return p + r*(side * math.sin(angle)*1.05 - up*math.cos(angle))

    for i in range(len(curve)):
        skin.row([surface(i,j,0) for j in range(count)], [BAND]*count)
    for i in range(1,len(curve)-1):
        # Belly sits against the floor. Omit hidden scales underneath it.
        for j in range(4,21):
            shade = rng.random() + .04*math.sin(i*.32 + j*.37)
            colour = RUSSET if shade < .028 else SAND
            skin.scale(lambda x,y,d: surface(i+y, j+x+.5*(i%2), d), colour)
    body = pivot(skin.mesh("Coil"), "Body0", curve[-1])
    return body, bind_coil(body, curve, arc, distances)


def bind_coil(body, curve, arc, distances):
    """Spine00 is the stationary anchor under the hood. Spine32 is the tip."""
    spans = 32
    assert len(body.data.vertices) == len(distances)
    arm = bpy.data.armatures.new("CobraSpine")
    rig = link(bpy.data.objects.new("CobraSpine", arm))
    select_only([rig])
    bpy.ops.object.mode_set(mode="EDIT")
    for k in range(spans+1):
        distance = arc[-1]*(1-k/spans)
        i = min(bisect_right(arc,distance)-1, len(curve)-2)
        p = curve[i].lerp(curve[i+1], (distance-arc[i])/(arc[i+1]-arc[i]))
        # Independent parallel joints let Unity prescribe a travelling wave
        # without accumulating ancestor rotations or changing the neck.
        bone = arm.edit_bones.new("Spine%02d" % k)
        bone.head, bone.tail = p, p + Vector((0,0,.024))
        bone.roll = 0
    bpy.ops.object.mode_set(mode="OBJECT")
    groups = [body.vertex_groups.new(name="Spine%02d" % k) for k in range(spans+1)]
    for index, distance in enumerate(distances):
        station = max(0.,min(float(spans), spans * (1-distance/arc[-1])))
        a = min(int(station), spans-1)
        t = station-a
        if t < 1:
            groups[a].add([index], 1-t, "REPLACE")
        if t > 0:
            groups[a+1].add([index], t, "REPLACE")
    body.parent = rig
    body.modifiers.new("Slither", "ARMATURE").object = rig
    print("Cobra spine length", arc[-1], "weighted vertices", len(distances))
    return rig


def throat(z):
    # The irregular slate bib and pale bands are only on the ventral shields.
    return CREAM if z < .27 or .348 < z < .422 or .545 < z < .633 or .754 < z < .816 or z > .885 else BAND


def neck():
    path = smooth([(.027, .076, .183), (.019, .04, .244), (.008, .02, .31),
                   (.0, .014, .377), (.0, .016, .45), (.0, .023, .526)], 4)
    parts = []
    for k in range(5):
        skin = Skin()
        for i in range(4*k, 4*k + 5):
            p = path[i]
            r = .063 - .007*math.sin(math.pi*i/20)
            for lip, offset in ((1.0, .0), (1.055, .003)):
                points, colours = [], []
                for j in range(24):
                    angle = math.tau * j / 24
                    belly = math.cos(angle - math.pi / 24) > .3
                    points.append(p + Vector((r*math.sin(angle), -r*lip*math.cos(angle), offset)))
                    colours.append(throat(p.z) if belly else SAND)
                skin.row(points, colours, seam=lip == 1.0)
        parts.append(pivot(skin.mesh("Belly"), "Body%d" % (k+1), path[4*k+4]))
    return parts


def hood(rng):
    # Width, rearward curve of the neck, height, depth. The lateral ribs
    # flatten as they flare, curling the hood towards the viewer at its rim.
    stations = smooth([(.063,.023,.519,.063),(.086,.028,.584,.058),(.127,.033,.66,.055),
                       (.168,.029,.764,.056),(.186,.022,.853,.058),(.173,.009,.917,.057),
                       (.122,-.009,.964,.056),(.070,-.031,.989,.05)], 4)
    skin = Skin()
    half = 18

    def surface(row, column, lip):
        i = min(int(row),len(stations)-2)
        width,cy,z,depth = stations[i].lerp(stations[i+1],row-i)
        a = math.pi * (column-half) / (2*half)
        x = width * math.sin(a)
        u = abs(x)/width
        falloff = math.exp(-(x/.088)**2)
        y = cy - .034*u*u - math.cos(a)*(.024 + (depth-.024)*falloff)
        zz = z + .013*min(1, abs(x)/.071) - .018*u*u
        return Vector((x, y - .0045*lip*falloff, zz + .003*lip))

    for i, (width, _, z, _) in enumerate(stations):
        for lip in (0,1):
            points, colours = [], []
            for j in range(4*half):
                point = surface(i,j,lip)
                ax = abs(width*math.sin(math.pi*(j-half-.5)/(2*half)))
                belly = j <= 2*half and ax < min(.068,width*.83)
                points.append(point)
                colours.append(throat(z) if belly else RUSSET)
            skin.row(points, colours, seam=lip==0)

    for i in range(1,len(stations)-1):
        for j in range(4*half):
            column = j + .5*(i%2)
            p = surface(i,column,0)
            front = column < 2*half
            edge = abs(p.x) / stations[i][0]
            if front and abs(p.x) < min(.064,stations[i][0]*.79):
                continue
            # Two curved, dark patches with broken ivory borders. Sample the
            # pattern at the centre of each shield instead of painting a grid.
            ax = abs(p.x)
            q = (p.z - .821)/.047
            mark = ((ax - .098 - .006*math.sin(3*q))/.024)**2 + q*q
            if front and mark < 1.1:
                colour = UMBER
            elif front and mark < 2.75:
                colour = CREAM if rng.random() < .8 else SAND
            elif front:
                colour = rng.choices([RUSSET, SAND, CREAM, UMBER], [55,29,9,7])[0]
            else:
                colour = rng.choices([RUSSET,SAND], [48,52])[0]

            def shield(x, y, depth):
                u = column+x
                base = surface(i+y,u,0)
                angle = math.pi*(u-half)/(2*half)
                normal = Vector((.3*math.sin(angle), -math.cos(angle), 0)).normalized()
                return base + normal*(.003*depth + .0014*(1-edge))
            skin.scale(shield,colour)
    return skin.mesh("Flared hood")


def face():
    # The nose rises very slightly. Two rounded profiles meet along a
    # narrow, dark seam that turns up towards the back of the jaw.
    pieces = []
    for lower in (False, True):
        skin = Skin()
        sections = smooth([(-.005,.049,.98,.036),(-.056,.081,.98,.049),
                           (-.101,.076,.976,.05),(-.144,.06,.973,.042),
                           (-.175,.044,.974,.033),(-.188,.012,.976,.015)], 4)
        for y,w,z,h in sections:
            points, colours = [], []
            for j in range(32):
                a = j*math.tau/32
                x = w * math.cos(a)
                v = math.sin(a)
                if lower:
                    dz = min(0,v)*h*.55 - .002
                    colour = CREAM
                else:
                    dz = max(0,v)*h
                    colour = CREAM if math.sin(a - math.pi/32) < .4 else SAND
                points.append(Vector((x,y,z+dz)))
                colours.append(colour)
            skin.row(points,colours)
        pieces.append(skin.mesh("Jaw" if lower else "Crown"))
    pieces.append(sphere("Lip", UMBER, (0,-.099,.975), (.073,.088,.005), 28, 8))
    for s in (-1,1):
        pieces.append(sphere("Socket", RUSSET, (s*.065,-.117,.998), (.012,.021,.014), 18, 9))
        pieces.append(sphere("Iris", SAND, (s*.068,-.123,.999), (.011,.015,.012), 18, 9))
        pieces.append(sphere("Pupil", EYE, (s*.071,-.127,.999), (.009,.011,.010), 18, 9))
        pieces.append(sphere("Nasal", CREAM, (s*.031,-.178,.992), (.010,.007,.007), 14, 7))
        pieces.append(sphere("Nostril", UMBER, (s*.033,-.184,.993), (.0035,.0025,.004), 12, 6))
    return pieces


def head(rng):
    # The hood is a closed loft with individual overlapping scales. Preserve
    # its explicit winding. Global normal recalculation can invert the inner
    # skin when it encounters the thin rolled lip near the jaw.
    hood_mesh = hood(rng)
    select_only([hood_mesh, *face()])
    bpy.ops.object.join()
    return pivot(hood_mesh, "Head", Vector((0,.023,.526)))


def build_cobra():
    rng = random.Random(852)
    body, rig = coil(rng)
    parts = [body, *neck(), head(rng)]
    bpy.context.view_layer.update()
    assert [p.name for p in parts] == ["Body%d" % i for i in range(6)] + ["Head"]
    triangles = sum(len(f.vertices)-2 for ob in parts for f in ob.data.polygons)
    print("Cobra triangles", triangles, "slots", sum(len(o.data.materials) for o in parts))
    select_only([rig, *parts])
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, "enemy_cobra.fbx"), use_selection=True,
        object_types={"ARMATURE", "MESH"}, bake_anim=False, add_leaf_bones=False,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, mesh_smooth_type="FACE",
        primary_bone_axis="Y", secondary_bone_axis="X")
    for obj in [*parts, rig]:
        bpy.data.objects.remove(obj, do_unlink=True)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_cobra()
