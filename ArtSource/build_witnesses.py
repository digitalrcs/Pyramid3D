"""Two stationary witnesses. Run blender -b --factory-startup -P ArtSource/build_witnesses.py"""
import os,sys,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import bpy
from math import sin,cos,pi
from mathutils import Vector
import build_models as bm
build_export=bm.export
import build_judge as judge
from build_judge import royal,rig
import build_characters as bc

def witness(feathers):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts=[]
    def oval(name,at,r,mat="basalt"):
        parts.append(bm.sphere(name,mat,at,r,32,18))
    def reed(points,r=.007,mat="basalt",widths=None):
        parts.append(bm.tube("Rod",mat,points,r,widths))
    def band(at,r,depth=1,metal="basalt",t=.006):
        parts.append(bm.torus("Incised band",metal,at,r,t,scale=(1,depth,1),segments=56))
    def profile(name,sections,grooves=0):
        def point(i,j):
            z,w,d,y=sections[j]
            a=2*pi*i/96
            k=1+.013*cos(32*a)*grooves
            return (k*w*sin(a),y-k*d*cos(a),z)
        parts.append(royal.grid_object(name,96,len(sections)-1,point,["basalt"],lambda i,j:0))
    # Seated at the same height as the moving sculpture, -Y forward.
    profile("Robe",[(.42,.02,.02,.37),(.455,.216,.16,.39),(.53,.283,.201,.401),
        (.672,.287,.224,.41),(.74,.268,.21,.41),(.92,.244,.18,.411),(1.028,.267,.185,.4),
        (1.16,.323,.205,.409),(1.245,.338,.193,.42),(1.31,.323,.172,.42),
        (1.365,.255,.148,.42),(1.408,.125,.106,.42),(1.436,.097,.086,.42),
        (1.55,.093,.085,.415),(1.65,.107,.098,.418)])
    # A continuous sweep round each knee. Sections are centre (y,z),
    # transverse and sagittal radii, and the changing plane of the ring.
    bends=[(.011,.057,.045,.049,0),(.007,.096,.063,.071,0),
           (.009,.149,.06,.063,0),(.014,.218,.065,.074,0),
           (.023,.302,.084,.096,0),(.026,.363,.098,.111,0),
           (.02,.407,.096,.104,0),(.009,.45,.088,.091,3),
           (-.003,.483,.09,.091,9),(-.004,.501,.096,.096,16),
           (.005,.519,.099,.103,28),(.022,.535,.103,.11,42),
           (.048,.547,.105,.114,58),(.081,.552,.109,.116,72),
           (.123,.554,.114,.12,83),(.19,.557,.121,.132,88),
           (.27,.562,.129,.139,90),(.385,.572,.135,.14,90),
           (.481,.576,.116,.127,90),(.516,.579,.061,.079,90)]
    for s in (-1,1):
        def limb(i,j):
            y,z,w,d,angle=bends[j]
            a=i*2*pi/48
            b=math.radians(angle)
            # Low relief over the patella and the crest of the tibia.
            ridge=.015*math.exp(-((j-10)/1.8)**2)*max(0,cos(a))**6
            ridge+=.008*math.exp(-((j-4)/2.3)**2)*max(0,cos(a-.15))**12
            r=d*cos(a)+ridge
            return (s*(.15-.013*z+w*sin(a)),y-r*cos(b),z+r*sin(b))
        parts.append(royal.grid_object("Bent knee",48,len(bends)-1,limb,["basalt"],lambda i,j:0))
        parts.extend(judge.foot(s))
        for z in (.15,.18):
            band((.147*s,.012,z),.065,1.09,"bronze",.007)
    # The pleats run across the two thighs then tuck under the hem.
    # The front edge returns into the stone, with no open lip at eye height.
    lap=[(.08,.578,.24,.078),(.058,.586,.251,.09),(.058,.6,.254,.094),
         (.066,.629,.26,.098),(.082,.657,.264,.108),(.114,.68,.27,.134),
         (.181,.697,.282,.142),(.285,.716,.289,.15),(.41,.719,.286,.151),
         (.494,.687,.261,.125)]
    def linen(i,j):
        a=2*pi*i/144
        y,z,w,d=lap[j]
        x=w*sin(a)
        relief=.0035*cos(36*pi*x/.286) if cos(a)>0 else 0
        return (x,y+.022*(x/w)**2,z+(d+relief)*cos(a)-d+.024*sin(2*a)**2)
    parts.append(royal.grid_object("Pleated lap",144,len(lap)-1,linen,
                 ["basalt","bronze"],lambda i,j:1 if 2<j<3 else 0))
    for s in (-1,1):
        reed([(s*.064,.211,.762),(s*.066,.178,.713),(s*.067,.119,.698),
              (s*.07,.075,.676),(s*.073,.057,.638),(s*.075,.053,.604)],.006,"bronze")
    # Reuse the detailed carved facial surface, extending the neck.
    face=judge.portrait()
    for v in face.data.vertices:
        v.co.x*=.943
        v.co.y=.414+v.co.y*.95
        v.co.z=1.666+(v.co.z-1.953)*.966
    parts.append(face)
    oval("Nape",(0,.449,1.669),(.14,.135,.164))
    for s in (-1,1):
        oval("Ear",(.134*s,.386,1.634),(.018,.032,.048))
        reed([(.133*s,.371,1.592),(.142*s,.359,1.63),(.136*s,.368,1.668)],.0055)
    for k in range(9):
        z=1.492-.015*k
        oval("Beard",(0,.269-.006*sin(k*.39),z),(.035,.029,.018))
        reed([(-.032,.254,z),(.008,.229,z-.01),(.03,.251,z-.013)],.004)
    if feathers:
        profile("White crown",[(1.733,.145,.151,.397),(1.762,.165,.17,.406),
            (1.85,.156,.173,.41),(1.962,.135,.156,.416),(2.102,.093,.114,.427),
            (2.2,.051,.065,.44),(2.243,.034,.041,.44),(2.267,.016,.018,.44)])
        oval("Crown bud",(0,.44,2.253),(.053,.055,.069))
        for s in (-1,1):
            # Carve the barbs into both faces of each flared feather.
            def wing(i,j):
                a=2*pi*i/44
                u=j/176
                x=.146-.054*u+.071*sin(a)*(1-.48*u)+.027*sin(pi*u)
                z=1.75+.474*u+.039*sin(a)+.018*sin(pi*u)
                y=.408-.066*cos(a)+.004*cos(32*pi*(u+.077*sin(a)))
                return (s*x,y,z)
            parts.append(royal.grid_object("Striated plume",44,176,wing,["basalt"],lambda i,j:0))
            oval("Rolled tip",(.105*s,.412,2.218),(.046,.062,.048))
            reed([(s*.209,.373,1.803),(s*.196,.369,1.963),(s*.15,.372,2.127),(s*.113,.373,2.248)],.007)
    else:
        profile("Blue crown",[(1.727,.15,.145,.4),(1.76,.165,.16,.41),(1.894,.197,.178,.427),
            (1.953,.186,.181,.441),(2.016,.149,.148,.474),(2.042,.083,.134,.478),(2.06,.004,.007,.454)])
        for i in range(6):
            band((0,.414,1.772+i*.019),.168+.004*i,.98,"bronze",.003)
    band((0,.402,1.747),.158,1.08,t=.01)
    # Coiled uraeus at the brow.
    reed([(-.068,.239,1.811),(-.085,.242,1.784),(-.061,.224,1.77),(.047,.225,1.775),
          (.074,.233,1.798),(.063,.232,1.816),(.022,.222,1.803),(0,.218,1.79),
          (0,.21,1.858),(.012,.216,1.902),(.004,.244,1.951)],.01)
    oval("Cobra hood",(0,.204,1.838),(.03,.015,.044))
    oval("Cobra head",(0,.181,1.853),(.018,.025,.017))
    # Broad incised collar, ladder pectoral and crossed forearms.
    for k in range(7):
        path=[]
        for i in range(39):
            a=(i-19)*.064
            path.append(((.142+k*.021)*sin(a),.407-(.116+.014*k)*cos(a),
                         1.397-(.018+.021*k)*cos(a)-.011*k))
        reed(path,.008 if k in (0,6) else .005,"bronze" if k==4 else "basalt")
        if k in (2,5):
            for at in path[::2]:oval("Collar bead",at,(.008,.008,.01))
    for s in (-1,1):
        reed([(.095*s,.228,1.217),(.08*s,.203,.962),(.068*s,.208,.677)],.009)
    for i in range(16):
        z=1.202-i*.034
        w=.088-i*.0014
        reed([(-w,.218,z),(0,.203,z),(w,.218,z)],.008)
    for s in (-1,1):
        h=.926 if s>0 else 1.055
        reed([(.223*s,.414,1.212),(.302*s,.404,1.197),(.326*s,.352,1.108),
              (.336*s,.29,.964),(.33*s,.24,.88),(.309*s,.205,.816),
              (.238*s,.167,.837),(.153*s,.124,h-.062),(.066*s,.105,h)],.103,
              widths=[.95,1.1,1.06,.98,.95,.89,.92,.79,.6])
        oval("Closed hand",(.044*s,.089,h),(.07,.064,.068))
        for k in range(4):
            oval("Finger",(.036*s,.039,h-.039+k*.026),(.051,.02,.015))
        oval("Thumb",(.079*s,.057,h+.047),(.034,.034,.028))
    reed([(-.105,.166,.822),(.223,.138,1.319),(.263,.144,1.37),(.302,.166,1.385),
          (.348,.183,1.369),(.355,.19,1.323),(.331,.18,1.294)],.015)
    reed([(-.359,.184,1.285),(-.327,.145,1.26),(-.038,.151,1.067),(.116,.106,.966)],.015)
    for i in range(3):
        x=-.354+i*.017
        reed([(x,.176,1.28),(x-.029,.19,1.238),(x-.036,.208,1.013),(x-.043,.205,.918)],.007)
        for k in range(3):oval("Tie",(x-.036,.208,1.009+k*.018),(.011,.01,.009))
    mesh=rig.ORIGINAL_JOIN("Crowned witness",parts,(0,0,0))
    bc.creature_uv(mesh)
    build_export("witness_atef" if feathers else "witness_blue",[mesh])

if __name__=="__main__":
    witness(True)
    witness(False)
