"""Freestanding cast and carved figures. Coordinates refer to the monument's front, not a camera."""
from math import sin, cos, pi, tau, radians
from mathutils.bvhtree import BVHTree
from temple_mesh import (
    GOLD, PALE, RED, BLUE, INK, GREEN, STONE, EBONY, BRONZE, IVORY, PARTS,
    place, box, bead, ring, path, section, loft, plate, diamond, fuse, mesh, rod, smooth,
)


def relief(core):
    """Contact surface for chased details on the finished sculpture, including sloped cheeks."""
    tree = BVHTree.FromPolygons([v.co for v in core.data.vertices],
                               [p.vertices[:] for p in core.data.polygons])
    def front(x,z,h=0):
        hit,_,_,_ = tree.ray_cast((x,-4,z),(0,1,0),8)
        if hit is None:
            raise ValueError(f"Relief misses carving at ({x},{z})")
        return (x,hit.y-h,z)
    return front


def eye(front, s, x,z, width,height, tilt=0., fill=PALE, outline=GOLD, narrow=False, depth=.003):
    # Almond eye and chased rim laid on the curved brow. Pupil and iris project past the bezel.
    def almond(mat,scale,level):
        outline = [(cos(a),sin(a)*(.76+.24*abs(sin(a)))) for a in (tau*i/20 for i in range(20))]
        rows = []
        for span,d in ((scale,-depth),(scale,level),(.79*scale,level+depth*.32),(.21*scale,level+depth*.84)):
            rows.append([front(s*(x+u*width*span), z+(tilt*u+v*height)*span,d) for u,v in outline])
        section(mat,rows)
    almond(outline,1.12,depth)
    almond(INK,1.,depth*1.85)
    almond(fill,.8,depth*2.6)
    # Tall, fine pupil on Bastet. Round black pupils on the carved jar heads.
    bead(INK,front(s*x,z,4*depth),(height*(.19 if narrow else .54),depth*1.3,height*.72),12)
    if width>.03:
        bead(PALE,front(s*x-height*.11,z+height*.3,5.14*depth),depth*.53,8)


def scarab(width,x,y,z,mat=GREEN, trim=GOLD):
    with place((x,y,z),width):
        bead(trim,(0,0,0),(.5,.174,.662),16)
        for s in (-1,1):
            ob=bead(mat,(s*.202,-.125,-.115),(.207,.115,.427),14)
            ob.rotation_euler.y=s*.108
            for d in (-1,1):
                path(trim,[(s*.32,0,.22*d),(s*.57,-.01,.39*d),(s*.52,-.012,.635*d)], [.057,.045,.012],6)
        bead(mat,(0,-.12,.295),(.423,.109,.235))
        bead(trim,(0,-.078,.556),(.182,.127,.14))


def plinth(w,d,h,base=STONE):
    box(base,(0,0,h*.48),(w*.945,d*.947,h*.887),.022)
    box(base,(0,0,h*.097),(w,d,h*.194),.014)
    box(base,(0,0,h*.893),(w*.99,d*.99,h*.214),.017)
    for u in (.223,.773):
        box(GOLD,(0,0,h*u),(w*.96,d*.958,h*.047),.002)
    for side in (-1,1):
        for k in range(-4,5):
            diamond(GOLD if k%2 else GREEN,w*.096*k,side*d*.473,h*.503,w*.037,h*.17,.005)


def cat_ear(s):
    # Rolled edge and deeply hollowed conch on a triangular bronze ear.
    rim = [(.055,-.316,1.423),(.092,-.291,1.472),(.16,-.233,1.575),
           (.19,-.204,1.626),(.198,-.187,1.622),(.207,-.169,1.571),
           (.218,-.157,1.47),(.205,-.176,1.4),(.177,-.228,1.357),(.114,-.307,1.376)]
    def layer(span,depth):
        return [((.151+(x-.151)*span)*s, -.238+(y+.238)*span+depth,1.472+(z-1.472)*span)
                for x,y,z in rim]
    section(BRONZE,[layer(.27,.079),layer(.73,.048),layer(.98,.017),layer(1.,-.004),
                    layer(.933,-.017),layer(.775,-.018),layer(.702,-.007),layer(.5,.025),layer(.25,.043)])
    section(EBONY,[layer(.68,-.004),layer(.681,-.009),layer(.41,.023),layer(.2,.038)])
    # Two gold hoops through the outside edge. The lower is larger.
    for x,y,z,r in ((.211,-.183,1.413,.038),(.217,-.173,1.46,.024)):
        ring(GOLD,(s*x,y,z),r,.0065,pi*.5,20).rotation_euler.z=s*.57


