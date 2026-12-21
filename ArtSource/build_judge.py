"""Build the Hall of Witnesses judge with Blender 5.3, from Game3D via blender -b -P ArtSource/build_judge.py."""
import os, sys, math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import rig_enemies as rig
import build_models_v2 as body
import build_relics as royal
from build_models import sphere, cylinder
from math import sin, cos, pi

def portrait():
    # A continuous half-oval with undercut jaw, carved lower lid, nasal wings
    # and a narrow, recessed mouth. Dimensions below are in head radii.
    g=royal.gauss
    def face(x,z):
        q=abs(x)
        d=.80*math.sqrt(max(0,1-(q/1.06)**2))
        d+=.065*g(q,z,.5,-.24,.24,.22)+.083*g(q,z,0,-1.05,.31,.135)
        d-=.14*g(q,z,.37,.086,.266,.136)
        d+=.098*g(q,z,.37,.24-.4*(q-.32)**2,.34,.08)
        d+=.096*g(q,z,.37,.068,.175,.069)
        d+=.227*g(q,z,0,-.18,.116,.46)+.151*g(q,z,0,-.403,.14,.114)
        d+=.119*g(q,z,.149,-.45,.087,.078)-.075*g(q,z,.112,-.49,.049,.032)
        d+=.055*g(q,z,0,-.71,.41,.18)-.024*g(q,z,0,-.59,.05,.077)
        line=-.737+.013*math.cos(14*x)
        d+=.077*g(q,z,.08,line+.044,.199,.044)+.074*g(q,z,0,line-.062,.239,.052)
        d-=.047*g(q,z,0,line,.255,.018)
        return d
    def vertex(i,j):
        x=2.1*i/152-1.05
        z=-1.25+1.95*j/168
        w=1-.16*royal.smoothstep(-.27,-1.04,z)-.22*royal.smoothstep(-1,-1.25,z)
        return (.145*x*w,-.037-.145*face(x,z),1.953+.145*z)
    def carved(i,j):
        q=abs(2.1*i/152-1.05)
        z=-1.25+1.95*j/168
        a=(q-.37)/.235
        if abs(a)<1 and abs(z-.088-.016*a)<.061*(1-a*a):
            return 2 if abs(a)<.215 else 1
        if .14<q<.765 and abs(z-.088-.016*a)<.014:return 2
        if .11<q<.746 and abs(z-.30+.4*(q-.32)**2)<.022:return 1
        if q<.248 and abs(z+.737-.013*cos(14*q))<.009:return 1
        return 0
    return royal.grid_object("Visage",152,168,vertex,["basalt","lapis","obsidian"],carved)

def drape(side):
    # Fluting on the stone nemes continues over the shoulders.
    def point(i,j):
        u=i/24
        t=j/90
        x=.113+.078*u+.033*sin(pi*t)+.05*(1-t)
        y=-.063-.164*(1-t)**1.65+.045*u-.003*cos(38*pi*t)
        return (side*x,y,1.493+.555*t+.023*u)
    return royal.grid_object("Lappet",24,90,point,["basalt","bronze","gold"],
        lambda i,j:2 if j<2 or j>88 else (1 if j%5<1 else 0))

def skirt(k):
    def point(i,j):
        t=j/12
        a=-1.56+(k+(i/12-.5)*1.12)*.52
        r=.315-.073*t+.003*cos(i*pi*.5)
        return (r*sin(a),-(r*.78+.012)*cos(a),.64+.4*t+.033*(1-cos(a)))
    return royal.grid_object("Tasset%d"%k,12,12,point,["basalt","bronze","gold"],
        lambda i,j:2 if j<1 or j>=11 else (1 if i%4<1 else 0))

