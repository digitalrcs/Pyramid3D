"""Sculpt the sanctuary figures and winged sun, in metres. Stage outside the Unity project.
blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_sanctum.py -- --out Builds/Sanctum
Publish Guardian and Akh into Models/Sanctum. Ammit replaces Models/decor_ammit.fbx.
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


def muzzle(stations):
    """Elliptical jaw and brow sections along the nose, pointing toward -Y."""
    mesh = bmesh.new()
    rings = [[mesh.verts.new((w*C(k*TAU/24), y, z + h*S(k*TAU/24))) for k in range(24)]
             for y, z, w, h in stations]
    for a,b in zip(rings,rings[1:]):
        for k in range(len(a)):
            mesh.faces.new((a[k-1],a[k],b[k],b[k-1]))
    mesh.faces.new(rings[0])
    mesh.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(mesh,faces=mesh.faces[:])
    add(bm.finish(bm.mesh_object("Carving",mesh),DARK))


def fused(name,budget,pitch=.005):
    core = bm.join(name,PARTS)
    bm.select_only([core])
    core.data.remesh_voxel_size = pitch
    bpy.ops.object.voxel_remesh()
    modifier = core.modifiers.new("Polish","SMOOTH")
    modifier.factor, modifier.iterations = .68, 5
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    modifier = core.modifiers.new("Carve","DECIMATE")
    modifier.ratio = min(1,budget / len(core.data.polygons))
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    core.data.validate(clean_customdata=False)
    core.data.update()
    PARTS.clear()
    return core


def lozenge(mat,x,y,z,rx,rz):
    # A closed diamond with four shallow facets, fully in front of
    # the plinth face. At grazing angles a facet still catches the light.
    mesh = bmesh.new()
    rings = []
    for depth,span in ((.004,1),(-.005,.95)):
        rings.append([mesh.verts.new((x+dx*rx*span,y+depth,z+dz*rz*span))
                      for dx,dz in ((0,-1),(1,0),(0,1),(-1,0))])
    centre = mesh.verts.new((x,y-.008,z))
    a,b = rings
    for i in range(4):
        mesh.faces.new((a[i-1],a[i],b[i],b[i-1]))
        mesh.faces.new((b[i-1],b[i],centre))
    mesh.faces.new(a)
    bmesh.ops.recalc_face_normals(mesh,faces=mesh.faces[:])
    add(bm.finish(bm.mesh_object("Lozenge", mesh), mat, smooth=False))


def guardian():
    PARTS.clear()
    # Upright, alert jackal. Wide haunches, tapered rib cage and elevated ears.
    loft([(0,.15,.365,.227,.35), (0,.17,.507,.239,.38), (0,.135,.65,.175,.297),
          (0,.052,.821,.162,.249), (0,-.062,.963,.197,.264),(0,-.099,1.097,.213,.238),
          (0,-.126,1.193,.183,.175), (0,-.159,1.331,.143,.15), (0,-.188,1.46,.119,.109)])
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
    # The Met, (object 544075) is the profile reference.
    # Run the brow forward into the bridge, without a round forehead.
    muzzle([(-.043,1.495,.086,.102),(-.147,1.493,.152,.158),
            (-.226,1.484,.158,.15),(-.29,1.472,.15,.138),
            (-.362,1.468,.115,.108),(-.432,1.458,.092,.087),
            (-.513,1.458,.074,.064),(-.627,1.46,.049,.045),
            (-.655,1.464,.04,.035)])
    muzzle([(-.21,1.401,.102,.089),(-.302,1.405,.118,.082),
            (-.372,1.404,.101,.05),(-.49,1.402,.074,.031),
            (-.576,1.404,.052,.022),(-.624,1.418,.041,.019)])
    # The line from shoulder blade to elbow, the sternum and a narrow
    # bridge of the nose survive the final polish of the basalt.
    bead(DARK,(0,-.273,1.046),(.136,.101,.204),24)
    for s in (-1,1):
        bar(DARK,(s*.158,-.013,1.121),(s*.162,-.226,.928),.084,.073)
        bead(DARK,(s*.114,-.293,1.526),(.055,.101,.029),20).rotation_euler[2]=-.354*s
    add(bm.finish(fused("Jackal",13100),DARK))
    # Polished obsidian nose and a slender inlaid mouth line.
    bead("obsidian",(0,-.647,1.477),(.046,.028,.025),24)
    for s in (-1,1):
        bead("black",(s*.024,-.666,1.482),(.009,.008,.006),12)
        wire("obsidian",[(s*.018,-.644,1.435),(s*.052,-.598,1.422),
             (s*.069,-.511,1.413),(s*.087,-.423,1.411),
             (s*.105,-.356,1.404),(s*.12,-.315,1.41)],.004,[.16,1,1,1,1,.08])
        # Recessed auricle with two tapering ridges, framed by dark stone.
        wire("obsidian",[(s*.095,-.213,1.617),(s*.121,-.196,1.688),
             (s*.158,-.147,1.795),(s*.18,-.111,1.896)],.026,[.47,1.56,1.03,.05])
        wire("gilt",[(s*.069,-.205,1.639),(s*.087,-.192,1.715),
             (s*.131,-.144,1.814),(s*.174,-.11,1.906)],.005,[.45,.99,.67,.12])
        x = s*.108
        eye=bead("obsidian",(s*.125,-.345,1.496),(.043,.013,.015),20)
        eye.rotation_euler[2] = .66*s
        eye.rotation_euler[1] = -.155*s
        bead("amber",(s*.123,-.359,1.496),(.015,.009,.012),16)
        bead("black",(s*.13,-.364,1.497),(.009,.006,.01),14)
        wire("electrum",[(s*.086,-.39,1.491),(s*.112,-.369,1.51),
            (s*.142,-.348,1.512),(s*.159,-.318,1.51),
            (s*.164,-.272,1.518)],.004,[.11,.94,1,.94,.08])
        wire("gilt",[(s*.082,-.389,1.486),(s*.119,-.372,1.477),
            (s*.155,-.325,1.491),(s*.158,-.251,1.508)],.003,[.09,1,.77,.12])
        wire("gilt",[(s*.055,-.394,1.546),(s*.103,-.385,1.551),
            (s*.156,-.333,1.555),(s*.161,-.205,1.573)],.005,[.46,1.13,1.02,.09])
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
        lozenge("turquoise" if i%2 else "gilt",x,-.671,.189,.026,.079)
    for s in (-1,1):
        for i in range(10):
            y = -.575+.128*i
            for j in range(2):
                obj = tablet("faience" if j else "gilt",(s*.455,y,.135+j*.078),(.013,.049,.071),.003)
                obj.rotation_euler[0] = .58*s*(1-2*j)


def ammit():
    """A single carved body on an inscribed base, with enamel eyes and collar."""
    PARTS.clear()
    bm.COLOURS["riverstone"]=(.12,.22,.18)
    bm.COLOURS["tusk"]=(.72,.59,.32)
    # Heavy barrel hips, sloping back and a lion's deep rib cage.
    bead(DARK,(0,.34,.683),(.24,.315,.258),26)
    bead(DARK,(0,.05,.73),(.211,.32,.203),26)
    bead(DARK,(0,-.19,.792),(.223,.264,.297),26)
    bead(DARK,(0,-.279,.944),(.20,.19,.199),24)
    for s in (-1,1):
        bead(DARK,(s*.14,.335,.613),(.114,.209,.21))
        loft([(s*.163,.43,.31,.077,.106),(s*.157,.46,.438,.072,.075),
              (s*.162,.465,.534,.077,.093),(s*.145,.35,.688,.099,.155)])
        bead(DARK,(s*.142,-.12,.799),(.103,.137,.23))
        loft([(s*.157,-.326,.32,.048,.069),(s*.146,-.27,.415,.043,.058),
              (s*.143,-.189,.626,.065,.054),(s*.146,-.192,.848,.084,.121)])
        bead(DARK,(s*.15,-.354,.354),(.08,.126,.054),20)
        for d in (-1,0,1):
            bead(DARK,(s*.15+d*.042,-.442,.34),(.032,.056,.035),14)
            bead(DARK,(s*.162+d*.047,.329,.338),(.038,.059,.034),14)
        bead(DARK,(s*.092,-.423,1.143),(.065,.088,.064),18)
        bar(DARK,(s*.073,-.451,1.132),(s*.044,-.738,1.111),.036,.015)
    wire(DARK,[(0,.621,.73),(-.034,.691,.702),(-.089,.698,.522),(-.174,.663,.482)],.031,[1,.95,.65,.09])
    muzzle([(-.226,1.043,.13,.105),(-.343,1.08,.166,.129),(-.437,1.096,.151,.102),
            (-.545,1.076,.119,.068),(-.67,1.077,.086,.049),(-.76,1.078,.097,.047),
            (-.841,1.087,.078,.049),(-.882,1.088,.052,.041)])
    body = bm.finish(fused("HewnBody",7900,.006),"riverstone")
    muzzle([(-.35,1.003,.115,.075),(-.456,.993,.123,.037),
            (-.612,.988,.091,.028),(-.754,.988,.082,.025),(-.852,.992,.065,.026),
            (-.881,1.003,.037,.021),(-.892,1.009,.006,.009)])
    PARTS[-1].data.materials.clear()
    bm.finish(PARTS[-1],"riverstone")
    PARTS.append(body)
    for s in (-1,1):
        # The jawline is sprung open. Larger interlocking teeth interrupt
        # the smaller ones. A raised band traces the lower jaw.
        for k in range(15):
            t=k/14
            x=s*(.105-.046*t+.005*C(k*TAU/6))
            y=-.531-.344*t
            z=1.03+.015*t
            size=.024+.015*(k in (2,9,13))+.007*C(k*.9)
            bar("tusk",(x,y,z+.013),(x*.94,y+.004,z-size),.0085,.0008,9)
            if k<14:
                z=1.0+.004*t
                bar("tusk",(x*.93,y-.012,z-.009),(x*.98,y-.01,z+.019+.012*(k==4)),.007,.001,8)
        wire("electrum",[(s*.121,-.43,.991),(s*.113,-.545,.986),(s*.091,-.653,.984),
            (s*.08,-.779,.984),(s*.041,-.876,.997)],.004,[.15,.85,1,.77,.1])
        bead("obsidian",(s*.137,-.469,1.151),(.025,.03,.021))
        bead("amber",(s*.148,-.484,1.154),(.013,.01,.015),16)
        bead("black",(s*.155,-.493,1.156),(.004,.004,.013),14)
        wire("riverstone",[(s*.112,-.508,1.159),(s*.136,-.49,1.173),
            (s*.154,-.467,1.177),(s*.168,-.391,1.142)],.012,[.27,1,1,.11])
        bead("obsidian",(s*.04,-.845,1.127),(.017,.025,.009),14)
        # Raised scutes above the eyes and down the muzzle.
        for j in range(7):
            r=.031-j*.0021
            bead("riverstone",(s*(.102-j*.009),-.43-j*.055,
                 (1.193,1.18,1.14,1.127,1.125,1.12,1.119)[j]),(r*.71,.039,.009),12)
        for j in range(3):
            x=.15*s + (j-1)*.042
            bar("gilt",(x,-.475,.345),(x,-.51,.318),.012,.002,9)
        for z in (.398,.421):
            loop("gilt",(s*.15,-.287,z),.061,.006,(.94,1.21,1),True)
    for j in range(9):
        y=-.09+j*.071
        z=(1.06,1.032,.995,.962,.938,.937,.933,.925,.89)[j]
        for side in (-1,0,1):
            bead("riverstone",(.081*side,y,z-.02*abs(side)),(.039,.056,.027),12)
    # Gold and faience gorget, swept down over the shoulders.
    for i in range(24):
        a=TAU*i/24
        start=(.19*S(a),-.295+.154*C(a),.967+.102*C(a))
        end=(.262*S(a),-.246+.182*C(a),.829+.098*C(a))
        bar(("gilt","lapis","turquoise")[i%3],start,end,.021,.022,10)
    for i in range(3):
        z=.944-i*.044
        path=[(.222*S(a),-.256+.185*C(a),z+.104*C(a)) for a in (TAU*j/30 for j in range(32))]
        wire("gilt" if i!=1 else "lapis",path,.011)
    tablet(DARK,(0,0,.153),(.745,1.543,.306),.029)
    for h,w,a,m in ((.02,.788,.038,"gilt"),(.064,.769,.054,"lapis"),
                    (.096,.77,.017,"electrum"),(.264,.759,.016,"gilt"),
                    (.293,.787,.035,"gilt")):
        tablet(m,(0,0,h),(w,w+.8,a),.005)
    for i in range(11):
        lozenge("gilt" if i%2 else "turquoise",(i-5)*.058,-.781,.181,.024,.067)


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
    for name,fn in (("Guardian",guardian),("Akh",sun),("Ammit",ammit)):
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
