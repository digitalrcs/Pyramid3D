"""Sculpt the two architectural models, in metres. Stage outside the Unity project.
blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_sanctum.py -- --out Builds/Sanctum
"""
import argparse
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_models as bm
from build_story_relics import PARTS, TAU, S, C, add, bar, bead, inlay, loop, ray, rosette, tablet, wire

DARK = "royal_basalt"
bm.COLOURS[DARK] = (.06, .09, .11)


def loft(stations):
    # Stacked cross sections with sloping back, waist and shoulder curves.
    mesh = bmesh.new()
    rings = []
    for x, y, z, a, b in stations:
        rings.append([mesh.verts.new((x+a*C(i*TAU/36),y+b*S(i*TAU/36),z)) for i in range(36)])
    for low, high in zip(rings, rings[1:]):
        for i in range(36):
            mesh.faces.new((low[i-1],low[i],high[i],high[i-1]))
    mesh.faces.new(rings[0])
    mesh.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(mesh,faces=mesh.faces[:])
    add(bm.finish(bm.mesh_object("Sculpt",mesh),DARK))


def guardian():
    PARTS.clear()
    # Upright, alert jackal. Wide haunches, tapered rib cage and elevated ears.
    loft([(0,.15,.365,.227,.35), (0,.17,.507,.239,.38), (0,.135,.65,.175,.297),
          (0,.052,.821,.162,.249), (0,-.062,.963,.197,.264),(0,-.099,1.097,.213,.238),
          (0,-.126,1.193,.183,.175), (0,-.159,1.331,.123,.148), (0,-.188,1.46,.119,.109)])
    for s in (-1, 1):
        bead(DARK,(s*.169,.17,.608),(.137,.268,.239),24).rotation_euler[0] = -.35
        bead(DARK,(s*.205,.325,.49),(.083,.17,.117))
        bead(DARK,(s*.225,.007,.441),(.079,.204,.057),20)
        bead(DARK,(s*.137,-.108,1.005),(.102,.15,.203),24)
        loft([(s*.128,-.303,.425,.058,.077),(s*.125,-.255,.55,.047,.058),
              (s*.119,-.211,.844,.062,.074),(s*.131,-.177,1.022,.091,.111)])
        bead(DARK,(s*.132,-.344,.44),(.074,.142,.053),24)
        for digit in (-1,0,1):
            bead(DARK,(s*.133+digit*.045,-.442,.436),(.03,.066-.009*abs(digit),.039))
        # Ears are oval cones, angled out and back.
        loft([(s*.09,-.156,1.535,.071,.057),(s*.132,-.133,1.704,.067,.047),
              (s*.179,-.093,1.891,.028,.019),(s*.187,-.088,1.948,.006,.008)])
    wire(DARK,[(0,.415,.671),(-.044,.636,.47),(-.16,.586,.38),
          (-.305,.328,.429),(-.321,.112,.411),(-.295,-.261,.419)],.064,[1.24,1,.94,.87,.6,.07])
    bead(DARK,(0,-.195,1.486),(.18,.197,.189),36)
    bead(DARK,(0,-.261,1.425),(.152,.145,.127),28)
    for s in (-1,1):
        bead(DARK,(s*.089,-.324,1.534),(.081,.071,.043)).rotation_euler[1] = -.18*s
    bar(DARK,(0,-.345,1.458),(0,-.579,1.423),.106,.057,32)
    bead(DARK,(0,-.512,1.418),(.07,.089,.064))
    bar(DARK,(0,-.31,1.39),(0,-.542,1.378),.083,.049,24)
    # Fuse the sculpt before adding separate precious metal work.
    core = bm.join("Jackal",PARTS)
    bm.select_only([core])
    core.data.remesh_voxel_size = .007
    bpy.ops.object.voxel_remesh()
    modifier = core.modifiers.new("Polish", "SMOOTH")
    modifier.factor, modifier.iterations = .74, 6
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    modifier = core.modifiers.new("Lod", "DECIMATE")
    modifier.ratio = min(1, 8250/len(core.data.polygons))
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    # Decimation can collapse opposed faces into a duplicate at a crease.
    # Remove those before joining jewellery. Recheck the completed mesh below.
    core.data.validate(clean_customdata=False)
    core.data.update()
    PARTS.clear()
    add(bm.finish(core,DARK))
    # Gold inlaid eyes, brow stripes, tips and mouth crease.
    bead("obsidian",(0,-.592,1.44),(.059,.035,.037),20)
    for s in (-1,1):
        x = s*.108
        eye=bead("electrum",(x,-.359,1.497),(.054,.021,.022),20)
        eye.rotation_euler[2] = .49*s
        eye.rotation_euler[1] = -.16*s
        bead("obsidian",(s*.103,-.379,1.498),(.011,.009,.018))
        wire("gilt",[(s*.045,-.411,1.504),(s*.097,-.393,1.55),
            (s*.153,-.35,1.549),(s*.184,-.227,1.574)],.009,[.5,1.21,1.12,.15])
        wire("gilt",[(s*.05,-.566,1.389),(s*.088,-.467,1.387),
            (s*.101,-.403,1.4),(s*.125,-.322,1.406)],.004,[.8,1,1,.14])
        wire("electrum",[(s*.082,-.188,1.64),(s*.123,-.19,1.715),
            (s*.157,-.138,1.826),(s*.184,-.105,1.92)],.016,[1,1.6,.98,.05])
        for digit in (-1,0,1):
            bead("gilt",(x+s*.026+.045*digit,-.502+.009*abs(digit),.431),(.012,.015,.009),12)
        for z in (.51,.535):
            loop("gilt",(s*.127,-.26,z),.066,.009,(.91,1.14,1),True)
    # Pectoral collar is raised at the back and slopes down the chest.
    for i,(r,metal) in enumerate(zip((.163,.177,.193,.209,.225,.24,.255),
            ("gilt","lapis","turquoise","gilt","carnelian","lapis","electrum"))):
        band=loop(metal,(0,-.15,1.303-.021*i),r,.013,(1,1.14,1),True)
        band.rotation_euler[0] = .36
    for i in range(15):
        a = -1.3 + i*2.6/14
        x,y,z = .242*S(a),-.15-.26*C(a),1.192-.098*C(a)
        bead("turquoise" if i%2 else "gilt",(x,y,z),(.018,.014,.037))
    rosette(0,-.411,1.082,.076,"carnelian")
    # Chamfered black base with projecting gold moldings and enamel recesses.
    tablet(DARK,(0,0,.188),(.9,1.32,.372),.035)
    for z,h,m,w in ((.018,.036,"gilt",.942),(.063,.063,"lapis",.927),
                    (.094,.019,"electrum",.932),(.29,.015,"gilt",.941),
                    (.314,.036,"faience",.921),(.35,.048,"gilt",.954),(.376,.021,DARK,.91)):
        tablet(m,(0,0,z),(w,w+.42,h),.007)
    for i in range(13):
        x=(i-6)*.063
        ray("turquoise" if i%2 else "gilt",x,.109,math.pi/2,.0,.161,.027,-.667,.014)
    for s in (-1,1):
        for i in range(10):
            y = -.575+.128*i
            for j in range(2):
                obj = tablet("faience" if j else "gilt",(s*.455,y,.135+j*.078),(.013,.049,.071),.003)
                obj.rotation_euler[0] = .58*s*(1-2*j)


