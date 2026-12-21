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

def headcloth_back():
    # The nemes draws together at the nape. A folded fan and binding
    # cover the back of the head as the judge turns towards the throne.
    def vertex(i,j):
        u=(i-36)/36
        t=j/68
        w=.041+.116*royal.smoothstep(.04,.67,t)-.089*royal.smoothstep(.78,1,t)
        y=.114+.076*sin(pi*t)-.028*t-.062*u*u
        return (w*u,y+.0026*cos(12*pi*u),1.717+.411*t+.035*u*u*(1-t))
    fan=royal.grid_object("Nape folds",72,68,vertex,["basalt","bronze","gold"],
        lambda i,j:2 if 4<=j<6 else (1 if int(j)%5<2 else 0))
    return [fan,body.ltorus("Tie","gold",(0,.132,1.744),.048,.006,scale=(1,.62,1),segments=40)]

def skirt():
    # One continuous pleated surface. The underside of the hem turns in
    # slightly, so the edge reads as carved stone from a low camera.
    def point(i,j):
        a=2*pi*i/192
        t=max(0,(j-1)/14)
        r=.341-.084*t+.0045*cos(48*a)
        if j==0:r-=.014
        if j==1 or j==2:r+=.003
        return (r*sin(a),-(r*.775+.009)*cos(a),.643+.395*t+.022*(1-cos(a))*(1-t)+(.006 if j==0 else 0))
    return royal.grid_object("Pleated",192,15,point,["basalt","bronze","gold"],
        lambda i,j:2 if 1<j<2 or j>14 else (1 if i%4<1 or abs(i-96)<.6 else 0))

def cloth_bones(mesh,pieces,joints,info):
    return rig.guardian_extra(mesh,pieces,joints,info)+[
        ("kilt.B",(0,0,joints["hips"].z),(0,.2,.76),"hips")]

def cloth_pose(out):
    forward,back=rig.forward_swing(out)
    # Keep the back over the trailing leg. When both legs bend to sit,
    # the hem turns underneath them and the front lies over the lap.
    both=max(0,min(-out["thigh.L"][0],-out["thigh.R"][0]))
    out["kilt.B"]=[back-.91*both,0,0]
    out["kilt.F"]=[-forward*1.04+both*.23,0,0]
    for side in "LR":
        thigh=out["thigh."+side]
        out["kilt."+side]=[thigh[0]*.94,thigh[1]*.7,0]

def limb(side,arm):
    # Sections in bone space. A single surface runs over each joint.
    if arm:
        sections=[(-.134,.006,.006),(-.115,.076,.071),(-.066,.115,.113),
                  (.005,.127,.126),(.055,.125,.122),(.112,.106,.111),(.16,.092,.097),
                  (.21,.092,.098),(.256,.084,.09),(.303,.074,.077),(.329,.073,.075),
                  (.37,.079,.082),(.41,.076,.079),(.49,.067,.068),(.57,.054,.055),(.63,.047,.05),(.655,.001,.001)]
    else:
        sections=[(.046,.002,.002),(.08,.065,.068),(.135,.059,.064),(.2,.062,.069),
                  (.27,.076,.088),(.342,.093,.107),(.39,.096,.112),(.44,.088,.097),
                  (.471,.084,.088),(.49,.087,.09),(.508,.094,.098),(.526,.098,.103),
                  (.544,.099,.104),(.562,.097,.10),(.579,.095,.099),(.61,.099,.108),
                  (.666,.111,.122),(.73,.118,.13),(.83,.13,.147),(.94,.138,.149),
                  (1.01,.125,.129),(1.074,.002,.002)]
    def pt(i,j):
        u,rx,ry=sections[j]
        a=2*pi*i/32
        if arm:
            return (side*(.36-.025*u+rx*sin(a)), -u, 1.62-u*.12+ry*cos(a))
        d=.016*math.exp(-((u-.34)/.13)**2)-.01*math.exp(-((u-.53)/.05)**2)
        patella=.019*math.exp(-((u-.527)/.042)**2)*max(0,cos(a))**5
        tibia=.007*math.exp(-((u-.31)/.15)**2)*max(0,cos(a-.13))**12
        return (side*(.15-.009*u+rx*sin(a)),d-ry*cos(a)-patella-tibia,u)
    return royal.grid_object(("CarvedArm" if arm else "CarvedLeg")+("L" if side<0 else "R"),32,len(sections)-1,pt,["basalt"],lambda i,j:0)

