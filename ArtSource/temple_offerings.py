"""Offering furniture, papyrus, and inlaid cases. Work in metres. Origin on floor."""
import random
from math import pi, sin, cos, sqrt, tau, radians
from temple_mesh import (
    GOLD, PALE, RED, BLUE, INK, GREEN, STONE, EBONY, BRONZE, IVORY,
    place, box, bead, ring, path, section, loft, plate, diamond, rod,
)
from temple_statues import scarab

CLAY, WOOD = "clay_ochre", "w_walnut"


def blade(mat, root, a, r, h, droop, width, sections=9, twist=.28):
    """Convex upper vein, thin edges and a drooping tip, solid from either side."""
    rows = []
    for i in range(sections+1):
        u=i/sections
        angle=a+twist*u
        x=root[0]+r*cos(angle)*u
        y=root[1]+r*sin(angle)*u
        z=root[2]+h*sin(u*pi*.53)-droop*u**2.3
        w=width*(.018+sin(pi*(.08+.92*u))**.77)
        rows.append([(x-w*d*sin(angle),y+w*d*cos(angle),z+v*w)
                     for d,v in ((-1,0),(0,.29),(1,.025),(0,.16))])
    section(mat,rows)


def papyrus():
    rng=random.Random(181)
    # High shoulder earthenware with foot ring and turned lip.
    loft(CLAY,[(0,.192),(.009,.213),(.04,.213),(.05,.194),(.071,.209),
              (.14,.262),(.235,.31),(.303,.325),(.36,.314),(.411,.278),
              (.441,.267),(.472,.27),(.49,.319),(.508,.315),(.52,.298),
              (.519,.271),(.506,.263),(.465,.246),(.426,.246)],36)
    for z,r,w,mat in [(.048,.203,.008,EBONY),(.092,.229,.006,GOLD),
                      (.272,.322,.011,BLUE),(.291,.326,.006,GOLD),(.389,.3,.012,BLUE),
                      (.352,.319,.007,GOLD),(.454,.269,.009,BLUE),(.5,.318,.006,GOLD)]:
        ring(mat,(0,0,z),r,w,n=36)
    for k in range(22):
        a=k*tau/22
        with place(yaw=a):
            loft(BLUE,[(0,-.249,.128,.002,.004),(0,-.299,.206,.02,.006),
                       (0,-.313,.24,.029,.005),(0,-.319,.261,.035,.005)],10)
            # Diverging blue and turquoise lotus leaves follow the belly.
            for m in [-1,1]:
                path(GREEN if k%2 else GOLD,[(0,-.248,.128),(.021*m,-.296,.204),
                      (.035*m,-.319,.261)],[.003,.0075,.005],6,2)
            diamond(GOLD if k%2 else GREEN,0,-.325,.322,.029,.022,.006)
    loft("hide",[(.436,.246),(.458,.245),(.473,.166),(.472,.026)],24)
    for i in range(16):
        a=rng.uniform(0,tau)
        r=rng.uniform(.115,.221)
        bead("worn_lime" if i%3==0 else "hide",(r*cos(a),r*sin(a),.461),
             (rng.uniform(.011,.032),.023,rng.uniform(.007,.024)),7)
    for k in range(17):
        a=k*.38
        blade(["leaf_light","leaf_dark","papyrus_green"][k%3],(.082*cos(a),.082*sin(a),.448),
              a,rng.uniform(.22,.53),rng.uniform(.38,.85),rng.uniform(.36,.79),rng.uniform(.022,.046))
    for i in range(10):
        a=i*2.394
        h=1.42+.63*(1-i/10)+rng.uniform(-.106,.085)
        r=.044+i*.036
        x,y=r*cos(a),r*sin(a)
        foot=(x*.39,y*.39,.454)
        crown=(x,y,h)
        path("papyrus_green",[foot,(x*.55,y*.58,h*.59),(x*.69,y*.79,h*.81),crown],
             [.017,.013,.01,.009],8,3)
        bead("leaf_light",crown,(.028,.028,.024),8)
        for k in range(6):
            blade("leaf_dark",crown,k*tau/6+a,rng.uniform(.115,.19),.057,
                  rng.uniform(.112,.198),.014,5)
        # Fine flowering umbels. Lighter short rays emerge from a dark green skirt.
        for j in range(36):
            tip=a+j*2.394
            d=rng.uniform(.039,.246)
            hh=rng.uniform(.103,.231)
            base=(x+.015*cos(tip),y+.015*sin(tip),h-.011)
            head=(x+cos(tip)*d,y+sin(tip)*d,h+hh-d*.94)
            belly=(x+.32*d*cos(tip),y+.32*d*sin(tip),h+hh*.86-d*.23)
            color=["leaf_light","fresh_reed","papyrus_green","leaf_dark"][j%4]
            path(color,[base,belly,head],[.0041,.0034,.0014],4,2)
            if j%4==1:
                rod("fresh_reed",head,(head[0]+.022*cos(tip),head[1]+.022*sin(tip),head[2]-.017),
                    .005,.001,5)


