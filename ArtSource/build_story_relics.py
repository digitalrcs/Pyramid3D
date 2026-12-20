"""Original inlaid miniatures for the eighteen story relics.

Run in a separate Blender process, never in the artist's open scene.
blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_story_relics.py -- --out Builds/Relics
A new staging directory and the six game level files are required.
"""
import argparse
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector, Matrix

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_models as bm

bm.COLOURS.update({
    "alabaster": (.9,.86,.74), "carnelian": (.63, .13, .04), "turquoise": (.05, .69, .67),
    "faience": (.012, .37, .42), "gilt": (.93, .61, .20),
    "electrum": (.97, .84, .51), "garnet": (.57, .045, .03),
})
TAU = 2 * math.pi
S, C = math.sin, math.cos
PARTS = []


def add(piece):
    PARTS.append(piece)
    return piece


def bead(mat, pos, radii, n=16):
    return add(bm.sphere("Cabochon", mat, pos, radii, n, max(6, n // 2)))


def bar(mat, start, end, radius, tip=None, sides=12):
    return add(bm.cylinder("Fillet", mat, start, end, radius, tip, sides))


def loop(mat, pos, radius, gauge, scale=(1, 1, 1), flat=False):
    return add(bm.torus("Setting", mat, pos, radius, gauge, (0 if flat else 90, 0, 0), scale, 32))


def tablet(mat, pos, size, bevel=.008):
    return add(bm.box("Inlay", mat, pos, size, bevel))


def wire(mat, pts, r, taper=None):
    curve = bpy.data.curves.new("Gold wire", "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth, curve.bevel_resolution, curve.use_fill_caps = r, 1, True
    arc = curve.splines.new("NURBS")
    arc.points.add(len(pts) - 1)
    for i, pt in enumerate(pts):
        arc.points[i].co = (*pt, 1)
        if taper is not None:
            arc.points[i].radius = taper[i]
    arc.order_u = min(len(pts), 4)
    arc.use_endpoint_u = True
    arc.resolution_u = 4
    obj = bm.link(bpy.data.objects.new("Wire", curve))
    bm.select_only([obj])
    bpy.ops.object.convert(target="MESH")
    add(bm.finish(bpy.context.view_layer.objects.active, mat))


def inlay(mat, outline, y=0, thick=.016, bevel=.002):
    # Rounded metal cloison or stone plaque. The design lies in XZ, facing -Y.
    mesh = bmesh.new()
    a, b = [[mesh.verts.new((x, y + sign * thick / 2, z)) for x, z in outline] for sign in (-1, 1)]
    mesh.faces.new(a)
    mesh.faces.new(list(reversed(b)))
    for i in range(len(a)):
        mesh.faces.new((a[i-1], a[i], b[i], b[i-1]))
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces[:])
    if bevel:
        bmesh.ops.bevel(mesh, geom=mesh.edges[:], offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    add(bm.finish(bm.mesh_object("Enamel", mesh), mat, smooth=False))


def ray(mat, x, z, angle, a, b, w, y, thick=.008):
    inlay(mat, [(x + C(angle)*t - S(angle)*v, z + S(angle)*t + C(angle)*v)
                for t, v in ((a, 0), (.36*b + .64*a, w), (b, 0), (.36*b + .64*a, -w))],
          y, thick, min(.0015, w / 4))


def rosette(x, y, z, r, stone="carnelian"):
    bar("gilt", (x, y + .009, z), (x, y - .009, z), r, sides=32)
    loop("electrum", (x, y - .01, z), .90*r, r * .082)
    bead(stone, (x, y - .011, z), (.72*r, .29*r, .72*r), 24)


def wings(z, spread=.28):
    for side in (-1, 1):
        def half(points):
            return [(side * x * spread, h + z) for x, h in points]
        inlay("gilt", half([(.16, .026), (.58, .061), (1, .105), (.93, .04), (.72, -.025), (.32, -.078), (.15, -.033)]))
        for i in range(8):
            u = i / 8
            x = .22 + u * .62
            t = .024 + u * .055
            h = -.06 + (.088 * u * u)
            inlay(("lapis", "faience", "turquoise", "carnelian")[i % 4],
                  half([(x, t), (x + .051, t + .005), (x + .144, h + .014), (x + .089, h + .006)]),
                  -.011, .009, .001)
        wire("electrum", [(side*spread*x,-.011,z+h) for x,h in ((.18,.024),(.5,.06),(.88,.089),(.98,.104))], .005)


def scarab(jade=False):
    if not jade:
        wings(.19, .30)
        rosette(0, -.012, .314, .046)
    else:
        loop("electrum", (0, .02, .176), .145, .008, (.91,1.09,1))
        rosette(0, 0, .322, .032, "jade")
    bead("gilt", (0,0,.147), (.105,.049,.126), 28)
    bead("faience" if not jade else "jade", (0,-.015,.241), (.061,.049,.047))
    bead("gilt", (0,-.027,.264), (.039,.034,.029))
    for side in (-1, 1):
        body = bead("jade" if jade else "electrum", (side*.041,-.038,.126), (.05,.047,.093), 28)
        body.rotation_euler[1] = side * .12
        bead("obsidian", (side*.039, -.061, .253), (.008,.006,.008))
        for k in range(3):
            z = .223 - .065*k
            wire("gilt", [(side*.079,-.011,z), (side*.132,-.028,z+.008),
                 (side*(.157-.011*k),-.013,z+.061-.067*k)], .012, [1.1,.84,.32])
        for k in range(2):
            x = .034 + .022*k
            wire("gilt" if jade else "faience", [(side*x,-.074,.188),(side*(x+.008),-.095,.135),
                 (side*(x-.018),-.077,.07)], .003)
    wire("lapis", [(0,-.054,.043),(0,-.079,.137),(0,-.059,.225)], .006)
    wire("electrum", [(-.084,-.04,.186),(0,-.107,.214),(.084,-.04,.186)], .009)


def sacred_bird(heron=False):
    plumage, neck = ("bronze", "gilt") if heron else ("ivory", "obsidian")
    bar("faience", (0,0,0), (0,0,.018), .126, .119, 32)
    loop("gilt", (0,0,.017), .114, .007, flat=True)
    for sign in (-1, 1):
        x = sign*.039
        bar("gilt", (x,.014,.018),(x,0,.145),.008,.011)
        bar("gilt", (x,0,.02),(x-.055,-.016,.02),.008,.004)
    bead(plumage, (.018,0,.174), (.123,.056,.075), 24)
    for side in (-1, 1):
        wing = bead("faience", (.032,side*.048,.177), (.107,.014,.047))
        wing.rotation_euler[1] = .19
        for i in range(5):
            a = -.22 - .105*i
            ray("gilt" if i%2 == 0 else plumage, -.034 + .016*i,.189 + .004*i,a,0,.14,.009,side*.063)
    wire(neck, [(-.057,0,.156),(-.117,0,.21),(-.097,0,.257),(-.026,0,.32),(-.106,0,.356)],
         .031, [1.7,1.2,.84,.66,.7])
    bead(neck,(-.101,0,.351),(.042,.033,.036))
    for side in (-1, 1):
        bead("electrum",(-.105,side*.031,.355),(.012,.006,.012))
        bead("obsidian",(-.107,side*.037,.355),(.006,.003,.006))
    if heron:
        bar("gilt", (-.128,0,.35),(-.273,0,.333),.012,.001)
        for k in range(2):
            wire("turquoise",[(-.085,0,.365),(-.025,0,.39),(.04,0,.346+.02*k)],.008,[1,.8,.08])
    else:
        wire("obsidian",[(-.13,0,.35),(-.184,0,.33),(-.226,0,.27),(-.24,0,.23)],.014,[1.2,1,.5,.08])


def disk(solar=False):
    z = .206
    if solar:
        wings(z, .307)
    else:
        for x in (-1,1):
            wire("gilt", [(0,0,.036),(.18*x,0,.069),(.222*x,0,.214),(.145*x,0,.366)],
                 .026, [1.6,1,.5,.08])
        tablet("lapis",(0,0,.021),(.182,.091,.036))
    rosette(0,-.016,z,.154, "garnet" if solar else "amber")
    for i in range(24):
        ray(("electrum","carnelian","gilt","turquoise")[i%4], 0,z,i*TAU/24,.073,.133,.009,-.062)
    rosette(0,-.071,z,.061,"amber" if solar else "carnelian")



def prayer():
    # A river-stela with a round head, raised rim, lotus and three waves.
    def border(r, low):
        return [(-r, low), (r, low)] + [(r*C(i*math.pi/18), .253+r*S(i*math.pi/18)) for i in range(19)]
    inlay("gilt", border(.141, .004), 0, .053, .007)
    inlay("lapis", border(.132, .014), -.016, .033, .004)
    for side in (-1,1):
        x = .111*side
        bar("electrum",(x,-.034,.047),(x,-.034,.255),.003)
        for z in (.048,.141,.254):
            bead("turquoise",(x,-.036,z),(.008,.004,.008))
    rosette(0,-.037,.326,.029)
    for i in range(5):
        a = .53 + .52*i
        ray("electrum",0,.159,a,0,.121,.024,-.038)
        ray(("faience","turquoise")[i%2],0,.159,a,.018,.114,.017,-.043,.005)
    for i in range(3):
        z = .049+.033*i
        wire("turquoise" if i != 1 else "electrum",
             [(-.091+.0182*k, -.035, z+(-.017 if k%2 else .017)) for k in range(11)], .004)
    tablet("gilt",(0,-.033,.143),(.19,.008,.009),.002)


def oil():
    # Faceted crystal flask with contrasting rolled handles and lotus collar.
    profile = [(.065,.015),(.077,.05),(.096,.16),(.087,.217),(.042,.26),(.038,.325)]
    for (r1,z1),(r2,z2) in zip(profile,profile[1:]):
        bar("crystal",(0,0,z1),(0,0,z2),r1,r2,16)
    bar("gilt",(0,0,.001),(0,0,.022),.084,.073,32)
    for r,z,m in ((.069,.025,"faience"),(.091,.162,"gilt"),(.087,.214,"turquoise"),
                  (.046,.257,"gilt"),(.039,.286,"lapis"),(.048,.322,"gilt")):
        loop(m,(0,0,z),r,.008,flat=True)
    for i in range(12):
        a = TAU*i/12
        wire("faience" if i % 2 else "gilt",[(C(a)*r,S(a)*r,z) for r,z in profile[0:3]],
             .009,[.8,1,.05])
    for s in (-1,1):
        wire("gilt",[(s*.039,0,.303),(s*.144,0,.333),(s*.135,0,.256),(s*.084,0,.207)],
             .013,[1.2,.87,.74,1.2])
    bar("lapis",(0,0,.318),(0,0,.35),.041,.035,24)
    bead("turquoise",(0,0,.356),(.043,.043,.028))


def moon():
    # Two arcs share their upper and lower tips.
    outline = [(.165*C(1.06+i*(TAU-2.12)/30),.2+.165*S(1.06+i*(TAU-2.12)/30)) for i in range(31)]
    outline += [(.084+.138*C(a),.2+.14*S(a)) for a in (math.pi*(1.5-i/24) for i in range(1,24))]
    inlay("silver", outline, 0, .048, .007)
    for i in range(15):
        a = 1.48+i*(TAU-2.96)/14
        r = .124-.014*C(a)
        bead("faience" if i%2 else "lapis",(r*C(a),-.024,.2+r*S(a)),(.009,.004,.009))
    rosette(.074,0,.2,.065,"pearl")
    for i in range(8):
        ray("electrum",.074,.2,i*TAU/8,.056,.104 if i%2==0 else .089,.01,0)
    wire("gilt",[(.078,0,.34),(.07,0,.31),(.074,0,.26)],.004)
    loop("electrum",(-.038,0,.365),.018,.005)


def star():
    # Cabochon with a six-rayed star, a fitted bezel and ruby compass points.
    z = .195
    loop("gilt",(0,.008,z),.178,.012,(.88,1,1))
    bead("gilt",(0,0,z),(.13,.046,.163),32)
    bead("sapphire",(0,-.024,z),(.121,.074,.152),32)
    for i in range(6):
        a = (i+.5)*TAU/6
        wire("pearl",[(.121*S(t)*C(a),-.028-.074*C(t),z+.152*S(t)*S(a))
                      for t in (0,.32,.64,.96,1.21)],.006,[1,.77,.46,.25,.04])
        rosette(.145*C(a),0,z+.166*S(a),.019,"garnet")
    bead("crystal",(0,-.098,z),(.014,.009,.014))
    loop("gilt",(0,.013,.387),.021,.005)


def wedjat():
    outline = [(-.224,.168),(-.145,.222),(-.079,.254),(-.004,.261),(.067,.241),(.152,.189),
               (.25,.159),(.232,.144),(.119,.151),(.017,.112),(-.05,.111),(-.113,.119)]
    inlay("gilt",outline,0,.04,.004)
    inlay("ivory",[(x*.86-.013,.179+(z-.179)*.77) for x,z in outline],-.021,.012,.002)
    rosette(-.039,-.031,.188,.064,"obsidian")
    bead("pearl",(-.058,-.052,.211),(.008,.004,.008))
    wire("faience",[(-.217,0,.241),(-.092,0,.324),(.012,0,.33),(.164,0,.239),(.228,0,.221)],
         .021,[.19,1.3,1.2,1,.29])
    inlay("gilt",[(-.109,.138),(-.052,.125),(-.073,.031),(-.132,-.029),(-.105,.043)],0,.023)
    inlay("lapis",[(-.1,.119),(-.067,.117),(-.082,.038),(-.117,-.006),(-.094,.051)],-.014,.007)
    wire("gilt",[(.002,.127,0),(.032,.055,0),(.104,.012,0),(.168,.038,0),(.17,.095,0),(.09,.094,0),(.128,.047,0)],
         .015,[1,1,.94,.84,.7,.58,.28])
    # Curl is drawn flat in XY, then stood upright.
    PARTS[-1].rotation_euler[0] = math.pi/2


def mask():
    # A resin face set against a striped ceremonial headdress.
    cloth = [(-.14,.023),(-.163,.079),(-.125,.19),(-.171,.258),(-.11,.351),(-.062,.377),(.062,.377),
             (.11,.351),(.171,.258),(.125,.19),(.163,.079),(.14,.023),(.063,.048),(0,.105),(-.063,.048)]
    inlay("lapis",cloth,0,.084,.008)
    for s in (-1,1):
        for i in range(11):
            z = .042+i*.029
            x = (.135,.153,.154,.14,.129,.123,.136,.153,.159,.137,.114)[i]
            inlay("electrum",[(s*.045,z+.026),(s*x,z),(s*(x-.004),z+.012),(s*.045,z+.04)],-.044,.008,.001)
        bead("gilt",(s*.088,-.071,.193),(.022,.022,.039))
    bead("amber",(0,-.067,.211),(.099,.077,.129),32)
    for s in (-1,1):
        x=s*.04
        bead("obsidian",(x,-.14,.222),(.03,.007,.012))
        bead("alabaster",(x,-.145,.222),(.024,.005,.008))
        bead("obsidian",(x,-.15,.222),(.009,.005,.009))
        wire("lapis",[(s*.012,-.144,.242),(x,-.142,.255),(s*.082,-.108,.24)],.005,[.88,1,.4])
        bar("obsidian",(x,-.143,.222),(s*.083,-.114,.232),.006,.002)
    bead("gilt",(0,-.145,.194),(.015,.017,.026))
    wire("carnelian",[(-.024,-.137,.164),(0,-.147,.155),(.024,-.137,.164)],.005,[.5,1.2,.5])
    loop("gilt",(0,-.05,.283),.102,.012,(1,.86,1),True)
    rosette(0,-.14,.291,.025,"turquoise")
    bar("gilt",(0,-.113,.121),(0,-.142,.046),.019,.025)
    for z in (.056,.078,.099):
        loop("faience",(0,-.161+.4*z,z),.022,.004,flat=True)


def reed():
    # Reed pen, with lotus finial, resting at an angle in a scribal palette.
    inlay("gilt",[(-.094,.008),(.075,.008),(.096,.052),(.082,.35),(.032,.361),
                  (-.042,.345),(-.075,.244)],.022,.04,.005)
    tablet("faience",(0,0,.192),(.12,.01,.287),.004)
    for z,ink in ((.095,"obsidian"),(.172,"carnelian")):
        rosette(-.029,-.012,z,.028,ink)
    def point(t):
        return (-.064+.182*t,-.055,.019+.38*t)
    bar("electrum",point(.1),point(.93),.016,.021,24)
    bar("gilt",point(0),point(.105),.001,.017)
    for t in (.12,.3,.7,.88):
        bar("lapis",point(t),point(t+.027),.021,.021)
    x,y,z = point(.9)
    for i in (-1,0,1):
        ray("gilt" if i else "turquoise",x,z,1.12+.47*i,0,.09,.019,y,.026)
    bead("carnelian",point(.9),(.024,.024,.02))


def pearl():
    loop("bronze",(0,0,.191),.162,.028)
    for side in (-1,1):
        loop("electrum",(0,side*.023,.191),.158,.006)
    for i in range(12):
        a = TAU*i/12
        x,z = .164*C(a),.191+.164*S(a)
        rosette(x,-.024,z,.012,"turquoise" if i%3 else "carnelian")
        if i%3==0:
            bar("gilt",(x,0,z),(x*.51,0,.191+.51*(z-.191)),.018,.022)
    bead("pearl",(0,0,.191),(.116,.116,.116),32)
    loop("gilt",(0,.01,.394),.028,.008)


def seal():
    bar("faience",(0,0,.075),(0,0,.301),.105,sides=36)
    for z in (.07, .298):
        bar("gilt",(0,0,z-.017),(0,0,z+.017),.122,sides=36)
        loop("carnelian",(0,0,z),.121,.005,flat=True)
    bar("gilt",(0,0,.014),(0,0,.352),.048,sides=24)
    loop("electrum",(0,0,.379),.04,.011)
    for i in range(9):
        a = TAU*i/9
        x,y = C(a)*.106,S(a)*.106
        bar("electrum",(x,y,.11),(x,y,.262),.006)
        loop("gilt",(x,y,.215),.022,.005).rotation_euler[2] = a + math.pi/2
        bar("gilt",(x,y,.138),(x,y,.19),.006)
        bar("gilt",(x-.018*S(a),y+.018*C(a),.192),(x+.018*S(a),y-.018*C(a),.192),.006)
        for z in (.108,.263):
            bead("lapis",(x,y,z),(.011,.011,.011),12)


def crown():
    for z,r,col in ((.014,.185,"gilt"),(.04,.181,"lapis"),(.066,.185,"gilt")):
        loop(col,(0,0,z),r,.018,flat=True)
    for i in range(16):
        a = TAU*i/16
        bead("turquoise",(.196*C(a),.196*S(a),.04),(.011,.011,.016),12)
    # Raised uraeus, flared enamel hood, banded breast and solar disk.
    wire("gilt",[(0,-.175,.031),(0,-.212,.142),(0,-.123,.213),(0,-.135,.288),(0,-.21,.316)],
         .024,[1.1,.9,1.1,1.3,1])
    for s in (-1,1):
        inlay("gilt",[(0,.115),(s*.041,.151),(s*.098,.22),(s*.085,.282),(s*.048,.301),(0,.298)],
              -.143,.029,.004)
        inlay("lapis",[(s*.028,.164),(s*.086,.225),(s*.074,.269),(s*.04,.28)],-.16,.009)
        bead("turquoise",(s*.054,-.167,.232),(.014,.009,.032))
    for i in range(7):
        z = .145+.019*i
        y = -.208+.005*i
        bar("electrum" if i%2 else "carnelian",(-.019,y,z),(.019,y,z),.009)
    bead("gilt",(0,-.198,.306),(.045,.061,.034))
    for s in (-1,1):
        bead("garnet",(s*.032,-.236,.318),(.011,.009,.009))
    rosette(0,-.14,.371,.051)


def feather():
    wire("gilt",[(-.081,0,.0),(.022,0,.206),(.029,0,.41),(.114,0,.407),(.112,0,.36)],
         .012,[1.3,.86,.6,.36,.07])
    for s in (-1,1):
        for i in range(15):
            t = (i+1)/16
            x,z = -.049+.117*t-.019*t*t,.07+.303*t
            spread = .038+.039*S(t*math.pi)
            h = .048+.018*S(t*math.pi)
            tip = x+s*spread
            inlay("electrum" if i % 4 == 0 else "ivory",
                  [(x,z),(x+s*spread*.49,z+h*.39),(tip,z+h),
                   (tip,z+h+.012),(x+.018*s,z+.031),(x,z+.022)],0,.012,.001)
            if i%3==0:
                wire("gilt",[(x,-.008,z+.005),(x+.041*s,-.008,z+.029),(tip,-.008,z+h+.006)],
                     .003,[1,.8,.05])
    wire("gilt",[(-.056,-.012,.071),(.012,-.012,.179),(.043,-.012,.366),(.1,-.012,.415)],
         .009,[1,.84,.51,.06])
    rosette(-.055,-.019,.074,.023,"turquoise")


def ankh():
    def cross(col, y, r, a, b, thick):
        inlay(col,[(-r,.01),(r,.01),(.018,.218),(a,.197),(a,.197+b),(.014,.25),
                   (-.014,.25),(-a,.197+b),(-a,.197),(-.018,.218)],y,thick,.004)
    cross("gilt",0,.045,.145,.069,.044)
    cross("faience",-.022,.032,.133,.053,.021)
    loop("gilt",(0,0,.329),.081,.023,(.83,1.18,1))
    loop("turquoise",(0,-.018,.329),.081,.012,(.83,1.18,1))
    rosette(0,-.037,.233,.039,"garnet")
    for i in (1,2,3):
        z = .027*i
        bar("electrum",(-.031,-.034,z),(.031,-.034,z),.004)
    for side in (-1,1):
        for x in (.096,.11,.124):
            bar("electrum",(side*x,-.034,.21),(side*x,-.034,.251),.004)


DESIGNS = {
    "golden scarab": scarab, "ivory ibis": sacred_bird, "sun disk": None,  # shared with build_temple.py
    "lapis tablet": prayer, "bronze heron": lambda: sacred_bird(True), "crystal vessel": oil,
    "silver crescent": moon, "star sapphire": star, "obsidian eye": wedjat,
    "amber mask": mask, "golden reed": reed, "echo pearl": pearl,
    "jade heart": lambda: scarab(True), "royal seal": seal, "serpent crown": crown,
    "feather of maat": feather, "ankh of ages": ankh, "solar heart": lambda: disk(True),
}


def build(label):
    if label == "sun disk":
        # Keep the carried relic identical to its larger counterpart on the barque.
        from build_temple import emit, sun_disk
        result = emit("sun_disk", sun_disk, Path(bm.OUT))
        return dict(triangles=result["triangles"], dimensions=result["extent"], materials=result["materials"])
    PARTS.clear()
    DESIGNS[label]()
    name = label.replace(" ", "_")
    obj = bm.join(name, PARTS)
    mesh = obj.data
    xs, ys, zs = zip(*(v.co for v in mesh.vertices))
    size = min(.39 / (max(zs)-min(zs)), .582 / (max(xs)-min(xs)))
    centre = Vector(((max(xs)+min(xs))*.5, (max(ys)+min(ys))*.5, min(zs)))
    mesh.transform(Matrix.Scale(size, 4) @ Matrix.Translation(-centre))
    mesh.update()
    mesh.calc_loop_triangles()
    bounds = [round((max(t)-min(t))*size,5) for t in (xs,ys,zs)]
    if mesh.validate(verbose=True) or not mesh.uv_layers or min(bounds) < .01:
        raise ValueError(f"Check mesh geometry for {label}")
    if any(not math.isfinite(a) for v in mesh.vertices for a in (*v.co, *v.normal)):
        raise ValueError(f"Bad vertex for {label}")
    mats = [m.name for m in mesh.materials]
    triangles = len(mesh.loop_triangles)
    if triangles > 25000 or len(mats) > 10 or len(set(mats)) != len(mats):
        raise ValueError(f"{label} exceeds the asset budget ({triangles}, {mats})")
    bm.export(name, [obj])
    return dict(triangles=triangles, dimensions=bounds, materials=mats)


def main():
    if not bpy.app.background:
        raise RuntimeError("Use a fresh background process, not the open Blender session.")
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    directory = HERE.parent / "Assets" / "Resources" / "Levels"
    names = []
    for i in range(1,7):
        names.extend(json.loads((directory / f"level{i}.json").read_text(encoding="utf-8"))["relics"])
    if len(names) != 18 or set(DESIGNS) != set(names):
        raise ValueError("The six level manifests and the designs must match exactly.")
    staging = args.out.resolve()
    if staging == HERE.parent / "Assets" or HERE.parent / "Assets" in staging.parents:
        raise ValueError("Stage outside Assets first.")
    staging.mkdir(exist_ok=False, parents=True)
    bm.OUT = str(staging)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    report = {name: build(name) for name in names}
    files = list(staging.glob("*.fbx"))
    if len(files) != 18 or min(f.stat().st_size for f in files) < 1000:
        raise RuntimeError("Missing exports")
    (staging / "relics.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print("PASS: 18 unique relics exported.")


if __name__ == "__main__":
    main()