def limb(side,arm):
    # Sections in bone space. A single surface runs over each joint.
    if arm:
        sections=[(-.134,.006,.006),(-.115,.076,.071),(-.066,.115,.113),
                  (.005,.127,.126),(.055,.125,.122),(.112,.106,.111),(.16,.092,.097),
                  (.21,.092,.098),(.256,.084,.09),(.303,.074,.077),(.329,.073,.075),
                  (.37,.079,.082),(.41,.076,.079),(.49,.067,.068),(.57,.054,.055),(.63,.047,.05),(.655,.001,.001)]
    else:
        sections=[(.046,.002,.002),(.08,.068,.068),(.135,.061,.064),(.2,.066,.075),
                  (.27,.078,.088),(.342,.095,.111),(.39,.096,.113),(.46,.083,.091),
                  (.503,.086,.092),(.54,.093,.103),(.575,.096,.102),(.628,.098,.106),
                  (.73,.115,.13),(.83,.129,.144),(.94,.138,.149),(1.01,.125,.129),(1.074,.002,.002)]
    def pt(i,j):
        u,rx,ry=sections[j]
        a=2*pi*i/32
        if arm:
            return (side*(.36-.025*u+rx*sin(a)), -u, 1.62-u*.12+ry*cos(a))
        d=.016*math.exp(-((u-.34)/.13)**2)-.01*math.exp(-((u-.53)/.05)**2)
        return (side*(.15-.009*u+rx*sin(a)),d-ry*cos(a),u)
    return royal.grid_object(("CarvedArm" if arm else "CarvedLeg")+("L" if side<0 else "R"),32,len(sections)-1,pt,["basalt"],lambda i,j:0)

def carving():
    # Use the combat skeleton and its weapon socket, with a rigid sculpted
    # funerary head and a much wider, beaded stone collar.
    def carve_part(name, parts, pivot=(0,0,0)):
        if name == "Head":
            s=.145
            c=(0,-.025,1.953)
            parts=[portrait(),drape(-1),drape(1),
                   sphere("Occiput","basalt",(0,.046,1.952),(.154,.143,.177),40,24)]
            parts+=royal.nemes(s,c,("basalt","bronze"),1.73)
            parts+=royal.uraeus_and_vulture(s,c)
            parts+=royal.false_beard(.195,(0,-.162,2.016),mat="basalt")
            for sign in (-1,1):
                parts.append(sphere("Ear","basalt",(sign*.15,-.016,1.936),(.019,.023,.041),18,12))
        if name=="Torso":
            parts=[p for p in parts if not p.name.startswith(("ChestBand","Breastplate","Scarab","Collar","TW","Tasset"))]
            for k in range(7):
                panel=skirt(k)
                panel.name="Pleated%d"%k
                parts.append(panel)
            parts.append(royal.broad_collar(.17,(0,-.095,1.74),9,1.86,.88))
            # Carved collar channels, small beads and pleats in the waistband.
            for k in range(9):
                path=[]
                for j in range(33):
                    a=(j-16)*.085
                    path.append(((.285+.003*k)*sin(a),-.08-(.141+.002*k)*cos(a),1.675-.016*k-(.13+.013*k)*cos(a)))
                parts.append(body.ltube("BeadedArc","gold" if k in (0,4,8) else "bronze",path,.009,[1]*len(path)))
            for j in range(23):
                a=(j-11)*.107
                parts.append(cylinder("Pleat","basalt",(.244*sin(a),-.186*cos(a),1.05),
                        (.248*sin(a),-.194*cos(a),1.194+.02*cos(a)),.008,.007,segments=9))
            for i in range(27):
                a=(i-13)*.095
                parts.append(sphere("Bead","gold" if i%3==0 else "basalt",
                    (.296*sin(a),-.094-.147*cos(a),1.546-.226*cos(a)),(.013,.012,.023),10,7))
            for sign in (-1,1):
                for k in range(8):
                    u=(k+1)/9
                    parts.append(cylinder("Quill","bronze",(.028*sign,-.211,1.419-.009*k),
                        ((.29-.009*k)*sign,-.084,1.53-.019*k),.011,.005,segments=10))
            parts.append(sphere("Pectoral","gold",(0,-.219,1.393),(.041,.016,.05),24,12))
        if name in ("ArmL","ArmR"):
            side=1 if name=="ArmR" else -1
            parts=[p for p in parts if p.name.startswith(("Hand","Khopesh"))]
            parts.append(limb(side,True))
            for i,d in enumerate((.161,.176,.192)):
                parts.append(body.ltorus("Armband","gold" if i==1 else "bronze",(.357*side,-d,1.62-d*.12),.098,.006,rotation=(97,0,0),segments=30))
            for i in range(4):
                parts.append(sphere("Knuckle","basalt",(.34*side,-.708,1.486+i*.033),(.048,.042,.017),16,10))
            parts.append(sphere("Thumb","basalt",(.295*side,-.684,1.566),(.026,.056,.028),16,10))
            for i in range(5):
                y=-.4-.036*i
                parts.append(cylinder("Cuff","bronze" if i%2==0 else "basalt",(.35*side,y,1.57-.005*i),(.35*side,y-.013,1.569-.005*i),.081,.081,segments=32))
        if name in ("LegL","LegR"):
            parts=[p for p in parts if p.name.startswith("Foot")]
            side=1 if name=="LegR" else -1
            parts.append(limb(side,False))
            for h in (.148,.177):
                parts.append(body.ltorus("Anklet","bronze",(.15*side,0,h),.066,.01,segments=28))
            for i in range(5):
                parts.append(sphere("Toe","basalt",(side*(.095+.029*i),-.18+.006*i,.036),(.018,.052-.004*i,.028),14,9))
        return rig.tagged_join(name,parts,pivot)
    body.join=carve_part
    body.build_guardian()

