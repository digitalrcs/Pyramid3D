"""Wearable corselet, overlapping bronze scales and a separate gilded gorget."""
from math import pi, tau, atan2, cos, sin, sqrt
from temple_mesh import (GOLD, PALE, RED, BLUE, INK, GREEN, STONE, EBONY, BRONZE, IVORY,
    place, box, bead, ring, path, section, loft, plate, diamond, rod)
from temple_statues import scarab

BRASS="old_gilt"
HIDE="hide"


def scale_plate(x,y,z,w,h,m,sweep=0):
    # Thickened edge and a domed centre. Bottom edge covers the next row down.
    outline=[(-w,0),(-w,-h*.63),(-w*.68,-h*.89),(0,-h),(w*.68,-h*.89),(w,-h*.63),(w,0)]
    with place((x,y,z),pitch=sweep):
        section(m,[[(xx*k,yy,zz*k-h*.5*(1-k)) for xx,zz in outline]
                  for yy,k in ((.004,.91),(-.0003,1),(-.006,.89),(-.009,.38))])


def body():
    # Linen-lined, hollow lower cuirass. Vary the taper continually from the
    # skirt to the waist and up to the chest, where the armholes begin.
    stations=[(.029,.255,.164),(.119,.216,.149),(.16,.21,.144),(.278,.224,.154),
              (.355,.24,.166),(.418,.269,.171)]
    def dims(h):
        for i in range(len(stations)-1):
            z0,a,b=stations[i]
            z1,c,d=stations[i+1]
            if h<=z1:
                t=max(0,(h-z0)/(z1-z0))
                return a+(c-a)*t,b+(d-b)*t
        return stations[-1][1:]
    lining=[(0,0,z,w,d) for z,w,d in stations]
    lining.extend((0,0,z,w-.016,d-.016) for z,w,d in reversed(stations))
    loft(HIDE,lining,n=36,closed=True)
    for k in range(36):
        a=k*tau/36
        with place((.23*sin(a),-.148*cos(a),.115),yaw=a):
            # Wide lappets fall clear of the belt.
            with place(pitch=-.33):
                plate(BRASS if k%3 else BLUE,[(-.019,0),(-.02,-.096),(0,-.112),(.02,-.096),(.019,0)],
                      -.005,.013,.002)
                box(GOLD,(0,-.013,-.05),(.005,.006,.088))
    for row in range(6):
        z=.211+row*.041
        rx,ry=dims(z)
        for j in range(29):
            a=tau*(j+.5*(row%2))/29
            w=.105*sqrt((rx*cos(a))**2+(ry*sin(a))**2)
            yaw=atan2(ry*sin(a),rx*cos(a))
            with place((rx*sin(a),-ry*cos(a),z+.0012*row),yaw=yaw):
                scale_plate(0,-.007,0,w,.057,GOLD if (j+2*row)%4==0 else BRASS,-.065)
    for z,r,h,m in [(.095,.23,.014,GOLD),(.104,.229,.049,BLUE),(.151,.229,.009,PALE)]:
        loft(m,[(0,0,z,r-.008,.151),(0,0,z+.002,r,.162),
                (0,0,z+h,r,.162),(0,0,z+h+.004,r-.01,.15),
                (0,0,z+h,.13,.08),(0,0,z,.13,.08)],32,closed=True)
    for i in range(24):
        a=i*tau/24
        with place((.229*sin(a),-.162*cos(a),.13),yaw=a):
            diamond(GREEN if i%2 else GOLD,0,0,0,.017,.019,.005)
    box(GOLD,(0,-.171,.127),(.131,.028,.089),.012)
    box(EBONY,(0,-.188,.127),(.109,.016,.065),.007)
    diamond(RED,0,-.201,.128,.049,.026,.009)


