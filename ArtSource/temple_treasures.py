"""The five minted designs, a spill of treasure and a crowned falcon votive."""
from math import pi, cos, sin, tau, sqrt
import random
from mathutils import Vector, Matrix
import build_treasures as mint
import build_models as bm
from temple_mesh import (GOLD, PALE, RED, BLUE, INK, GREEN, STONE, EBONY, BRONZE, IVORY,
    place, box, bead, ring, path, section, loft, plate, diamond, rod, keep, PARTS, fuse)
from temple_statues import plinth, eye, relief, scarab
from temple_solar import uraeus


def coin(i):
    # A chased strike, with a different raised sign on each face. Centre each
    # glyph by its artwork instead of the font's baseline or advance.
    rod("old_gilt",(0,-.006,0),(0,.006,0),.08,n=64)
    for j in range(72):
        with place(roll=j*tau/72):
            box(GOLD,(0,0,.079),(.0038,.012,.003),.0005)
    for f in range(2):
        with place(yaw=f*pi):
            rod(GOLD,(0,-.008,0),(0,-.0059,0),.076,n=64)
            rod("old_gilt",(0,-.0084,0),(0,-.0079,0),.059,n=52)
            ring(PALE,(0,-.007,0),.077,.0029,pi/2,60)
            ring(PALE,(0,-.008,0),.059,.0016,pi/2,56)
            for j in range(32):
                with place(roll=j*tau/32):
                    diamond(BLUE if j%4==0 else PALE,0,-.008,.068,.004,.005,.002)
            ob=keep(mint.glyph_relief(mint.GLYPHS[(i+f*2)%5],.00195,.095,-.0096))
            lo=Vector([min(v.co[k] for v in ob.data.vertices) for k in range(3)])
            hi=Vector([max(v.co[k] for v in ob.data.vertices) for k in range(3)])
            k=.087/max(hi.x-lo.x,hi.z-lo.z)
            ob.data.transform(Matrix.Diagonal((k,1,k,1))@Matrix.Translation((-.5*(lo.x+hi.x),0,-.5*(lo.z+hi.z))))
            ob.data.materials[0]=bm.material(PALE)


def hoard():
    # No gold ellipsoid under the coins: layered scatter, uneven rolls, small
    # open vessels, bracelets and loose stones create the entire silhouette.
    rng=random.Random(230)
    for k in range(139):
        a=tau*k*.381966
        r=.6*sqrt((k+.5)/139)
        x,y=cos(a)*r,sin(a)*r*.78
        steps=1
        if k<38:
            steps=rng.randint(1,4)
        if k in (4,18,12,28,2,20,37,24,61):
            steps=rng.randrange(7,14)
        size=rng.uniform(.033,.055)
        bottom=.002+(.005 if k%2==0 else 0)
        for j in range(steps):
            with place((x+rng.uniform(-.006,.006),y+rng.uniform(-.006,.006),bottom+.011*j),
                       pitch=rng.uniform(-.053,.053),roll=rng.uniform(-.052,.052)):
                rod(rng.choice([GOLD,"old_gilt","old_gilt",PALE]),(0,0,0),(0,0,.0104),size,n=14)
                if j==steps-1:
                    rod(GOLD,(0,0,.0101),(0,0,.012),size*.72,n=12)
                    if k%2==0:
                        rod(PALE,(0,0,.012),(0,0,.014),size*.33,n=6)
    # Tall stemmed libation cup and a second one lying on the ground.
    def cup():
        loft(GOLD,[(0,.062),(.009,.071),(.022,.069),(.043,.025),(.068,.016),
              (.134,.019),(.152,.027),(.177,.066),(.198,.081),(.25,.095),(.289,.119),(.302,.117),
              (.303,.108),(.277,.091),(.219,.073),(.18,.03)],24)
        for z,r,mat in ((.027,.059,BLUE),(.152,.029,PALE),(.22,.09,BLUE),(.26,.103,GREEN),(.29,.117,PALE)):
            ring(mat,(0,0,z),r,.0055)
        for j in range(18):
            with place(yaw=tau*j/18):
                diamond(RED,0,-.094,.24,.012,.013)
    with place((.214,.182,.025)):
        cup()
    with place((-.385,-.071,.076),.87,pitch=1.436, yaw=-.49):
        cup()
    for j in range(26):
        a,r=rng.uniform(0,tau),rng.uniform(.16,.65)
        z=.023+(.024 if r<.36 else 0)
        col=rng.choice([GREEN,BLUE,RED,"carnelian","faience"])
        with place((r*cos(a),r*.73*sin(a),z),scale=rng.uniform(.51,1.22)):
            loft(col,[(-.011,.013),(.001,.022),(.018,.015)],7)
    # Jewelled collar, with faience and red jasper spacers spilling out.
    for i in range(48):
        a=tau*i/48
        bead((GOLD,GREEN,GREEN,RED)[i%4],(.318+.172*cos(a),-.151+.126*sin(a),.038+.015*sin(a*2)),.011,8)
    with place((.306,-.284,.049),pitch=-1.36,yaw=.14):
        scarab(.087,0,0,0)
    for j in range(3):
        ring(PALE if j%2 else GOLD,(-.231,.189,.042+j*.015),.091,.009,.08*j)