def bastet():
    # The sitting Egyptian cat has a narrow, raised chest with the weight over the folded hocks.
    idx=len(PARTS)
    loft(BRONZE,[(0,.168,.218,.168,.283),(0,.175,.291,.193,.323),
                 (0,.169,.47,.201,.328),(0,.112,.632,.169,.295),
                 (0,-.004,.795,.146,.233),(0,-.073,.898,.154,.222),
                 (0,-.121,1.009,.157,.194),(0,-.153,1.116,.129,.147),
                 (0,-.194,1.234,.111,.115),(0,-.21,1.338,.119,.12)],32,3)
    for s in (-1,1):
        bead(BRONZE,(s*.159,.163,.438),(.128,.265,.227),26).rotation_euler.x=-.54
        bead(BRONZE,(s*.166,.311,.31),(.107,.166,.102),20)
        bead(BRONZE,(s*.189,.041,.259),(.078,.239,.054),22)
        bead(BRONZE,(s*.119,-.111,.902),(.073,.146,.162),20).rotation_euler.x=-.14
        loft(BRONZE,[(s*.097,-.264,.25,.051,.064),(s*.095,-.226,.358,.047,.057),
              (s*.097,-.2,.529,.049,.056),(s*.098,-.158,.69,.057,.073),
              (s*.11,-.148,.822,.068,.112),(s*.116,-.155,.942,.067,.115)],20,3)
        bead(BRONZE,(s*.099,-.309,.257),(.069,.103,.049),20)
        for j in (-1,0,1):
            bead(BRONZE,(s*.1+j*.041,-.393,.249),(.026,.059-.009*abs(j),.036),16)
    path(BRONZE,[(.021,.406,.355),(.103,.475,.312),(.268,.368,.25),
                 (.321,.125,.248),(.302,-.115,.245),(.242,-.312,.241),
                 (.18,-.388,.242),(.156,-.4,.246)],
                 [.051,.047,.042,.039,.035,.031,.028,.018],14,5)
    # Short snout, sweeping cheeks, two whisker pads, flat bridge between the eyes.
    loft(BRONZE,[(0,-.205,1.205,.08,.093),(0,-.238,1.253,.134,.126),
          (0,-.238,1.313,.184,.138),(0,-.23,1.363,.173,.155),
          (0,-.219,1.418,.146,.139),(0,-.201,1.455,.102,.106),
          (0,-.194,1.479,.041,.054)],32,4)
    bead(BRONZE,(0,-.344,1.261),(.082,.069,.042),24)
    loft(BRONZE,[(0,-.312,1.347,.067,.062),(0,-.376,1.34,.048,.052),
          (0,-.411,1.323,.032,.035),(0,-.445,1.307,.031,.022)],20,3,axis="Y")
    for s in (-1,1):
        bead(BRONZE,(s*.042,-.388,1.291),(.058,.058,.041),20)
        bead(BRONZE,(s*.084,-.322,1.384),(.077,.046,.033),20).rotation_euler.z=s*.427
    front=relief(fuse(idx,BRONZE,12000,.0042,8))
    for s in (-1,1):
        cat_ear(s)
        eye(front,s,.083,1.352,.054,.023,.015,PALE,BRONZE,True,.0028)
        path(EBONY,[front(s*x,z,.001) for x,z in ((.024,1.366),(.061,1.394),(.102,1.402),(.146,1.387))],
             [.001,.004,.004,.001],7,2)
        path(EBONY,[(0,-.447,1.303),(s*.006,-.439,1.279),(s*.04,-.433,1.264),
                    (s*.075,-.419,1.272)], [.002,.003,.003,.001],7,3)
        for j in range(3):
            bead(EBONY,front(s*(.043+j*.013),1.3-.007*(j%2),.001),.0022,8)
    plate(EBONY,[(-.028,1.317),(-.022,1.324),(.022,1.324),(.028,1.317),
                 (0,1.296)],-.447,.013,.003)
    ring(GOLD,(0,-.464,1.285),.021,.0042,pi*.5,22)
    scarab(.046,0,front(0,1.418)[1],1.418,GOLD,BRONZE)
    # Raised beaded collar and a separate winged scarab pectoral.
    for z,rx,ry,y,mat,r in ((1.176,.131,.139,-.174,GOLD,.009),
          (1.158,.138,.147,-.169,BLUE,.014),(1.142,.143,.155,-.163,PALE,.008),
          (1.115,.15,.169,-.159,BLUE,.024),(1.092,.156,.176,-.155,GOLD,.008),
          (1.076,.161,.181,-.151,GOLD,.006)):
        ring(mat,(0,y,z),rx,r,0,36,(1,ry/rx,1)).rotation_euler.x=.23
    for j in range(34):
        a=j*tau/34
        bead(GREEN if j%2 else GOLD,(.172*sin(a),-.16-.192*cos(a),1.115-.04*cos(a)),(.012,.012,.021),8)
    scarab(.107,0,-.324,.985)
    plinth(.79,1.07,.222)
