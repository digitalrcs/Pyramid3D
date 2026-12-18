"""Original expedition props. Blender 5.3, metres, local -Y faces the player.
Run blender -b --factory-startup --python ArtSource/build_expedition.py
The matching runtime finishes are in Art.Named. No external files are read.
"""
from pathlib import Path
import math
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_models import (COLOURS, cylinder, export, finish, join, link)
from build_characters import blob, bone, build_skeleton, rounded_box

V = Vector
sin, cos, tau = math.sin, math.cos, math.tau
COLOURS.update(dict(fedora_felt=(.34,.19,.098), hide=(.17,.083,.041), boot=(.19,.116,.075),
                    w_leather=(.4,.22,.11), w_cord=(.49,.27,.14), gilt=(.94,.6,.17),
                    electrum=(1,.8,.42), royal_basalt=(.11,.135,.16), faience=(.02,.55,.61),
                    garnet=(.72,.065,.02), turquoise=(.15,.67,.65), carnelian=(.78,.13,.025),
                    porphyry=(.42,.24,.2), ivory=(.9,.82,.6)))


def grid(name, mat, rings, cap=True, smooth=True):
    """Closed section sweeps. Rings are ordered around the tube."""
    n = len(rings[0])
    vertices = [tuple(p) for ring in rings for p in ring]
    faces = []
    for i in range(len(rings)-1):
        for j in range(n):
            a, b = n*i+j, n*i+(j+1) % n
            faces.append((a,b,b+n,a+n))
    if cap:
        faces.extend([tuple(reversed(range(n))), tuple(range(len(vertices)-n, len(vertices)))])
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    return finish(link(bpy.data.objects.new(name, mesh)), mat, smooth)


def cord(name, mat, points, radius, n=7):
    pts = [V(p) for p in points]
    rings = []
    normal = V((0,0,1))
    for i, p in enumerate(pts):
        along = (pts[min(i+1,len(pts)-1)] - pts[max(i-1,0)]).normalized()
        if abs(along.dot(normal)) > .985:
            normal = V((1,0,0))
        across = along.cross(normal).normalized()
        normal = across.cross(along).normalized()
        r = radius(i/(len(pts)-1)) if callable(radius) else radius
        rings.append([p + (across*cos(j*tau/n)+normal*sin(j*tau/n))*r for j in range(n)])
    return grid(name, mat, rings)


def deliver(name, parts):
    bpy.context.view_layer.update()
    for ob in parts:
        print(name, ob.name, len(ob.data.vertices), 'vertices', tuple(round(d,3) for d in ob.dimensions))
    export(name, parts)


def necklace():
    parts = []
    # Gold beads, alternating lapis collars and a garnet tyet on the sternum.
    def point(a):
        k = max(0,cos(a))
        return V((.124*sin(a), -.028-.15*cos(a)-.018*k, .012-.16*k**2.4))
    parts.append(cord("Woven gold", "gilt", [point(i*tau/80) for i in range(81)], .006))
    for i in range(-25, 26):
        p = point(i*tau/60)
        parts.append(blob("Bead", "lapis" if i%4==2 else "electrum", p, (.0075,)*3, segments=7, rings=4))
    y = -.204
    for mat, r, offset in [('gilt',.010,0), ('garnet',.006,-.007)]:
        def relief(pts):
            parts.append(cord("Isis knot",mat,[(x,y+offset,z) for x,z in pts],r,8))
        relief([(.016*sin(i*tau/16),-.169+.022*cos(i*tau/16)) for i in range(17)])
        relief([(0,-.189),(0,-.263)])
        for s in [-1,1]:
            relief([(0,-.192),(s*.027,-.196),(s*.028,-.203),(s*.018,-.228)])
    parts.append(blob('Sun', 'electrum', (0,y-.013,-.194), (.013,.006,.009)))
    deliver("tyet_necklace",[join("Tyet",parts)])


