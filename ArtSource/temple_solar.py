"""Solar insignia. One double-sided design is used for the hand relic and for the processional barque."""
from math import pi, cos, sin, tau
from temple_mesh import (GOLD, PALE, RED, BLUE, INK, GREEN, STONE, EBONY, BRONZE, IVORY,
    place, box, bead, ring, path, section, loft, plate, diamond, rod)
from temple_statues import plinth


def uraeus(scale=1):
    # Ribbed hood, raised cobra and the coiled tail of the crown.
    with place((0,-.031,.081),scale):
        path(GOLD,[(-.046,.016,-.005),(-.017,.002,-.013),(.004,-.006,-.004),
             (0,-.005,.028),(0,-.004,.052),(0,-.016,.062),(0,-.024,.061)],
             [.001,.004,.008,.006,.008,.007,.004],10,3)
        loft(GOLD,[(0,-.002,.012,.005,.003),(0,-.001,.031,.013,.005),
                   (0,0,.05,.019,.006),(0,0,.059,.012,.006),(0,0,.061,.005,.004)],18)
        for s in (-1,1):
            path(BLUE,[(s*.004,-.005,.022),(s*.013,-.004,.049),(s*.007,-.005,.057)],
                 [.0008,.0035,.001],6,2)
            bead(INK,(s*.0051,-.02,.063),.00145,8)
        for j in range(6):
            rod(PALE,(-.004,-.012,.011+.006*j),(.004,-.012,.011+.006*j),.001,n=6)


def crown():
    # A convex carnelian face held between long, recurved cow horns.
    for s in (-1,1):
        shaft=[(s*.019,.008,.05),(s*.084,.007,.073),(s*.143,.004,.116),
               (s*.173,.001,.188),(s*.17,0,.266),(s*.143,-.003,.332),
               (s*.145,-.008,.365),(s*.161,-.014,.391)]
        path(EBONY,shaft,[.038,.032,.026,.021,.016,.0098,.0058,.0006],16,5)
        path(GOLD,shaft[:3],[.039,.033,.027],16,4)
        # A shaped gold sheath; tapered fine fillets follow the outer curve.
        path(PALE,[(s*.026,-.029,.044),(s*.093,-.025,.08),(s*.145,-.022,.127),
             (s*.175,-.019,.194),(s*.168,-.015,.263),(s*.15,-.013,.306)],
             [.0038,.003,.0025,.002,.0015,.0003],6,4)
        for p,q,r in [((.138,.109),(.145,.119),.028), ((.157,.14),(.161,.15),.025),
                      ((.173,.2),(.174,.205),.022),((.151,.309),(.149,.315),.014)]:
            rod(GOLD,(p[0]*s,.002,p[1]),(q[0]*s,.002,q[1]),r,n=14)
        path(GOLD,shaft[-2:],[.0064,.0009],10,3)
    box(GOLD,(0,.009,.043),(.061,.069,.046),.008)
    cz=.213
    rod("old_gilt",(0,-.009,cz),(0,.009,cz),.144,n=64)
    for side in (0,pi):
        with place(yaw=side):
            bead("sunstone",(0,-.007,cz),(.124,.022,.124),36)
            for r,y,w,mat in ((.144,-.008,.0048,GOLD),(.129,-.01,.0051,PALE),(.123,-.012,.002,RED)):
                ring(mat,(0,y,cz),r,w,pi/2,56)
            for j in range(40):
                a=tau*j/40
                with place((0,-.011,cz),roll=a):
                    diamond(GREEN if j%5==0 else GOLD,0,0,.1365,.0046,.0038,.0025)
            # The plain polished sun remains legible behind the raised guardian.
            uraeus(1.11)


def sun_disk():
    plinth(.187,.108,.038,BLUE)
    with place(scale=.987):
        crown()


def barque():
    plinth(1.28,.6,.187,STONE)
    for x in (-.39,.39):
        box(EBONY,(x,0,.262),(.127,.422,.167),.011)
        for z in (.213,.281):
            box(GOLD,(x,0,z),(.14,.428,.019),.003)
        for s in (-1,1):
            path(GOLD,[(x,s*.185,.22),(x,s*.206,.327),(x,s*.211,.498)],
                 [.035,.024,.014],9,2)
    # Crescent hull with a projecting keel and short strakes.
    stations=[(-1.008,0,.989,.022,.026),(-.98,0,.919,.041,.044),(-.93,0,.755,.075,.086),
             (-.801,0,.608,.14,.103),(-.534,0,.49,.202,.112),(-.28,0,.448,.216,.123),
             (0,0,.443,.216,.125),(.324,0,.448,.214,.119),(.575,0,.491,.194,.11),
             (.817,0,.584,.123,.109),(.94,0,.736,.071,.075),(.981,0,.915,.049,.046),
             (1.031,0,.999,.024,.025)]
    loft("old_gilt",stations,24,4,axis="X")
    for side in (-1,1):
        for dz,mat,w in [(-.5,GOLD,.016),(.11,BLUE,.023),(.395,GREEN,.012),(.68,PALE,.012)]:
            path(mat,[(x,side*r*(1-dz*dz)**.5,z+h*dz) for x,_,z,r,h in stations],
                [min(.009,w) if abs(x)>.968 else w for x,_,z,r,h in stations],8,3)
        for i in range(23):
            x=(i-11)*.061
            diamond(PALE if i%2 else RED,x,side*(.221-.048*abs(x)**2),.464+(.28*x**4+.097*x**2),.017,.011,.007)
    box(BLUE,(0,0,.55),(.961,.329,.08),.018)
    box(GOLD,(0,0,.597),(.994,.355,.031),.009)
    for s in (-1,1):
        with place((s*1.01,0,.963),roll=s*.36):
            loft(GOLD,[(0,.049),(.043,.065),(.104,.094),(.111,.086)],18)
            ring(BLUE,(0,0,.077),.083,.008)
            ring(GREEN,(0,0,.036),.063,.008)
    # The barque carries a shrine. At play distance the disk and both horns
    # dominate the silhouette in profile, approached from the centre of a room.
    with place((0,0,.556),2.72):
        sun_disk()
