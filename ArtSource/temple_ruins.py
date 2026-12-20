"""Tumbled drums and fractured bases. No rigid bodies: GrandHall keeps fixed combat cover."""
import random
from math import sin, cos, tau, pi
from temple_mesh import box, place, section, mesh, loft, plate, path, ring, GOLD, BLUE

LIME, CHIP, OXIDE = "worn_lime", "fresh_lime", "porphyry"


def fracture(h, r, count, seed, rub):
    """A continuous fluted skin and chipped rim around a sloping break."""
    rng = random.Random(seed)
    n = count*7
    rows = [[] for _ in range(9)]
    for i in range(n):
        a = tau*i/n
        # Bundle of reeds cut from one piece of stone, wearing away at each lip.
        v = 1 - .042*(.5+.5*cos(count*a))**2
        top = h*(.88+.071*sin(a+seed)+.038*cos(3*a)+.013*cos(9*a)+rng.uniform(-.009,.009)-.078*max(0.,sin(6*a-1))**6)
        loss = rng.uniform(.011,.045) + .063*max(0.,sin(5*a+.8))**3
        for row,(z,d) in enumerate(((0,.91),(.027,.985),(.088,v),(.45*h,v),(.64*h,v),
                                     (top-h*loss,v),(top-.025,v-loss*.45),(top,v-loss),
                                     (top+.026,.71-.1*sin(2*a)))):
            rows[row].append((r*d*cos(a),r*d*sin(a),z))
    # Only the bottom gets a flat cap. The rock face breaks along the final ring.
    sides = [(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(7) for i in range(n)]
    sides.append(tuple(reversed(range(n))))
    mesh(LIME,[p for row in rows[:-1] for p in row],sides)
    crown = rows[-2]+rows[-1]
    for i in range(n):
        a = tau*i/n
        d = .36 + .06*cos(4*a)
        crown.append((d*r*cos(a),d*r*sin(a), h*(.91+.039*cos(4*a+seed)+rng.uniform(-.012,.012))))
    crown.append((.021,-.055,h*.919))
    facets = [(k+i,k+(i+1)%n,k+n+(i+1)%n,k+n+i) for i in range(n) for k in (0,n)]
    facets += [(2*n+i,2*n+(i+1)%n,3*n) for i in range(n)]
    mesh(CHIP,crown,facets,False)
    # Forked cracks pressed into the flutes. Thin at the tip and thicker at the fault.
    for angle in rub:
        def crack(offsets,width):
            points = []
            widths = []
            for i in range(1,len(offsets)):
                x,y = offsets[i-1]
                u,v = offsets[i]
                for j in range(0 if i==1 else 1,6):
                    t = j/5
                    da,z = x+t*(u-x),y+t*(v-y)
                    a = angle+da
                    d = r*(1-.042*(.5+.5*cos(count*a))**2)+.002
                    points.append((d*cos(a),d*sin(a),h*z))
                    widths.append(width[i-1]+t*(width[i]-width[i-1]))
            path("royal_basalt",points,widths,n=5)
        crack([(0,.73),(.08,.69),(-.1,.61),(-.057,.565),(-.15,.54),(-.145,.49),(-.21,.41)],
              [.001,.014,.018,.012,.008,.005,.001])
        crack([(-.1,.61),(-.18,.597),(-.31,.63),(-.39,.619)],[.014,.011,.004,.001])


def frieze(h,r,count,seed):
    """Lotus cups on a low painted register, with the stone showing through lost paint."""
    rng = random.Random(seed)
    for z,width,mat in ((.075,.11,LIME),(.18,.024,"old_gilt"),(.2,.063,"faience"),
                        (.259,.014,BLUE),(.274,.031,OXIDE),(.305,.016,"old_gilt"),
                        (h*.42,.018,OXIDE),(h*.42+.021,.062,BLUE),(h*.42+.085,.02,"old_gilt")):
        loft(mat,[(z-.006,r*.948),(z+.004,r*1.002),(z+width-.004,r*1.002),(z+width+.006,r*.95)],n=56)
    ring(CHIP,(0,0,.112),r*.999,.025,n=48)
    for j in range(count):
        with place(yaw=(j+.5)*tau/count):
            y = -r
            f = (h*.421-.315)
            optional = rng.random()
            def pigment(m):
                return m if optional>.25 and rng.random()>.072 else LIME
            def leaf(m,outline):
                plate(pigment(m),[(x,.308+f*z) for x,z in outline], y,.026)
            leaf("faience", [(-.017,0),(.017,0),(.011,.46),(-.011,.46)])
            for s in (-1,1):
                leaf(OXIDE,[(0,0),(s*.047,.11),(s*.085,.54),(s*.012,.222)])
                leaf(BLUE,[(s*.008,.311),(s*.037,.645),(s*.111,.858),(s*.067,.486)])
                if optional > .138:
                    leaf("old_gilt",[(s*.016,.31),(s*.091,.46),(s*.116,.643),(s*.108,.402)])
            leaf("faience",[(0,.32),(-.041,.68),(0,.953),(.041,.68)])
            with place((0,-.016,0)):
                leaf("old_gilt",[(-.055,.32),(.055,.32),(.061,.38),(-.061,.38)])


def fragment(seed,x,y,w,d,h):
    rng = random.Random(seed)
    rows = [[],[],[]]
    for j in range(7):
        a = tau*j/7
        u,v = w*cos(a)*rng.uniform(.4,.59),d*sin(a)*rng.uniform(.4,.59)
        rows[0].append((x+u*.89,y+v*.89,0.))
        rows[1].append((x+u,y+v,h*rng.uniform(.39,.63)))
        rows[2].append((x+u*.68,y+v*.68,h*(.81+.19*sin(a+seed))))
    section(CHIP if seed%3 else LIME,rows,False)


def fallen():
    # Length across X, cylinder centre 0.85 m above the ground.
    with place((-1.3,0,.846),roll=pi/2):
        fracture(2.63,.822,18,29,(-1.86,-3.15,.73))
        frieze(2.63,.822,18,29)


def drum():
    fallen()
    fragment(22,-1.83,-.62,.78,.49,.51)
    fragment(4,-1.49,-.96,.28,.32,.109)
    fragment(33,1.18,-.61,.67,.44,.224)
    fragment(34,1.45,-.04,.45,.33,.255)
    fragment(19,.39,.86,.31,.35,.142)


def stump():
    box(LIME,(0,0,.16),(2.39,2.39,.32),.066)
    box(OXIDE,(0,0,.302),(2.345,2.345,.071),.028)
    box(CHIP,(0,0,.405),(2.31,2.31,.18),.044)
    loft(LIME,[(.43,1.055),(.502,1.113),(.562,1.09),(.657,.947),(.73,.884)],48)
    with place((0,0,.545)):
        fracture(2.487,.892,18,33,(-1.65,-.51,1.68))
        frieze(2.487,.892,18,33)
    with place((.25,-.2,.495)):
        fragment(11,.66,-.79,.42,.21,.184)
        fragment(13,.492,-.86,.145,.137,.092)


def ruin():
    # A small breakable group. Centre the combined bounds on Decor's placement point.
    with place((-.95,.12,0),.432,yaw=-.13):
        stump()
    with place((.604,-.048,0),(.767,.492,.492),yaw=.211):
        fallen()
    fragment(2,.99,-.481,.54,.34,.187)
    fragment(12,-.682,-.473,.51,.341,.212)
    fragment(21,-.505,-.591,.154,.14,.081)
    fragment(37,1.362,.53,.398,.254,.18)
    fragment(46,1.502,.12,.235,.252,.101)