def fedora():
    # Curled felt brim, centre dent with two pinched sides, leather ribbon.
    parts = []
    def ring(w, d, z, curl=0, pinch=0):
        row = []
        for i in range(48):
            a = i*tau/48
            dent = pinch*math.exp(-((abs(sin(a))-.62)/.27)**2)*max(0,cos(a))
            row.append((sin(a)*w*(1-.24*dent), -.018-cos(a)*d*(1-.18*dent),
                        z+curl*(sin(a)**2-.52*cos(a)) - .01*dent))
        return row
    parts.append(grid("Felt brim", "fedora_felt", [ring(.093,.103,1.746),ring(.155,.17,1.735,.023),
        ring(.16,.174,1.738,.024),ring(.158,.172,1.742,.024),ring(.115,.126,1.749,.005),
        ring(.09,.106,1.753)]))
    parts.append(grid("Pinched crown", "fedora_felt",[ring(.097,.114,1.744),ring(.096,.111,1.777),
        ring(.096,.109,1.806,.002,.63),ring(.091,.106,1.84,.004,1),
        ring(.079,.093,1.858,.004,.83),ring(.061,.08,1.858,.003,.6),
        ring(.035,.06,1.829,.0,.25),ring(.014,.03,1.82)]))
    parts.append(grid("Hatband","hide",[ring(.0985,.115,1.751),ring(.0975,.113,1.776)],False))
    parts.append(rounded_box("Buckle","bronze",(-.097,-.016,1.764),(.008,.04,.018),.003))
    return join("Felt hat",parts,(0,0,1.58))


def lash():
    # Tapered leather whip and a wrapped wooden handle, beside the hip.
    pieces = []
    points = []
    for i in range(144):
        u = i/143
        a = .75 + tau * 3.05*u
        r = .235-.124*u
        points.append((.55 + cos(a)*r, -.457 + sin(a)*r*.93, .018+.004*sin(3*a)))
    pieces.append(cord("Leather thong","w_leather",points,lambda u:.015-.009*u))
    ridge = [V(p) + V((0,0,.014-.009*i/143)) for i,p in enumerate(points)]
    pieces.append(cord("Braid seam","w_cord",ridge,lambda u:.0024-.0015*u,5))
    pieces.append(cord("Fall","hide",[points[-1],(.586,-.542,.014),(.655,-.533,.016),
        (.71,-.571,.019),(.747,-.723,.011),(.728,-.785,.007)],lambda u:.007-.005*u))
    p = V(points[0])
    end = p+V((-.221,.158,.01))
    pieces.append(cylinder('Grip','hide',p,end,.021,.024,12))
    for i in range(12):
        a = i/12
        pieces.append(cylinder("Braid","w_cord" if i%3 else "bronze", p.lerp(end,a),
            p.lerp(end,a+.032),.022+.003*a,segments=10))
    pieces.append(blob("Pommel","w_leather",end,(.032,.032,.029)))
    return pieces


