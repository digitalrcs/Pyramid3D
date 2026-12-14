"""The overlook for the film's opening and end titles. Modelled in metres.

blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_vista.py -- --stage Builds/Vista
"""
from pathlib import Path
import argparse
import sys
import math
import random

import bpy
import bmesh
from mathutils import Vector, Matrix, noise

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_models as bm
import build_intro as film
from build_sanctum import DARK, loft
from build_story_relics import add, PARTS, tablet, bar, bead, loop, wire, rosette, C, S

bm.COLOURS.update({"worn": (.71, .62, .54), "serpentine": (.17, .23, .225)})
R = random.Random(1936)
uniform = R.uniform


def seated():
    """Seated gatekeeper in basalt, looking along -Y. Feet by the step, hands on knees."""
    PARTS.clear()
    # Waist, ribcage, throat and collarbones, inclined a little forward.
    loft([(0, 0, .603, .212, .158), (0, 0, .686, .224, .193), (0, .018, .805, .18, .163),
          (0, .02, .88, .154, .149), (0, .017, .937, .157, .158), (0, .003, 1.092, .215, .174),
          (0, -.004, 1.208, .267, .186), (0, -.002, 1.267, .257, .148),
          (0, .009, 1.31, .169, .133), (0, .03, 1.349, .113, .091), (0, .044, 1.52, .103, .098)])
    bead(DARK, (0, .005, 1.492), (.156, .174, .189), 36)
    bead(DARK, (0, -.091, 1.429), (.137, .136, .103), 32)
    bar(DARK, (0, -.08, 1.49), (0, -.41, 1.445), .104, .047, 28)
    bar(DARK, (0, -.083, 1.411), (0, -.388, 1.40), .081, .044, 28)
    for s in (-1, 1):
        loft([(s*.081, .045, 1.566, .067, .058), (s*.115, .052, 1.725, .061, .061),
              (s*.133, .092, 1.905, .027, .033), (s*.127, .105, 1.964, .004, .006)])
        bead(DARK, (s*.087, -.116, 1.535), (.064, .045, .032)).rotation_euler[1] = -.19*s
        bead(DARK, (s*.116, -.113, 1.183), (.128, .081, .084), 24)
        # The thighs lie on the seat. Separate knee, shin, ankle and foot sections.
        bead(DARK, (s*.116, -.196, .661), (.121, .353, .14), 24)
        bead(DARK, (s*.124, -.495, .657), (.105, .139, .109), 24)
        loft([(s*.125,-.49,.126,.058,.067), (s*.125,-.489,.204,.053,.066),
              (s*.125,-.471,.382,.076,.107), (s*.125,-.485,.498,.089,.113),
              (s*.125,-.505,.533,.086,.095), (s*.125,-.501,.671,.094,.105)])
        bead(DARK,(s*.122, -.558, .101), (.078, .151, .063), 28)
        # Shoulder caps, softly flexed arms and a straight wrist.
        shoulder = (s*.246, .003, 1.215)
        elbow = (s*.283, -.063, .859)
        wrist = (s*.202, -.404, .793)
        bead(DARK, shoulder, (.107, .129, .126), 28)
        bar(DARK, shoulder, elbow, .096, .065, 24)
        bead(DARK, elbow, (.072, .083, .074))
        bar(DARK, elbow, wrist, .081, .048, 24)
        bead(DARK, (s*.176, -.46, .777), (.057, .091, .038), 24)
    core = film.join_keep_uv("Watchman", PARTS)
    bm.select_only([core])
    core.data.remesh_voxel_size = .006
    bpy.ops.object.voxel_remesh()
    smooth = core.modifiers.new("Hand-polished", "SMOOTH")
    smooth.factor, smooth.iterations = .68, 7
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    lod = core.modifiers.new("Stone", "DECIMATE")
    lod.ratio = min(1, 28700 / len(core.data.polygons))
    bpy.ops.object.modifier_apply(modifier=lod.name)
    core.data.validate(clean_customdata=False)
    core.data.update()
    PARTS.clear()
    add(bm.finish(core, DARK))

    # Crown, broad collar, striped head cloth, kilt, rosette and arm rings.
    bead("obsidian", (0, -.405, 1.447), (.052, .041, .045), 20)
    for s in (-1, 1):
        for i in range(4):
            x = s * (.13 + i * .025)
            dy = abs(i - 1) * .013
            wire(DARK, [(x,-.478,.789), (x,-.53,.775), (x,-.588+dy,.752), (x,-.614+dy,.716)],
                 .015, [1.25, 1, .94, .78])
        bead(DARK, (s*.115, -.452, .777), (.027, .066, .019), 18)
        for i in range(5):
            bead(DARK,(s*(.067+.027*i), -.683 + .009*i, .093), (.017,.057,.021))
        bead("electrum", (s*.091, -.143, 1.513), (.046, .019, .019), 20).rotation_euler[2] = s*.49
        bead("obsidian", (s*.102, -.155, 1.516), (.01, .01, .015))
        wire("gilt",[(s*.05,-.183,1.53),(s*.106,-.168,1.556),(s*.153,-.075,1.578)],.007,[.55,1,.14])
        wire("gilt",[(s*.047,-.392,1.411),(s*.079,-.262,1.41),(s*.106,-.14,1.405)],.005,[.71,1,.1])
        wire("gilt",[(s*.108,-.022,1.652),(s*.13,-.008,1.768),(s*.136,.035,1.873),
                     (s*.128,.095,1.95)],.014,[.9,1.3,.8,.08])
        bead("lapis", (s*.157,.092,1.401),(.092,.151,.244),28).rotation_euler[0] = -.42
        for i in range(12):
            u = (i-5.5)/5.56
            b = (1-u*u)**.5
            y, z = .092 + .094*u, 1.40 - .214*u
            loop("electrum" if i % 3 == 0 else "gilt", (s*.157,y,z), .091*b, .008,
                 (1,1.66,1), True).rotation_euler[0] = .42
        for height, radius in ((.19,.068), (1.088,.101), (1.132,.107)):
            x,y = (.125,-.49) if height<1 else (.258,-.018)
            bar("gilt", (s*x,y,height-.019), (s*x,y,height+.019),radius,None,26)
        bar("gilt", (s*.224,-.365,.802),(s*.208,-.41,.795),.062,None,32)
    for i, mat in enumerate(("gilt","lapis","electrum","turquoise","gilt","carnelian","gilt","faience","electrum")):
        ring=loop(mat,(0,-.015,1.349-i*.016),.135+.016*i,.012,(1,.91,1),True)
        ring.rotation_euler[0]=.327
    rosette(0, -.225, 1.107, .068, "carnelian")
    for z in (.826,.85):
        loop("gilt", (0,.005,z),.185,.016,(1,.91,1),True)
    for i in range(-7, 8):
        x=i*.016
        wire("gilt" if i % 7 == 0 else "serpentine",[(x*.68,-.139,.837),(x,-.205,.802),
             (x,-.353,.79),(x,-.49,.767),(x,-.56,.738)],.01)
    # The seat and plinth have rounded edges and inlaid cavetto mouldings.
    tablet("serpentine",(0,-.231,.021),(.873,1.24,.104),.02)
    tablet(DARK,(0,-.041,.288),(.735,.684,.564),.022)
    tablet("serpentine",(0,.258,.72),(.711,.131,1.19),.017)
    for z,h,mat in ((.091,.021,"electrum"),(.12,.031,"faience"),(.151,.014,"gilt"),
                    (.496,.015,"lapis"),(.527,.032,"gilt"),(.553,.014,"electrum")):
        tablet(mat,(0,-.041,z),(.746,.711,h),.004)
    for s in (-1,1):
        for i in range(9):
            y = -.26 + i*.066
            bar("gilt",(s*.37,y,.157),(s*.37,y,.391),.006,None,8)
            for k in (-1,1):
                bar("turquoise",(s*.37,y,.331),(s*.37,y+k*.022,.459),.013,.003,8)
            bead("gilt",(s*.37,y,.449),(.012,.012,.042),10)
    return PARTS