def sun():
    PARTS.clear()
    for s in (-1,1):
        def side(vertices):
            return [(s*x,z) for x,z in vertices]
        # Long pointed pinions with a double row of cloisonné feathers.
        inlay("gilt",side([(.42,-.27),(.73,.51),(4.7,.94),(4.46,.35),
                          (3.45,-.25),(2,-.53),(.85,-.61)]),0,.13,.024)
        wire("electrum",[(s*x,-.067,z) for x,z in
                          ((.42,.45),(1.9,.61),(3.7,.81),(4.7,.94))],.048,[1.12,1,.81,.25])
        for i in range(19):
            a = i/19
            x = .7+3.16*a
            z = .49+.385*a
            edge = (x+.187,z+.021)
            v = -.56+.68*a*a+.23*a**4
            dx = .088+.49*a
            inlay(("lapis","faience","lapis","turquoise")[i%4],
                  side([(x,z-.32),(edge[0]-.033,edge[1]-.32),
                        (x+dx+.163,v+.087),(x+dx+.063,v+.019),(x+dx,v+.073)]),-.075,.052,.013)
            inlay(("lapis","carnelian","turquoise")[i%3],
                  side([(x,z),(x+.151,z+.021),(x+.223,z-.29),(x+.135,z-.364),(x+.059,z-.289)]),
                  -.094,.075,.018)
        for i in range(4):
            x,z = 3.93+.092*i,.32+.14*i
            inlay("faience" if i%2 else "lapis",
                  side([(x,z),(x+.368,z+.016),(4.61,.895),(x+.031,z+.14)]),-.081,.048,.012)
    for r,g,y,mat in ((.76,.082,-.043,"gilt"),(.65,.039,-.138,"turquoise"),(.581,.028,-.16,"electrum")):
        loop(mat,(0,y,0),r,g)
    bead("garnet",(0,-.095,0),(.655,.241,.655),36)
    for i in range(24):
        a = TAU*i/24
        ray("electrum",0,0,a,.29,.575,.033,-.324,.026)
        bead("turquoise",(.76*C(a),-.124,.76*S(a)),(.044,.023,.044),12)
    bead("gilt",(0,-.315,0),(.318,.121,.318),32)
    for side in (-1,1):
        x = side*.975
        wire("gilt",[(x,-.13,-.45),(x,-.19,-1.08),(side*.751,-.18,-1.03),
                     (side*.646,-.16,-.799)],.065,[1,1,.88,.09])


def main():
    if not bpy.app.background:
        raise RuntimeError("Use a fresh background process.")
    parser = argparse.ArgumentParser()
    parser.add_argument("--out",type=Path,required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    out = args.out.resolve()
    if HERE.parent / "Assets" in (out, *out.parents):
        raise ValueError("Stage outside Assets first.")
    out.mkdir(exist_ok=False,parents=True)
    bm.OUT = str(out)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    report = {}
    for name,fn in (("Guardian",guardian),("Akh",sun)):
        fn()
        obj = bm.join(name, PARTS)
        mesh = obj.data
        if mesh.validate(verbose=True):
            raise ValueError("Invalid mesh for "+name)
        mesh.calc_loop_triangles()
        n = len(mesh.loop_triangles)
        if n > 48000 or not mesh.uv_layers or not all(math.isfinite(a) for v in mesh.vertices for a in v.co):
            raise ValueError(f"{name}: check geometry / triangle count {n}")
        report[name] = dict(triangles=n, materials=[m.name for m in mesh.materials],
                            extent=[round(t,5) for t in obj.dimensions])
        bm.export(name,[obj])
    print(json.dumps(report,indent=2))
    (out / "sanctum.json").write_text(json.dumps(report,indent=2),encoding="utf-8")


if __name__ == "__main__":
    main()