def horus():
    # Votive falcon. A continuous body, rounded brow and aquiline bill are
    # picked out with incised feather groups and a double crown.
    plinth(.286,.402,.053, BLUE)
    with place((0,0,.053)):
        i=len(PARTS)
        loft(GOLD,[(0,.067,.069,.045,.057),(0,.05,.091,.068,.089),(0,.018,.166,.086,.117),
                   (0,-.003,.216,.097,.119),(0,-.027,.27,.093,.097),(0,-.035,.32,.077,.071),
                   (0,-.039,.351,.065,.057)],22,2)
        bead(GOLD,(0,-.058,.359),(.081,.091,.078),24)
        for s in (-1,1):
            bead(GOLD,(s*.047,-.108,.387),(.034,.03,.015))
            bead(GOLD,(s*.044,-.02,.111),(.039,.041,.067))
        core=fuse(i,GOLD,7200,.0024,5)
        front=relief(core)

        # Swept tail fan and the inlaid leading edges of the wings.
        for j in range(7):
            q=j-3
            path("old_gilt" if j%2 else GOLD,[(.012*q,.087,.183),(.014*q,.153,.088),
                 (.017*q,.19,.014)],[.014,.015,.011],10,3,squash=.32)
        for s in (-1,1):
            for j in range(9):
                u=j/8
                path(BLUE if j%3==1 else "old_gilt",
                    [(s*(.068+.017*u),-.055+.153*u,.267-.042*u),
                     (s*(.1-.023*u),.019+.115*u,.179-.059*u),
                     (s*(.079-.049*u),.14+.043*u,.034+.042*u)],
                    [.017,.0185,.004],10,4,squash=.58,up=(s,0,0))
            path(PALE,[(s*.056,-.086,.262),(s*.097,-.051,.201),
                       (s*.092,.081,.096),(s*.078,.147,.035)],[.003,.005,.004,.001],8,3)
            # Short folded covert feathers overlap the long flight feathers.
            for k in range(3):
                for j in range(6-k):
                    u=j/5
                    x=s*(.094+.006*k-.022*(u-.5)**2)
                    y=-.041+.027*j+.02*k
                    z=.25-.031*k-.031*u
                    bead(GOLD if j%2==k%2 else PALE,(x,y,z),(.008,.017,.025),10)
            # The flared eye stripe and compact teardrop beneath each eye.
            path(BLUE,[front(s*.046,.36),front(s*.054,.339),front(s*.046,.313)],
                 [.005,.009,.0013],8,3)
            path(INK,[front(s*.039,.351),front(s*.032,.335),front(s*.041,.331)],
                 [.003,.003,.001],8,3)
            eye(front,s,.045,.366,.019,.01,.003,IVORY,INK,depth=.0016)
            path(INK,[front(s*.057,.366,.001),front(s*.069,.374,.001),
                      front(s*.076,.373,.001)],[.003,.002,.0005],6,2)
            # Feet clasp a narrow gilded perch on the base.
            path(GOLD,[(s*.049,-.026,.091),(s*.057,-.031,.038),(s*.057,-.07,.018)],
                 [.024,.014,.016],12,2)
            for j in range(-1,2):
                x=s*.057+j*.022
                path(PALE,[(s*.057,-.071,.019),(x,-.091,.026),(x+j*.005,-.135,.015)],
                     [.01,.01,.006],8,2)
                path(INK,[(x,-.13,.016),(x+.005*j,-.145,.013),(x+.006*j,-.148,.004)],
                     [.006,.005,.0008],8,2)
        for k in range(6):
            spans=(.056,.063,.067,.067,.068,.067)
            w=spans[k]
            arc=[]
            for j in range(17):
                t=(j-8)/8
                arc.append(front(w*t,.221+k*.011+t*t*.035,.001))
            path((PALE,BLUE,GREEN,RED,GOLD,BLUE)[k],arc,.0058,8)
        scarab(.043,0,-.126,.19)
        for k in range(3):
            for j in range(6):
                x=(j-2.5)*.016
                z=.143+k*.021
                path("old_gilt",[front(x-.007,z),front(x,z-.011),front(x+.007,z)],.00195,6,2)
        # Wide yellow cere and sharply downturned dark horn.
        bead(PALE,(0,-.143,.358),(.031,.021,.025))
        path(EBONY,[(0,-.151,.362),(0,-.174,.355),(0,-.183,.341),(0,-.18,.323)],
             [.022,.016,.011,.001],14,4)
        bead(GOLD,(0,-.146,.334),(.019,.024,.01))
        for s in (-1,1):
            bead(INK,(s*.023,-.156,.364),.003,8)
        # Crown of Upper and Lower Egypt with inset uraeus.
        with place((0,-.053,.409)):
            loft(RED,[(0,.063),(.017,.076),(.029,.079),(.047,.068)],22)
            ring(GOLD,(0,0,.011),.074,.005)
            loft(GOLD,[(.04,.059),(.076,.05),(.106,.034),(.165,.021),(.181,.023)],24,2)
            bead(PALE,(0,0,.18),(.024,.024,.021),18)
            for k in range(9):
                with place(yaw=tau*k/9):
                    path(PALE,[(0,-.06,.049),(0,-.032,.113),(0,-.022,.164)],
                         [.002,.0016,.0009],6,3)
            plate(RED,[(-.038,.024),(.038,.024),(.028,.125),(-.028,.125)],.057,.016,.004)
            with place((0,-.045,-.039)):
                uraeus(.78)