def weathered(groups, roughed=.025):
    objects = []
    for mat, mesh in groups.items():
        if not mesh.verts:
            mesh.free()
            continue
        bmesh.ops.bevel(mesh, geom=mesh.edges[:], offset=.047,
                         segments=1, profile=.52, affect='EDGES', clamp_overlap=True)
        for v in mesh.verts:
            v.co += Vector(tuple(uniform(-roughed,roughed) for _ in range(3)))
        objects.append(film.bm_object("Blocks", mat, mesh))
    return objects


def platform():
    # Coordinates in the local camera frame. Down the causeway is -Y in Blender.
    surfaces = ("marl","worn","honey","quarry")
    groups = {k:bmesh.new() for k in surfaces}
    def block(x,z,y,w,d,h,mat=None,turn=0, roll=0):
        film.bm_box(groups[mat or R.choice(surfaces)], (x,-z,y), (w,d,h), (0,roll,turn))

    block(0,5,-8.04,29,18.4,15.9,"honey")
    for j in range(18):
        for i in range(-6,7):
            x, z = i*1.31+(j%2)*.655, j*1.07-4.14
            if abs(x-1.4)>2.7 and R.random() < .2:
                continue
            block(x,z,-.11+uniform(-.05,.022),1.28,1.04,.267,turn=uniform(-.012,.012))
    # Broken steps descending away from the camera.
    for row in range(39):
        d = 14.25 + row*.93
        for i in range(-5,6):
            x = (i + .3*R.random())*1.53
            block(x,d,-11.14-row*.225,1.57,.97,21.76-row*.45,turn=uniform(-.01,.01))
    # Left-hand wall, deep opening and lintel, clipped by the composition.
    for j in range(12):
        for i in range(7):
            block(-2.0 - i*1.75, 6.9, j*.869+.388, 1.741, 2.21+uniform(-.05,.12), .862,turn=uniform(-.01,.01))
    for j in range(8):
        block(-1.65, 7.788, .558+j*1.105, 1.11, 1.35, 1.095)
    for i in range(3):
        block(-1.59,7.77, .14+i*.266, 1.83-.19*i, 2.34-.12*i, .27)
    block(-1.65,7.73,5.62,1.6,1.99,.42,"quarry")
    block(-1.65,7.73,5.91,1.81,2.23,.26,"marl")
    for i in range(6):
        block(-4.7+i*2.52,7.96,7.02,2.49,2.4,1.14)
    for i in range(12):
        block(10.37, 9.46, .44+i*.92,3.07,4.43,.92)
    block(8.6, 15.7, .167,5.51,4.56,1.29, "honey")
    block(8.6, 15.7, .793,5.31,4.33,.155, "quarry")
    # Fallen fragments and low clumps of rock spilling onto the path.
    for i in range(19):
        size=uniform(.21,.75)
        block(R.choice((-1.46, 6.41))+uniform(-1.23,.82),uniform(4,14),size*.38,
              size*1.24,size,size,turn=uniform(-1,1),roll=uniform(-.43,.35))
    fragments = bmesh.new()
    for i in range(329):
        x,z = uniform(-3,8), uniform(.5,14)
        size = uniform(.04,.21) * (.42 if .23<x<3.3 else 1.0)
        bmesh.ops.create_icosphere(fragments, subdivisions=2, radius=1,
            matrix=film.placement((x,-z,.022), (uniform(-.24,.24),0,uniform(-3,3)), (size,size*.66,size*.65)))
    ground = weathered(groups)
    ground.append(film.bm_object("Rubble","quarry",fragments))
    ground.append(film.heightfield("Blown sand","dune_sand",-9,12,-14.15,4,100,
                   lambda x,y: -.066+.029*math.cos(5*x+2*y)+.09*math.sin(.74*x+1.45*y)+
                   min(1,max(0,abs(x-1.2)-1.7)*.35)*(.353+.12*math.sin(3*x+1.71*y))))
    return ground