def remains(hatted):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    chest, head = build_skeleton(remains=True)
    # Deeply slumped with the pelvis a handspan forward of the shoulder blades.
    chest.location = (0,-.085,.153)
    chest.rotation_euler.x = -.119
    chest.rotation_euler.y = -.068 if hatted else .112
    bpy.context.view_layer.update()
    neck = chest.matrix_world @ V((0,0,.60))
    parts = [chest,head]
    if hatted:
        hat = fedora()
        parts.extend([hat, *lash()])
    for obj in ([head, hat] if hatted else [head]):
        obj.location = neck
        obj.rotation_euler = (-.085 if hatted else .255, .18 if hatted else -.32, -.27 if hatted else .28)
    if hatted:
        # The brim sits high on the brow so the sockets are visible from standing height.
        hat.location.z += .016
        hat.rotation_euler.x -= .115

    def joint(p, size):
        parts.append(blob("Joint", "bone", p,(size,size*.9,size*1.03),rough=.0011,segments=10,rings=6))
    def shaft(a,b,r):
        a,b = V(a), V(b)
        ref = (1,0,0) if abs((b-a).normalized().x)<.85 else (0,0,1)
        parts.append(bone("Bone","bone",[a,a.lerp(b,.55)+V((.003,.009,.003)),b],
            [(0,r*1.58),(.1,r*1.22),(.48,r*.82),(.83,r),(.95,r*1.45),(1,r*1.63)],9,11,ref=ref))

    for s in (-1,1):
        bent = (s==1)==hatted
        hip = chest.matrix_world @ V((.091*s,-.01,-.06))
        knee = V((.242*s,-.436,.31 if bent else .092))
        ankle = V((.29*s,-.81 if bent else -.887,.083))
        joint(knee,.037)
        shaft(hip,knee,.018)
        shaft(knee,ankle,.015)
        shaft(knee+V((.038*s,0,0)),ankle+V((.028*s,0,0)),.007)
        parts.append(blob("Patella","bone",knee+V((0,-.023,.025)),(.022,.021,.02)))
        # Surviving ankle boots, scuffed toe caps and overlapping soles.
        toe = ankle+V((.095*s,-.103,-.007))
        foot = V((.061*s,-.069,0))
        parts.append(blob("Boot","boot",ankle+foot,(.073,.145,.067),(0,0,s*38),.002))
        parts.append(blob("Toe","hide",toe,(.071,.086,.058),(0,0,s*38)))
        # A welt tapering at the instep, heel and toe instead of a squared block.
        def welt(h,width):
            points = []
            turn = math.radians(38*s)
            for j in range(24):
                a = j * tau / 24
                w = width*(.99-.11*cos(a)-.15*math.exp(-((cos(a)-.24)/.22)**2))
                x = w*math.copysign(abs(sin(a))**.72,sin(a))
                y = .148*math.copysign(abs(cos(a))**.72,cos(a))
                points.append(ankle+foot+V((x*cos(turn)-y*sin(turn),y*cos(turn)+x*sin(turn),h)))
            return points
        parts.append(grid("Sole","hide",[welt(-.079,.065),welt(-.074,.074),welt(-.056,.074),welt(-.05,.068)]))
        parts.append(grid("Stitched welt","w_leather",[welt(-.055,.074),welt(-.05,.073)],False))
        parts.append(cylinder("Cuff","boot",ankle,ankle+V((0,.038,.114)),.069,.064,14))
        parts.append(cylinder("Hem","hide",ankle+V((0,.034,.104)),ankle+V((0,.039,.119)),.068,.069,14))
        for j in range(4):
            centre=ankle+foot*(1-j*.18)+V((0,0,.051+j*.008))
            parts.append(cylinder("Laces","w_cord",centre+V((-.032,-.021*s,0)),centre+V((.032,.021*s,0)),.004,segments=6))

        shoulder = chest.matrix_world @ V((.177*s,-.027,.50))
        elbow = V((.24*s,-.087,.36))
        wrist = V((.205*s,-.346,.337)) if bent else V((.348*s,-.196,.145))
        joint(shoulder,.027)
        shaft(shoulder,elbow,.013)
        joint(elbow,.021)
        for k in (-1,1):
            shaft(elbow+V((.012*k,0,0)),wrist+V((.012*k,0,0)),.008)
        joint(wrist,.019)
        for i in range(5):
            across = s*(i-2)*.016
            base = wrist+V((across,-.049 if bent else -.026,-.021 if bent else -.045))
            parts.append(cylinder("Hand","bone",wrist,base,.006,.005,6))
            prev = base
            for j in range(3 if i else 2):
                tip = prev+V((s*(-.018 if i==0 else .002),-.017 if j<2 else .004,-.021 if j<2 else -.012))
                parts.append(cylinder("Fingers","bone",prev,tip,.005,.004,6))
                joint(tip,.0053)
                prev = tip
    # A buckled canvas satchel, with a strap following the ribs.
    bag = V((-.245,-.064,.112))
    parts.append(rounded_box("Canvas bag","w_leather",bag,(.224,.154,.2),.032,(9,12,-12)))
    parts.append(rounded_box("Flap","hide",bag+V((0,-.074,.039)),(.204,.032,.124),.013,(7,12,-12)))
    parts.append(rounded_box("Clasp","bronze",bag+V((0,-.101,0)),(.043,.012,.046),.005))
    strap = [(.145,.041,.58),(.132,-.019,.681),(.12,-.114,.63),(.055,-.176,.516),
             (-.035,-.212,.405),(-.124,-.191,.303),(-.191,-.143,.194)]
    parts.append(cord("Strap","hide",strap,.014,8))
    deliver("fallen_surveyor" if hatted else "fallen_sentry", [join("Lost explorer",parts)])