def shoulder(side):
    # Each strap crosses the top of the shoulder, with daylight underneath.
    for offset,w,m in ((0,.046,HIDE),(-.039,.006,GOLD),(.039,.006,GOLD)):
        pts=[((x+offset)*side,y,z) for x,y,z in
             ((.154,-.143,.396),(.161,-.124,.527),(.165,-.093,.626),(.171,.005,.679),
              (.172,.074,.643),(.169,.103,.537),(.146,.136,.399))]
        path(m,pts,w,10,3,squash=.27 if offset==0 else 1,up=(0,-1,0))
    # Three separate articulated courses follow the shoulder and upper arm.
    for rank in range(3):
        rim=[]
        rows=[]
        for t,thick in ((0,-.006),(0,.005),(.26,.011),(.76,.005),(1,.004),(1,-.009)):
            pts=[]
            for j in range(17):
                a=pi*(j/16-.5)
                h=.683-(2-rank)*.071-.103*t
                radius=.105+(2-rank)*.038+.042*sin(t*pi*.5)+thick
                q=cos(a)
                p=((.14+radius*q)*side, (.143+.022*t)*sin(a),h-(1-q)*.078-.018*t*q)
                pts.append(p)
            if t==1 and thick>0:
                rim=pts
            rows.append(pts)
        # The open half-shell must not acquire a flat chord across the armhole.
        section(BRASS if rank!=1 else BLUE,[list(s) for s in zip(*rows)])
        path(PALE,rim,.006,8)
        for j in (2,5,8,11,14):
            x,y,z=rim[j]
            bead(PALE,(x,y,z+.015),(.007,.007,.007),8)


def breastplate():
    # Broad below the ribs, cut back around the arms, a lowered neckline.
    for sign in (-1,1):
        def band(z,rx,d,rise,skin):
            pts=[]
            for k in range(23):
                u=k/11-1
                pts.append((rx*u,sign*(d*(1-.39*u*u)+skin),z+rise*u*u))
            return pts
        layers=[(.365,.243,.169,.004),(.434,.235,.18,.006),
                (.509,.204,.173,.028),(.579,.19,.142,.062)]
        shell=[band(*p,0) for p in layers]+[band(*p,-.017) for p in reversed(layers)]
        section(BRASS,list(zip(*shell)))
        for i in range(3):
            z=.404+.046*i
            for k in range(10):
                u=(k-4.5)/5
                x=u*(.24-i*.012)
                y=.179*(1-.36*u*u)
                with place((x,sign*(y+.005),z+.018*u*u),yaw=(pi if sign>0 else 0)-sign*u*.51):
                    scale_plate(0,0,0,.024-i*.0012,.059,GOLD if (i+k)%4 else BLUE)
        # Raised collar pipes and jewel rows.
        for k in range(8):
            t=k/7
            curve=band(.487+.109*t,.19,.177-.043*t,.102-.042*t,.013)
            path([PALE,BLUE,GREEN,GOLD,RED,GOLD,BLUE,PALE][k],curve,.009,8)
        for k in range(13):
            u=(k-6)/6
            bead(GOLD,(u*.172,sign*(.201-.064*u*u),.486+.091*u*u),.0056,8)
    # Neck has an open centre. Rear and front tips run under the shoulder straps.
    for s in (-1,1):
        path(GOLD,[(s*.095,-.119,.61),(s*.102,-.068,.667),(s*.104,0,.682),
                   (s*.101,.069,.666),(s*.098,.122,.61)],.011,8,2)


def pectoral():
    for s in (-1,1):
        for j in range(9):
            x=.058+.0151*j
            y=-.209+.58*x*x
            z=.42+.0104*j
            with place((s*x,y,z),yaw=s*.77*x,roll=-s*(.38+j*.049)):
                plate(GOLD,[(-.011,.012),(.011,.012),(.012,-.057),(0,-.071),(-.011,-.062)],
                      .001,.014,.001)
                plate(GREEN if j%2 else BLUE,[(-.008,.006),(.008,.006),(.008,-.05),(0,-.061),(-.008,-.05)],
                      -.007,.006)
        path(PALE,[(s*.04,-.216,.428),(s*.095,-.205,.464),
                   (s*.143,-.195,.478),(s*.204,-.171,.53)],[.009,.011,.008,.003],8,3)
    scarab(.095,0,-.224,.426,"teal_glow")
    bead(RED,(0,-.211,.51),(.036,.016,.036),18)
    ring(PALE,(0,-.22,.51),.036,.004,pi/2)


def armour():
    body()
    breastplate()
    for side in (-1,1):
        shoulder(side)
    pectoral()