def temple():
    # Small, repeatable abandoned way station with broken columns.
    mesh = bmesh.new()
    film.bm_box(mesh, (0, 0, -1.3), (23, 14, 3))
    for j in range(6):
        film.bm_box(mesh, (0,-7-j*.71,-1.63-j*.25),(15,.84,3.2))
    parts = []
    for y in (-4, 3):
        for x in (-9, -5, -2, 2, 5, 9):
            count=6 if x < 1 else R.randint(1,5)
            for i in range(count):
                r = 1.07 if i == 0 else .81 - i*.035
                parts.append(bm.cylinder("Drum", "marl", (x,y,i*1.1), (x,y,i*1.1+1.094), r, r-.02, 16))
            if count == 6:
                parts.append(bm.cylinder("Bell","quarry",(x,y,6.52),(x,y,7.62),.64,1.27,18))
                film.bm_box(mesh, (x,y,7.86), (2.68,2.42,.53))
        film.bm_box(mesh, (-5.6,y,8.72), (9.9,2.36,1.2))
    for i in range(87):
        film.bm_box(mesh,(uniform(-14,14),uniform(-9,10),uniform(0,.74)),(uniform(.9,2.3),1,.88),
                    (uniform(-.5,.5),uniform(-.5,.5),uniform(-2,2)))
    return parts+weathered({"honey":mesh},.041)


