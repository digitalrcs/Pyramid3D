"""Anubis, keeper of the balance. Local coordinates in metres, facing -Y.

Used by build_characters and rig_enemies. No separate fur renderer, shell
shader or transparent hair cards are needed in the player.
"""
import math
import random

import bmesh
from mathutils import Vector

import build_models as m
from build_characters import TAU, bump, loft, shell, surface_normal, table, thick_patch


def palette():
    # Slot names are shared with Art.Named in the Windows player.
    m.COLOURS.update({
        "turquoise": (.06, .50, .44),
        "jackal_guard": (.084, .079, .071),
        "jackal_inner": (.105, .046, .033),
        "jackal_nose": (.018, .015, .014),
        "jackal_amber": (.94, .35, .035),
        "jackal_sun": (1., .65, .09),
        "jackal_dark": (.008, .004, .005),
        "jackal_lip": (.041, .032, .029),
        "jackal_gold": (.80, .44, .12),
        "jackal_inlay": (.023, .13, .19),
        "jackal_garnet": (.43, .036, .008),
    })


def outline(sections, shape=None):
    """Anatomical stations from nape to nose. Separate lower and upper profiles."""
    def surface(u, a):
        d = sections[0][0] + (sections[-1][0]-sections[0][0])*u
        w, bottom, top = table(sections, d)
        centre = Vector((0, -d, (bottom+top)*.5))
        p = centre + Vector((math.cos(a)*w, 0, math.sin(a)*(top-bottom)*.5))
        if shape:
            shape(p, d)
        return p, centre
    return surface


def cranium(p, d):
    # Zygomatic arch, orbital pocket and the two ridges of the nasal bridge.
    x, z = abs(p.x), p.z
    side = 1 if p.x > 0 else -1
    p.x += side * (.018*bump(d,.065,.055)*bump(z,2.345,.039)
                   - .022*bump(d,.128,.044)*bump(z,2.407,.025)
                   + .010*bump(d,.235,.058)*bump(z,2.335,.024)) * min(1,x/.04)
    p.z += (.010*bump(x,.035,.018) - .005*bump(x,0,.012))*bump(d,.175,.11)*bump(z,2.402,.04)
    p.z += .013*bump(d,.107,.043)*bump(x,.071,.032)*bump(z,2.454,.023)


def guards(name, surf, points, direction, seed):
    """Small tapered ridge meshes catch raking light along the ruff and ear margins."""
    rng = random.Random(seed)
    bm = bmesh.new()
    for u, angle, length in points:
        root, n = surface_normal(surf, u, angle)
        v = Vector(direction(root))
        tangent = v - n*v.dot(n)
        if tangent.length < .01:
            continue
        tangent.normalize()
        across = tangent.cross(n).normalized()
        length *= rng.uniform(.58, 1.12)
        tangent += across*rng.uniform(-.28, .28)
        width = min(.00082, .074*length)
        crest = root + (tangent*.49 + n*.18)*length
        tip = root + (tangent + n*rng.uniform(.19,.45))*length
        a, b, c, e = [bm.verts.new(p) for p in (root-n*.0007-across*width,
                                               root-n*.0007+across*width, crest, tip)]
        for f in ((a,b,c),(a,c,e),(c,b,e),(b,a,e)):
            bm.faces.new(f)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return m.finish(m.mesh_object(name, bm), "jackal_guard")