def casket():
    """Cedar festival chest with gabled lid and cord between two seal knobs."""
    w,d=1.13,.62
    box(WOOD,(0,0,.414),(w,d,.482),.015)
    for sx in (-1,1):
        for sy in (-1,1):
            with place((sx*.514,sy*.266,0)):
                box(EBONY,(0,0,.324),(.096,.098,.64),.008)
                box(GOLD,(0,0,.047),(.102,.109,.089),.01)
                box(GOLD,(0,0,.155),(.102,.111,.043),.006)
                box(PALE,(0,0,.566),(.1,.1,.016),.003)
                box(GOLD,(0,0,.625),(.104,.113,.05),.004)
    for h in (.206,.583,.648):
        box(GOLD,(0,0,h),(w+.029,d+.034,.031),.006)
        box(EBONY,(0,0,h+.018),(w+.009,d+.015,.009),.002)
    for sy in (-1,1):
        with place(yaw=0 if sy<0 else pi):
            for sx in (-1,1):
                x=sx*.287
                box(BLUE,(x,-.314,.411),(.342,.019,.292),.004)
                box(GOLD,(x,-.326,.411),(.307,.012,.266),.004)
                box(EBONY,(x,-.334,.411),(.291,.009,.252),.006)
                for j in range(10):
                    a=j*tau/10
                    with place((x,-.339,.409),roll=a):
                        plate(GREEN if j%2 else PALE,[(0,.028),(-.021,.084),(0,.118),(.021,.084)],
                              0,.01,.002)
                bead(RED,(x,-.348,.41),(.033,.014,.033),14)
                for j in range(8):
                    diamond(IVORY if j%2 else RED,sx*.503,-.319,.241+j*.041,.017,.016,.007)
            box(GOLD,(0,-.316,.406),(.194,.022,.304),.004)
            box(BLUE,(0,-.332,.406),(.172,.018,.285),.003)
            scarab(.116,0,-.342,.398, GREEN)
            for j in range(24):
                diamond(IVORY if j%2 else GOLD,(j-11.5)*.039,-.325,.619,.014,.012,.006)
        with place(yaw=sy*pi/2):
            box(BLUE,(0,-.57,.399),(.398,.013,.292),.003)
            for j in range(9):
                diamond(GOLD if j%2==0 else "carnelian",.04*(j-4),-.577,.399,.017,.117,.004)
            # Bronze ring pull on each end.
            bead(PALE,(0,-.588,.472),(.032,.032,.032))
            ring(GOLD,(0,-.608,.402),.072,.009,pi/2)
    # Gable end and contrasting, painted exterior roof boards.
    with place(yaw=pi/2):
        plate(WOOD,[(-.327,.657),(-.036,.818),(.036,.818),(.327,.657)],0,1.13,.008)
    for s in (-1,1):
        with place((0,s*.171,.744),pitch=-s*.486):
            box(EBONY,(0,0,0),(1.184,.375,.04),.008)
            for k in range(-3,4):
                x=k*.153
                box(WOOD if k%2 else BLUE,(x,0,.025),(.139,.291,.014),.002)
                for j in range(-2,3):
                    box(GOLD if j%2 else GREEN,(x,.052*j,.036),(.101,.02,.009),.003)
            for j in (-1,1):
                box(GOLD,(0,j*.168,.023),(1.198,.029,.033),.004)
                box(GOLD,(j*.554,0,.023),(.048,.348,.033),.004)
    box(GOLD,(0,0,.849),(1.216,.08,.045),.011)
    for z,y in ((.511,-.359),(.704,-.352)):
        rod(PALE,(0,y+.04,z),(0,-.41,z),.022)
        bead(GOLD,(0,-.411,z),(.041,.018,.041),16)
        bead(RED,(0,-.427,z),(.024,.008,.024))
    for i in (-1,1):
        path("flax",[(.019*i,-.393,.706),(-.017*i,-.386,.516)],.004,8)