def horizon():
    # Match the perimeter of the existing 600 m square height field, then
    # fade to dunes, rocky ridges and a far escarpment. Overlap the boundary
    # underneath the walkable terrain, so no flat horizon can show through.
    mesh = bmesh.new()
    segments = 448
    previous = []
    for ring in range(77):
        d = 278 + ring*5 + .149*ring*ring
        row = []
        for i in range(segments):
            angle = 2 * math.pi * i/segments
            x, y = C(angle), S(angle)
            scale = d/max(abs(x),abs(y))
            x, y = x * scale, y * scale
            rock = Vector((x*.0034,y*.0034,7.2))
            field = noise.fractal(rock, .86, 2.09, 5) + .6*noise.noise(rock*.27)
            extent = 1 - math.exp(-max(0,d-369)/250)
            high = 42 * extent * max(.05, 1 + field)
            h = 8 + 6*noise.noise(rock*2.7) + high
            if d < 334:
                h = film.dune_height(x,y) + (d-298)*.34
            row.append(mesh.verts.new((x,y,h)))
        if previous:
            for j in range(segments):
                k=(j+1)%segments
                mesh.faces.new((previous[j],row[j],row[k],previous[k]))
        previous=row
    return [film.bm_object("Desert mountains","dune_sand",mesh,True)]


def export(name, parts, metres):
    obj=film.join_keep_uv(name, parts)
    if name == "Causeway":
        # The FBX coordinate conversion reverses the horizontal axis across
        # the lens. Keep the large pylon on the left of the frame.
        obj.data.transform(Matrix.Diagonal((-1,1,1,1)))
        obj.data.flip_normals()
    obj.data.validate(clean_customdata=False)
    obj.data.update()
    if metres:
        film.world_uv(obj, metres)
    if not obj.data.uv_layers or not all(math.isfinite(v) for co in obj.data.vertices for v in co.co):
        raise ValueError("Invalid geometry for " + name)
    film.export_counted(name, [obj])


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument("--stage", type=Path, required=True)
    args = cli.parse_args(sys.argv[sys.argv.index("--") + 1:])
    out = args.stage.resolve()
    if not bpy.app.background or any(p.name.casefold()=="assets" for p in (out, *out.parents)):
        raise ValueError("Run in background and stage outside Assets.")
    out.mkdir(parents=True,exist_ok=False)
    bm.OUT = str(out)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    export("Watchman",seated(), .35)
    export("Causeway",platform(), 2.7)
    export("Horizon",horizon(), 36)
    export("Ruin",temple(), 3.8)
    palm = film.date_palm("Palm", (0,0),1.25,9.3,.72,16)
    export("Palm",palm[:6],None)


if __name__ == "__main__":
    main()