def sarcophagus():
    """A carved granite trough, with a stone-and-gilt anthropoid lid.
    In Unity the two meshes share a pivot. Only the lid slides when searched.
    """
    stone, lid = [], []
    B, G, L, T = "royal_basalt", "gilt", "lapis", "turquoise"

    def rectangle(w, d, z, cut=.087):
        return [(sx*x,sy*y,z) for sx,sy in ((1,1),(-1,1),(-1,-1),(1,-1))
                for x,y in ([(w,d-cut),(w-cut,d)] if sx*sy>0 else [(w-cut,d),(w,d-cut)])]

    def plinth(parts, mat, z, w, d, h, bevel):
        rows = [rectangle(w-bevel,d-bevel,z),rectangle(w,d,z+bevel),
                rectangle(w,d,z+h-bevel),rectangle(w-bevel,d-bevel,z+h)]
        parts.append(grid("Moulding",mat,rows,smooth=False))

    plinth(stone, B, .004,.525,1.15,.092,.019)
    plinth(stone, "porphyry", .096,.494,1.12,.075,.014)
    plinth(stone, G, .171,.493,1.12,.018,.004)
    stone.append(grid("Hollow granite",B,[rectangle(.468,1.094,.189),rectangle(.481,1.106,.582),
        rectangle(.5,1.12,.621),rectangle(.5,1.12,.667),rectangle(.482,1.105,.682),
        rectangle(.389,.993,.682),rectangle(.365,.975,.658),rectangle(.359,.95,.221)],smooth=False))
    for z,w,d in [(.194,.47,1.095),(.546,.48,1.105),(.614,.496,1.117),(.661,.50,1.12)]:
        pts=rectangle(w,d,z)
        stone.append(cord("Gilt edge",G,pts+[pts[0]],.007))
    # Recessed panels with djed pillars and inlaid rosettes on all four sides.
    for s in [-1,1]:
        for long_side,count in ((True,9),(False,3)):
            def panel_at(a, h, outset=0):
                d = (.477 if long_side else 1.103)+outset
                return (s*d,a,h) if long_side else (a,s*d,h)
            def panel(mat,a,h,w,height,offset=.009):
                dim = (.013,w,height) if long_side else (w,.013,height)
                stone.append(rounded_box("Inlay",mat,panel_at(a,h,offset),dim,.003))
            for k in range(count):
                a=(k-(count-1)*.5)*.212
                panel("porphyry",a,.368,.18,.305)
                panel(G,a-.089,.37,.008,.32,.013)
                panel(G,a+.089,.37,.008,.32,.013)
                panel(G,a,.35,.019,.18,.018)
                panel(G,a,.26,.085,.017,.018)
                if k%2 == 0:
                    for i in range(4):
                        panel("electrum" if i%2 else T,a,.41+i*.024,.10-i*.008,.014,.019)
                else:
                    stone.append(cylinder("Sun",G,panel_at(a,.44,.016),panel_at(a,.44,.023),.049,segments=15))
                    stone.append(cylinder("Agate","carnelian",panel_at(a,.44,.024),panel_at(a,.44,.03),.039,segments=15))
                    panel(G,a,.366,.098,.013,.018)
            for i in range(count*2):
                a = (i-(count*2-1)*.5)*.106
                panel("faience" if i%2 else L,a,.59,.098,.029,.007)

    plinth(lid,B,.684,.518,1.139,.091,.017)
    plinth(lid,G,.774,.50,1.122,.022,.005)
    plinth(lid,L,.796,.48,1.10,.022,.005)
    outline=rectangle(.452,1.069,.819,.095)
    lid.append(cord("Gold frame","electrum",outline+[outline[0]],.007))
    # The shoulders and wrapped shroud are one curved carved relief.
    def section(y,w,h,z=.816):
        return [(w*cos(i*tau/32), y, z+h*sin(i*tau/32)) for i in range(32)]
    rows=[(-.993,.136,.096),(-.933,.186,.16),(-.81,.188,.136),(-.678,.172,.105),
        (-.51,.211,.115),(-.35,.236,.124),(-.15,.261,.146),(.04,.292,.163),
        (.21,.33,.194),(.36,.349,.19),(.446,.341,.175),(.53,.281,.14),(.62,.209,.11)]
    lid.append(grid("Shroud","porphyry",[section(*r) for r in rows]))
    def profile(y):
        for (ya,wa,ha),(yb,wb,hb) in zip(rows,rows[1:]):
            if y<=yb:
                a=(y-ya)/(yb-ya)
                return wa*(1-a)+wb*a,ha*(1-a)+hb*a
        return rows[-1][1:]
    def skin(x,y,extra=.01):
        w,h=profile(y)
        return (x,y,.816+h*math.sqrt(max(0,1-(x/w)**2))+extra)
    for i,y in enumerate([-.884,-.828,-.644,-.588,-.422,-.363,-.11]):
        w,h=profile(y)
        lid.append(grid("Girdle",G if i%2==0 else T,[section(y-.012,w+.004,h+.005),section(y+.012,w+.004,h+.005)]))
    for x in [-.064,0,.064]:
        lid.append(cord("Inscription column",G,[skin(x,-.94+i*.033,.014) for i in range(25)],.007))
    for i in range(10):
        y=-.908+i*.074
        for s in [-1,1]:
            lid.append(blob("Sign","electrum" if i%2 else T,skin(s*.033,y,.015),(.013,.022,.008),(0,0,26*s),segments=8,rings=4))
    # Falcon with a wing of separate inlaid feathers to either side.
    for s in [-1,1]:
        for i in range(9):
            y = -.297 + i*.024
            pts = [skin(s*(.059 + j*(.023-i*.00035)),y+.087*(j/7)**2,.017) for j in range(8)]
            lid.append(cord("Feather",[G,L,T][i%3],pts,lambda f:.013*(1-.47*f),6))
    lid.append(blob("Winged sun",G,(0,-.175,.994),(.069,.073,.02)))
    lid.append(blob("Sun disk","carnelian",(0,-.175,1.006),(.055,.058,.02)))

    # Alternating gilt and lapis stripes sweep up the flared nemes headdress.
    lid.append(blob("Nemes",L,(0,.737,.871),(.276,.284,.12),segments=32,rings=16))
    for s in [-1,1]:
        for i in range(12):
            y=.395+i*.046
            w=.29+.055*sin(i*.29)
            z=.969+.026*sin(i*.26)
            pts=[(s*.116,y+.045,z+.026),(s*.181,y+.035,z+.009),
                 (s*(w-.039),y+.01,z-.01),(s*w,y,z-.055)]
            lid.append(cord("Nemes stripe",G if i%2 else L,pts,.024,8))
        lid.append(blob("Ear","electrum",(s*.147,.713,1.004),(.034,.053,.025)))
    # An idealized carved face, a straight nose, a raised eyelid with a kohl
    # wing and a segmented ceremonial beard. Eyes face up towards the lamps.
    lid.append(grid("Gold mask","electrum",[section(y,w,h,.971) for y,w,h in
        [(.519,.04,.033),(.548,.078,.069),(.606,.108,.084),(.671,.139,.099),
         (.717,.144,.09),(.785,.143,.103),(.84,.126,.099),(.886,.064,.065)]]))
    lid.append(blob("Bridge","electrum",(0,.687,1.06),(.021,.075,.035),(-8,0,0)))
    lid.append(blob("Nose","electrum",(0,.641,1.082),(.034,.022,.026)))
    for s in [-1,1]:
        lid.append(blob("Nostril","obsidian",(s*.018,.629,1.092),(.008,.006,.004)))
        lid.append(blob("Kohl","obsidian",(s*.066,.715,1.059),(.051,.021,.013),(0,14*s,5*s)))
        lid.append(blob("Eye","ivory",(s*.066,.715,1.067),(.038,.014,.009),(0,14*s,5*s)))
        lid.append(blob("Pupil","obsidian",(s*.063,.714,1.074),(.012,.013,.007)))
        lid.append(cord("Kohl wing","obsidian",[(s*.084,.716,1.061),(s*.131,.724,1.042),(s*.16,.746,1.013)],.006))
        lid.append(cord("Brow",L,[(s*.021,.756,1.075),(s*.06,.765,1.074),
            (s*.095,.768,1.06),(s*.14,.751,1.027)],.008))
    for i in range(2):
        lid.append(cord("Lips","gilt",[(-.046,.588,1.041),(0,.579+i*.012,1.065),(.046,.588,1.041)],.007))
    for i in range(9):
        y=.542-i*.017
        lid.append(cylinder("Plait",G if i%2==0 else L,(0,y,1.032),(0,y-.018,1.032),.029,segments=12))
    lid.append(cord("Headband",G,[(-.182,.815,1.01),(-.094,.83,1.072),(0,.834,1.089),
        (.094,.83,1.072),(.182,.815,1.01)],.019))
    lid.append(blob("Uraeus",G,(0,.892,1.066),(.037,.068,.038)))
    lid.append(blob("Uraeus jewel","garnet",(0,.896,1.107),(.017,.034,.01)))
    for i in range(5):
        a=.208+i*.025
        lid.append(cord("Broad collar",[G,T,G,L,G][i],
            [(a*sin(j*.10),.486-a*.74*cos(j*.10),1.017-.037*abs(sin(j*.10))) for j in range(-14,15)],.014))
    for s in [-1,1]:
        z=1.028+.014*s
        lid.append(cylinder("Crossed arms",G,(s*.206,.047,.952),(-s*.103,.262,z),.053,.044,18))
        lid.append(blob("Fist","electrum",(-s*.104,.263,z),(.054,.057,.049)))
        lid.append(cylinder("Staff",G,(s*.20,.409,z+.024),(-s*.054,-.045,z+.022),.014,segments=10))
        for j in range(3):
            lid.append(cylinder("Fingers","electrum",(-s*.13,.245+j*.017,z+.046),(-s*.079,.237+j*.017,z+.046),.009,segments=8))
    lid.append(cord("Crook",G,[(.197,.407,1.067),(.22,.443,1.067),(.256,.443,1.057),
        (.275,.414,1.045),(.26,.381,1.042)],.013))
    for j in range(3):
        lid.append(cord("Flail",G,[(-.197,.409,1.041),(-.247,.368,1.05),(-.254-j*.024,.209,1.014)],.008))
    deliver("sarcophagus", [join("Trough",stone),join("Lid",lid)])

if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    necklace()
    remains(True)
    remains(False)
    sarcophagus()