def offering():
    rng=random.Random(1890)
    # Two flared supports and a limestone slab with bronze rails.
    for s in (-1,1):
        with place((s*.53,0,0)):
            box("worn_lime",(0,0,.042),(.294,.636,.084),.012)
            box("worn_lime",(0,0,.393),(.206,.52,.665),.011)
            box(GOLD,(0,0,.682),(.272,.59,.029),.006)
            box("worn_lime",(0,0,.715),(.299,.635,.055),.008)
            for v in (-1,1):
                box(BLUE,(0,v*.261,.381),(.14,.009,.485),.001)
                for i in range(4):
                    diamond(GOLD if i%2 else GREEN,0,v*.269,.217+.109*i,.041,.045,.007)
    box("worn_lime",(0,0,.769),(1.505,.737,.091),.014)
    box(GOLD,(0,0,.782),(1.512,.741,.014),.003)
    box(IVORY,(0,0,.819),(1.541,.756,.039),.008)
    # An open bowl with a convex foot and a dark slip on its inner face.
    def dish(x,y,r,h):
        with place((x,y,.839),(r,r,h)):
            loft(GOLD,[(0,.49),(.08,.56),(.24,.56),(.4,.75),(.8,.983),(1,1),
                       (.986,.927),(.73,.82),(.46,.62),(.45,.06)],24)
        ring(BLUE,(x,y,.839+.86*h),r*.988,.004)
    dish(-.45,-.032,.261,.069)
    dish(.013,.121,.18,.152)
    dish(.212,-.193,.142,.091)

    def loaf(p,s,angle):
        with place(p,s,angle):
            # Slightly pinched ends with a scored, baked crust.
            loft("bread",[(.0,.083),(.008,.116),(.046,.131),(.079,.115),(.103,.081),(.121,.025)],20)
            for i in (-1,0,1):
                v=i*.051
                path("bread_cut",[(v-.019,-.086,.094-abs(v)*.36),(v-.012,-.046,.113-abs(v)*.33),
                     (v+.006,.01,.121-abs(v)*.29),(v+.03,.072,.10-abs(v)*.51)],
                    [.002,.008,.009,.002],6,3)
    loaf((-.555,-.044,.879),(.73,1.23,.8),-.25)
    loaf((-.367,-.043,.875),(.71,1.18,.856),-.23)
    loaf((-.447,-.047,.945),(.697,1.34,.88),1.02)
    # Red pomegranates with raised, star-shaped calyxes.
    for x,y,z,r in [(-.075,.135,.977,.082),(.081,.16,.993,.094),(.019,.052,1.079,.079),
                    (-.013,-.206,.909,.07)]:
        with place((x,y,z),r,rng.random()*pi,pitch=rng.uniform(-.6,.8)):
            bead("pomegranate",(0,0,0),(1,.997,.93),15)
            loft("dates",[(.815,.183),(.973,.116),(1.03,.15)],8)
            for i in range(6):
                a=i*tau/6
                rod("pomegranate",(.122*cos(a),.122*sin(a),.96),
                    (.235*cos(a),.235*sin(a),1.18),.095,.01,5)
    # A grape cluster, opposed grape leaves and dates on the front of the table.
    for tier in range(4):
        n=11-tier*3
        for j in range(n):
            a=j*tau/n+tier*.38
            r=.106-.022*tier
            bead("grape",(.21+cos(a)*r,-.183+sin(a)*r,.912+.046*tier+rng.random()*.011),
                 (.033,.034,.037),9)
    for i in range(8):
        a=i*pi/4
        blade("leaf_dark",(.219,-.191,1.074),a,rng.uniform(.064,.14),.032,.065,.023,5)
    path("dates",[(.212,-.193,1.026),(.21,-.183,1.085),(.163,-.171,1.138)],.006,6,2)
    for i in range(6):
        b=bead("dates",(.419+.092*(i%3),-.237+.086*(i//3),.865),(.027,.044,.026),9)
        b.rotation_euler.z=rng.random()*2
    # Tall, burnished wine jug with twin handles.
    with place((.48,.13,.839)):
        loft(CLAY,[(0,.07),(.01,.09),(.029,.088),(.039,.077),(.109,.118),(.21,.14),
            (.262,.143),(.31,.109),(.358,.061),(.429,.049),(.468,.071),(.494,.075),
            (.498,.061),(.486,.049),(.411,.042)],26)
        for z,r,mat in [(.037,.08,BLUE),(.136,.127,BLUE),(.157,.136,GOLD),
                        (.253,.144,GOLD),(.279,.135,BLUE),(.31,.111,GOLD),
                        (.415,.052,BLUE),(.478,.076,GOLD)]:
            ring(mat,(0,0,z),r,.005)
        for s in (-1,1):
            path(BLUE,[(s*.125,0,.245),(s*.185,0,.307),(s*.166,0,.398),
                  (s*.111,0,.423),(s*.047,0,.407)],[.019,.014,.014,.012,.018],10,4)
        for j in range(15):
            with place(yaw=tau*j/15):
                diamond(GOLD,0,-.139,.204,.019,.041,.006)