def rules(info):
    parent=rig.guardian_rules(info)
    def weight(v,pieces,part):
        for piece in pieces:
            if piece.startswith("Pleated"):
                k=int(piece[-1])
                return {"kilt.L" if k<3 else "kilt.F" if k==3 else "kilt.R":1.0}
        if any(piece.startswith("CarvedLeg") for piece in pieces):
            k=part[-1]
            blend=royal.smoothstep(.468,.606,v.z)
            return {"thigh."+k:blend,"shin."+k:1-blend}
        if any(piece.startswith("CarvedArm") for piece in pieces):
            k=part[-1]
            blend=royal.smoothstep(.256,.379,-v.y)
            return {"upperarm."+k:1-blend,"forearm."+k:blend}
        if part=="Head":return {"head":1.0}
        if any(p.startswith(("Bead","Quill","Pectoral","Broad")) for p in pieces):return {"chest":1.0}
        return parent(v,pieces,part)
    return weight

def actions(C):
    seated={"off":(0,.457,-.407),"head":(8,0,0),"ikL":(0,0,0,0),"ikR":(0,0,0,0)}
    for side in "LR":
        seated["upperarm."+side]=(76,0,0)
        seated["forearm."+side]=(-59,0,0)
        seated["hand."+side]=(-13,0,0)
    alert=dict(seated,head=(-4,0,24),neck=(-3,0,6))
    brace=dict(seated,off=(0,.371,-.433),hips=(12,0,0),spine=(12,0,0),chest=(9,0,0),head=(-19,0,0))
    for side in "LR":
        brace["upperarm."+side]=(49,0,0)
        brace["forearm."+side]=(-45,0,0)
    lift=dict(brace,off=(0,.143,-.287),hips=(11,0,0),spine=(9,0,0),chest=(6,0,0))
    straight=dict(rig.GB,off=(0,0,-.002),head=(-9,0,0))
    keys=[(0,seated,"lin"),(.6,alert,"io"),(.92,alert,"lin"),(1.62,brace,"io"),
          (2.03,lift,"in"),(2.89,straight,"out"),(3.35,rig.GB,"io")]
    def carried(fn):
        def pose(t):
            p=fn(t)
            for s in "LR":
                x,y,z=p["upperarm."+s]
                p["upperarm."+s]=(x+46,y,z)
                p["forearm."+s]=(-28,0,0)
            return p
        return pose
    moves=[(name,dur,carried(fn) if name in ("idle","walk") else fn) for name,dur,fn in rig.guardian_actions(C)]
    keys[-2]=(2.89,dict(carried(rig.guardian_idle)(0),off=(0,0,-.002),head=(-9,0,0)),"out")
    keys[-1]=(3.35,carried(rig.guardian_idle)(0),"io")
    return moves+[("seated",1,lambda t:seated),("awaken",3.35,lambda t:rig.keyed(t,keys))]

if __name__=="__main__":
    rig.rig_character("Witness",carving,rig.guardian_joints(),rig.guardian_cloth,rules,
        rig.guardian_extra,actions,"anim_judge",None,
        r"CarvedArm[LR]|CarvedLeg[LR]|TorsoBody|Neck|Upper[LR]|Fore[LR]|Elbow[LR]|Hand[LR]|Shoulder[LR]|Thigh[LR]|Shin[LR]|Foot[LR]|Knee[LR]")