def eye(side):
    # The eye looks forward and a little down, towards a human-sized visitor.
    o = Vector((.083*side, -.141, 2.406))
    across = Vector((.855*side,.518,.15)).normalized()
    forward = Vector((.53*side,-.85,-.10)).normalized()
    up = forward.cross(across)*side
    up.normalize()
    across = (up.cross(forward)*side).normalized()
    def at(x, z, depth):
        return o + across*x + up*z + forward*depth

    def almond(t, high):
        x = 2*t - 1
        arch = math.sin(math.pi*t)**.79
        return at(.045*x, (.015 if high else -.013)*arch, .006+.013*arch)

    parts = []
    inner, outer = [], []
    for j in range(25):
        t = .002 + .996*j/24
        lo, hi = almond(t,False), almond(t,True)
        inner.append([lo-forward*.007, hi-forward*.007])
        outer.append([lo,hi])
    parts.append(thick_patch("Kohl", "jackal_dark", inner, outer))
    for high in (False,True):
        path = [almond(j/8,high) for j in range(9)]
        parts.append(m.tube("Eyelid", "jackal_nose", path, .005 if high else .0036,
                            [.2,.7,1,1,1,1,.92,.73,.1]))
        if high:
            ridge = [p+up*.014-forward*.009 for p in path]
            ridge[-1] += across*.018
            parts.append(m.tube("Brow", "jackal", ridge, .015, [.2,.65,1,1,1,.9,.8,.52,.08]))
            line = [p+up*.005+forward*.002 for p in path]
            line += [path[-1]+across*.022+up*.006-forward*.012,
                     path[-1]+across*.043+up*.012-forward*.038]
            parts.append(m.tube("KohlRim", "jackal_gold", line, .00125,
                                [.1,.8,1,1,1,1,1,1,.94,.54,.03]))
    # Convex amber iris with radial flecks, a dark limbal ring and a round pupil.
    def iris(u, a):
        r = .013*u
        c = at(-.004, .001, .0245-.005*u*u)
        return c + (across*math.cos(a)+up*math.sin(a))*r, c
    def pigment(u,a):
        if u < .5 or u > .91:
            return 0
        return 1 if (math.sin(17*a)+math.cos(25*a)+1.9*(u-.55)) > -.33 else 2
    parts.append(loft("Iris", "jackal_dark", iris, 10, 48, caps=(False, True),
                      mats=["jackal_amber","jackal_sun"], mat_fn=pigment))
    parts.append(m.sphere("Glint", "ivory", at(-.009,.006,.0246), (.002,.002,.002), 9, 6))
    return parts


def ear(s):
    # Pinna with a scooped canal, rolled outer edge and an asymmetrical tip.
    def pinna(u, a):
        w, depth = table([(0,.050,.040),(.18,.073,.041),(.38,.067,.036),
                          (.68,.045,.023),(.88,.019,.012),(1,.001,.001)],u)
        x, y = math.cos(a), math.sin(a)
        c = Vector((s*(.089+.082*u+.013*math.sin(u*math.pi)),
                    .024+.046*u*u, 2.437+(.336+.006*s)*u))
        face = y*depth
        if y < 0:
            face += depth*1.31*bump(x,0,.62)*bump(u,.47,.38)
        return c + Vector((s*x*w,face + .34*x*w,0)), c
    def inside(u,a):
        return int(.12 < u < .91 and math.sin(a) < -.64)
    parts = [loft("Ear", "jackal", pinna, 29, 32, mats=["jackal_inner"], mat_fn=inside)]
    for side in (-1,1):
        edge = [pinna(.06+.90*j/12, 1.5*math.pi+side*(1.03-.2*j/12))[0] for j in range(13)]
        parts.append(m.tube("Helix", "jackal_guard", edge, .006, [1.2-.088*j for j in range(13)]))
    parts.append(m.tube("EarFold", "jackal_inner",
                        [pinna(u,4.42+.57*u)[0] for u in (.06,.12,.26,.45,.59)],.009,[.2,1,.88,.5,.03]))
    rng = random.Random(156+s)
    tuft = [(rng.uniform(.12,.75), 4.712+rng.choice([-1,1])*rng.uniform(.65,1.27),
             rng.uniform(.006,.014)) for _ in range(290)]
    parts.append(guards("EarFringe", pinna, tuft, lambda p: (-s*.24,-.05,1), 144+s))
    return parts