def foot(side):
    # The ankle flows into the instep. Each foot has a shaped arch and heel,
    # five tapering toes on a recessed sole and a raised, carved sandal strap.
    x=.15*side
    sections=[(.083,.003,.04,.041),(.068,.051,.014,.10),(.038,.061,.009,.132),
              (-.012,.065,.013,.142),(-.056,.068,.021,.119),(-.091,.071,.018,.095),
              (-.125,.079,.01,.076),(-.16,.076,.01,.063),(-.185,.061,.018,.045),
              (-.191,.002,.026,.028)]
    def ring(i,j):
        y,w,lo,hi=sections[j]
        a=2*pi*i/36
        z=lo+(hi-lo)*(.5+.5*cos(a))**1.4
        return (x+w*sin(a),y,z)
    out=[royal.grid_object("Foot arch",36,len(sections)-1,ring,["basalt"],lambda i,j:0)]
    out.append(sphere("Foot sole","basalt",(x,-.073,.012),(.086,.161,.013),36,12))
    for i in range(5):
        out.append(sphere("Toe","basalt",(x+side*(-.054+.029*i),-.184+.006*i,.041),
                          (.019-.0013*i,.051-.004*i,.027-.002*i),20,12))
    for sign in (-1,1):
        out.append(body.ltube("Foot strap","bronze",[(x+sign*.074,-.07,.026),
            (x+sign*.055,-.093,.073),(x+sign*.026,-.115,.082),(x-.027*side,-.143,.072),
            (x-.03*side,-.178,.049)],.008,[1]*5))
    return out

def carving():
    # Use the combat skeleton and its weapon socket, with a rigid sculpted
    # funerary head and a much wider, beaded stone collar.
    def carve_part(name, parts, pivot=(0,0,0)):
        if name == "Head":
            s=.145
            c=(0,-.025,1.953)
            parts=[portrait(),drape(-1),drape(1),
                   sphere("Occiput","basalt",(0,.003,1.952),(.143,.103,.167),40,24)]
            parts+=headcloth_back()
            parts+=royal.nemes(s,c,("basalt","bronze"),1.73)
            parts+=royal.uraeus_and_vulture(s,c)
            parts+=royal.false_beard(.195,(0,-.162,2.016),mat="basalt")
            for sign in (-1,1):
                parts.append(sphere("Ear","basalt",(sign*.15,-.016,1.936),(.019,.023,.041),18,12))
        if name=="Torso":
            parts=[p for p in parts if not p.name.startswith(("ChestBand","Breastplate","Scarab","Collar","TW","Tasset"))]
            parts.append(skirt())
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
            side=1 if name=="LegR" else -1
            parts=foot(side)
            parts.append(limb(side,False))
            for h in (.148,.177):
                parts.append(body.ltorus("Anklet","bronze",(.15*side,0,h),.066,.01,segments=28))
        return rig.tagged_join(name,parts,pivot)
    body.join=carve_part
    body.build_guardian()

def rules(info):
    parent=rig.guardian_rules(info)
    def weight(v,pieces,part):
        for piece in pieces:
            if piece.startswith("Pleated"):
                # Blend each flank smoothly into the front and back panels,
                # pinning the waistband so the hips never split the garment.
                loose=royal.smoothstep(1.033,.87,v.z)
                side=royal.smoothstep(.12,.32,abs(v.x))*.91
                return {"hips":1-loose,("kilt.L" if v.x<0 else "kilt.R"):loose*side,
                        ("kilt.F" if v.y<0 else "kilt.B"):loose*(1-side)}
        if part in ("LegL","LegR") and any(p.startswith(("Foot","Toe")) for p in pieces):
            return {"foot."+part[-1]:1.0}
        if any(piece.startswith("CarvedLeg") for piece in pieces):
            k=part[-1]
            # Flex at the back of the joint, keeping the kneecap round
            # when the shin and thigh turn through a right angle.
            span=.037+.058*royal.smoothstep(.055,-.097,v.y)
            blend=royal.smoothstep(.53-span,.53+span,v.z)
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
    rest=carried(rig.guardian_idle)(0)
    # Concede with a deliberate waist bow and a lowered blade before
    # turning for home. The feet stay planted through the whole gesture.
    incline=dict(rest,off=(0,.029,-.054),hips=(11,0,0),spine=(13,0,0),chest=(9,0,0),
                 neck=(6,0,0),head=(15,0,0))
    for side in "LR":
        incline["upperarm."+side]=(43,0,0)
        incline["forearm."+side]=(-19,0,0)
        incline["hand."+side]=(13,0,0)
    bow=[(0,rest,"lin"),(.53,incline,"io"),(.94,incline,"lin"),(1.48,rest,"io")]
    # The return has a slow landing and a final head dip, with no alert turn.
    sink=[(0,rest,"lin"),(.56,lift,"io"),(1.16,brace,"out"),
          (1.88,dict(seated,head=(16,0,0)),"io"),(2.27,seated,"io")]
    withdraw=carried(rig.guardian_walk)
    return moves+[("seated",1,lambda t:seated),("awaken",3.35,lambda t:rig.keyed(t,keys)),
                  ("withdraw",1.3,lambda t:withdraw(1.3-t)),
                  ("concede",1.48,lambda t:rig.keyed(t,bow)),
                  ("sit",2.27,lambda t:rig.keyed(t,sink))]

if __name__=="__main__":
    rig.rig_character("Witness",carving,rig.guardian_joints(),cloth_pose,rules,
        cloth_bones,actions,"anim_judge",None,
        r"CarvedArm[LR]|CarvedLeg[LR]|TorsoBody|Neck|Upper[LR]|Fore[LR]|Elbow[LR]|Hand[LR]|Shoulder[LR]|Thigh[LR]|Shin[LR]|Foot[LR]|Knee[LR]")