def head():
    skull = outline([(-.165,.006,2.366,2.38),(-.142,.087,2.263,2.459),
                     (-.095,.135,2.214,2.510),(-.025,.154,2.20,2.533),
                     (.035,.155,2.215,2.528),(.083,.141,2.249,2.497),
                     (.11,.129,2.267,2.473),(.142,.104,2.282,2.435),
                     (.169,.080,2.292,2.403),(.203,.071,2.298,2.385),
                     (.257,.064,2.293,2.377),(.293,.060,2.296,2.367),
                     (.321,.044,2.301,2.356),(.335,.012,2.319,2.345)], cranium)
    parts = [loft("Skull", "jackal", skull, 66, 54, rough=.00085, rough_scale=42)]
    jaw = outline([(.025,.078,2.206,2.306),(.111,.083,2.224,2.298),
                   (.17,.066,2.227,2.295),(.226,.056,2.236,2.275),
                   (.27,.048,2.239,2.276),(.305,.036,2.25,2.283),(.32,.004,2.267,2.284)])
    parts.append(loft("Mandible", "jackal", jaw, 26, 28))
    mouth = outline([(.09,.06,2.252,2.301),(.166,.067,2.26,2.311),
                     (.21,.052,2.255,2.31),(.27,.038,2.26,2.311),(.315,.009,2.27,2.31)])
    parts.append(loft("Mouth", "jackal_dark", mouth, 20, 18))
    # Broad rhinarium, divided nostrils and the philtrum above the upper lip.
    nose = outline([(.291,.023,2.329,2.361),(.312,.047,2.322,2.373),
                    (.34,.051,2.320,2.376),(.357,.037,2.321,2.370),
                    (.362,.017,2.333,2.36),(.364,.002,2.342,2.354)])
    parts.append(loft("Nose", "jackal_nose", nose, 21, 32, rough=.0006, rough_scale=95))
    parts.append(m.tube("Philtrum","jackal_dark",[(0,-.364,2.353),(0,-.363,2.330),
                                                   (0,-.35,2.319),(0,-.32,2.301)],.0016))
    for side in (-1,1):
        def xyz(x, d, z):
            return Vector((x*side, -d, z))
        parts.extend(eye(side))
        parts.extend(ear(side))
        nostril = m.sphere("Naris", "jackal_dark", xyz(.028,.361,2.352),(.015,.005,.008),18,10)
        nostril.rotation_euler = (.01, -.29*side,.42*side)
        parts.append(nostril)
        parts.append(m.tube("Ala", "jackal_nose",
            [xyz(.014,.361,2.345),xyz(.018,.365,2.359),xyz(.028,.363,2.366),
             xyz(.042,.355,2.359),xyz(.049,.343,2.346),xyz(.047,.337,2.341)],
            .0048,[.3,1,1,1.1,.86,.2]))
        lips = [(.103,.11,2.301),(.081,.156,2.28),(.066,.19,2.285),
                (.056,.231,2.294),(.050,.282,2.293),(.029,.319,2.301),(.0,.329,2.304)]
        parts.append(m.tube("UpperLip","jackal_lip",[xyz(*p) for p in lips],.0055,[.02,.7,1,1,1,.8,.65]))
        parts.append(m.tube("LowerLip","jackal_lip",
                            [xyz(*p) for p in [(.085,.143,2.285),(.061,.176,2.27),(.052,.215,2.262),
                                            (.044,.262,2.268),(.024,.303,2.278),(.0,.315,2.282)]],.0043))
        # Taper enamel toward the tips and curve the canines back into the jaw.
        for i in range(6):
            d = .188+.017*i
            canine = i==5
            h = .027 if canine else .012+.003*math.sin(i*1.6)
            p = xyz(.061-.0036*i,d,2.293)
            parts.append(m.cylinder("Tooth", "bone", p, p+Vector((0,.005,-h)),
                                    .008 if canine else .005,.001,10))
        parts.append(m.cylinder("LowerCanine","bone",xyz(.036,.287,2.268),
                                xyz(.038,.285,2.287),.005,.001,10))
        # Tactile hairs and dark follicles on the upper muzzle.
        for k in range(6):
            d = .215 + (k%3)*.022
            z = 2.315+.015*(k//3)
            x = .069+.009*(k//3)-.003*(k%3)
            p = xyz(x,d,z)
            parts.append(m.sphere("Follicle","jackal_nose",p,(.003,.0023,.0023),8,5))
            parts.append(m.cylinder("Whisker","jackal_guard",p,xyz(x+.053,d-.046,z+.011-.005*k),
                                    .00038,.00006,5))
        # Gold ear cuffs are restrained so the silhouette remains that of a jackal.
        for k in range(2):
            hoop = m.torus("EarCuff","jackal_gold",xyz(.163,-.045,2.506+.021*k),
                           .017-.002*k,.0029,segments=20)
            hoop.rotation_euler.x = math.pi*.5
            parts.append(hoop)
    rng = random.Random(1749)
    tufts = []
    for k in range(2010):
        u = rng.uniform(.05,.53)
        a = rng.uniform(-1.16,1.43)
        if k%2:
            a = math.pi-a
        loc = skull(u,a)[0]
        if .065 < -loc.y and loc.z>2.368:
            continue
        tufts.append((u,a,.006+.019*bump(loc.z,2.315,.065)))
    parts.append(guards("Ruff",skull,tufts,lambda p:(p.x,1,-.61),181))
    return parts


def coat_uv(head_object):
    # Smart unwrapping packs narrow ear and fur islands into only a few
    # texels. Project their strand directions at a constant physical density.
    mesh = head_object.data
    uv = mesh.uv_layers.active.data
    pts = [head_object.matrix_world @ v.co for v in mesh.vertices]
    for face in mesh.polygons:
        material = mesh.materials[face.material_index].name
        if material not in {"jackal", "jackal_inner", "jackal_guard", "jackal_nose", "jackal_lip"}:
            continue
        pinna = all(pts[i].z > 2.466 for i in face.vertices)
        if not pinna and material == "jackal":
            continue
        for j in face.loop_indices:
            x,y,z = pts[mesh.loops[j].vertex_index]
            if pinna:
                uv[j].uv = (1.9*z, 2.8*(x-.38*y))
            elif material == "jackal_guard":
                uv[j].uv = (2*(y-.46*z), 2.5*z+.6*x)
            else:
                uv[j].uv = (3*(x+.75*y), 3*z)


def collar(surf, uz):
    """Faience insets and gold dividers lie on the same surface as the moving chest."""
    low = lambda a: uz(1.844 + .147*math.cos(a)**2)
    top = uz(2.127)
    items = [shell("CollarBacking","jackal_gold",surf,low,top,0,TAU,
                   offset=.008,thick=.011,nu=11,na=96)]
    for j in range(52):
        a = TAU*j/52
        p, n = surface_normal(surf,low(a)-.008,a)
        items.append(m.sphere("BroadBead", "jackal_gold" if j%2 else "lapis",
                              p+n*.015,(.007,.007,.013),8,6))
    for row,(begin,end,n) in enumerate([(.047,.293,68),(.334,.481,62),(.53,.762,58),(.817,.948,48)]):
        lo = lambda a: low(a)+(top-low(a))*begin
        hi = lambda a: low(a)+(top-low(a))*end
        for j in range(n):
            centre = TAU*(j+.5*(row%2))/n
            width = .42*TAU/n
            mat = (("jackal_inlay","turquoise","jackal_inlay","lapis"),
                   ("jackal_garnet","lapis","jackal_garnet","lapis"),
                   ("lapis","jackal_inlay","lapis","turquoise"),
                   ("jackal_inlay","lapis","jackal_inlay","lapis"))[row][j%4]
            items.append(shell("Faience%d_%d"%(row,j),mat,surf,lo,hi,centre-width,centre+width,
                               offset=.018,thick=.004,nu=3,na=2))

    # Winged scarab pectoral. Each inset is framed by its own chased gold rim.
    for side in (-1,1):
        for j in range(8):
            a = j/7
            p = Vector((side*(.068+.131*a),-.260+.011*a,1.836+.049*a*a))
            ends = Vector((side*(.085+.165*a),-.244+.026*a,1.733+.154*a*a))
            for rim in (True,False):
                axis = ends-p
                centre = (p+ends)*.5
                mtl = "jackal_gold" if rim else ("jackal_inlay" if j%2 else "lapis")
                lens = m.sphere("Feather",mtl, centre + Vector((0,0 if rim else -.005,0)),
                                (.016 if rim else .012, .009 if rim else .006, axis.length*(.6 if rim else .49)),12,8)
                lens.rotation_euler.y = math.atan2(axis.x,axis.z)
                items.append(lens)
    items.append(m.sphere("Pectoral","jackal_gold",(0,-.258,1.808),(.073,.024,.092),24,16))
    for side in (-1,1):
        items.append(m.sphere("Elytron","jackal_inlay",(.026*side,-.276,1.784),(.025,.014,.049),16,10))
    items.append(m.sphere("Scarab","turquoise",(0,-.279,1.841),(.049,.013,.023),18,9))
    items.append(m.sphere("SunRim","jackal_gold",(0,-.258,1.91),(.049,.022,.049),28,12))
    items.append(m.sphere("Sun","jackal_garnet",(0,-.275,1.91),(.041,.014,.041),28,12))
    return items


def sceptre(g):
    # A dark shaft inlaid with narrow chased bands. Rigged to hand.R with the fork.
    items = []
    for z, height in ((.30,.22),(1.18,.17),(1.71,.19),(2.51,.24)):
        a, b = z-height*.5, z+height*.5
        items.append(m.cylinder("InlayStem","jackal_inlay",(g.x,g.y,a),(g.x,g.y,b),.0225,segments=18))
        for j in range(5):
            items.append(m.torus("InlayBead","jackal_gold",(g.x,g.y,a+(b-a)*j/4),
                                 .023,.0036 if j in (0,4) else .0019,segments=18))
    for s in (-1,1):
        items.append(m.sphere("InlayEye","jackal_garnet",(g.x+s*.028,g.y-.067,2.76),(.008,.011,.009),12,7))
    return items
