"""Mikhail and the festival wine bottle. Blender 5.3, factory background mode.
Build a desktop rig and a separate throwable from one rest pose.
Use Blender 5.3 --background --factory-startup --python-exit-code 1 --python ArtSource/build_mikhail.py.
Dimensions and pivots are in metres. Author in character space (+Y up, +Z ahead).
"""
from pathlib import Path
from math import sin,cos,tau,pi,radians,sqrt,atan2,exp
from mathutils import Vector as V,Matrix
import bpy,bmesh,struct,sys

assert bpy.app.background and '--factory-startup' in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)
base=Path(__file__).resolve().parents[1]
src=base/'Builds'/'Art'/'Mikhail'
dst=base/'Assets'/'Resources'/'Models'
src.mkdir(parents=True,exist_ok=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
# Palettes use the game's surface families, mapped to the HDRP material library.
palette=[]
def dye(label,h,gloss=.28,layer=0,metal=0.):
    m=bpy.data.materials.new(label)
    color=tuple((v/255)**2.2 for v in bytes.fromhex(h))+(1.,)
    m.diffuse_color=color
    m.metallic=metal
    m.roughness=1-gloss
    p=m.node_tree.nodes.get('Principled BSDF')
    for key,value in [('Base Color',color),('Metallic',metal),('Roughness',1-gloss)]:
        p.inputs[key].default_value=value
    if layer:
        noise=m.node_tree.nodes.new('ShaderNodeTexNoise')
        noise.inputs['Scale'].default_value=180 if layer==6 else 87
        bump=m.node_tree.nodes.new('ShaderNodeBump')
        bump.inputs['Strength'].default_value=.18
        bump.inputs['Distance'].default_value=.004
        m.node_tree.links.new(noise.outputs['Fac'],bump.inputs['Height'])
        m.node_tree.links.new(bump.outputs[0],p.inputs['Normal'])
    palette.append((m,bytes.fromhex(h),round(gloss*255),layer,round(metal*255)))
    return len(palette)-1

# Sunken umber, salt bloom and resin. The skin and fibre layers are already
# available as separate scanned surfaces. Reserve the purest greens for the wine.
skin=dye('Natron-dried skin','817460',.24,11)
cranium=dye('Royal natron','75614C',.26,14)
warm=dye('Exposed ridges','A79374',.22,11)
shade=dye('Hollow','564B40',.16,11)
crease=dye('Desiccation','464342',.14,11)
lip=dye('Dried lip','564037',.16,11)
mouth=dye('Hollow jaw','1A1319',.08)
kohl=dye('Resin and kohl','1F1A21',.21)
ivory=dye('Chipped enamel','BA9B67',.34,12)
iris=dye('Clouded jade','42958E',.69)
glaze=dye('Milky lens','ABCFBC',.74)
gilt=dye('Antique gold','D5A64C',.66,1,.68)
pale=dye('Worn gold rims','FFE396',.75,1,.67)
bronze=dye('Chased bronze','955333',.42,1,.64)
patina=dye('Verdigris','3D7A6C',.33,1,.31)
teal=dye('Turquoise','139887',.60,1,.17)
carn=dye('Carnelian','CC4B27',.61,1,.24)
blue=dye('Lapis','275F97',.54,1,.21)
ink=dye('Dark enamel','162D44',.39,1,.22)
linen=dye('Dusty flax','D0BD9A',.16,6)
pleat=dye('Linen fold','9A8564',.15,7)
wrap=dye('Embalming cloth','CEBB9D',.21,6)
fray=dye('Old bindings','92846C',.14,13)
purple=dye('Faded madder','8F4133',.22,6)
sandal=dye('Sandal hide','BD8953',.24,4)
glass=dye('Malachite glass','0DA07E',.95,1,.34)
deep=dye('Deep wine glass','08745B',.86,1,.39)
glint=dye('Bottle glint','92FFF0',.95,1,.43)
wax=dye('Sealing wax','B52927',.55)
cork=dye('Stopper','BC8751',.14,2)

def blend(v):return V((v[0],-v[2],v[1]))
def game(v):return V((v.x,v.z,-v.y))
def row(x,y,z):return V((x,y,z))
class Part:
    def __init__(self,name,pivot,parent=-1):
        self.name=name;self.pivot=V(pivot);self.parent=parent
        self.v=[];self.f=[];self.m=[];self.arcs={}
    def ring(self,points):
        i=len(self.v);self.v.extend(V(p) for p in points)
        return list(range(i,len(self.v)))
    def face(self,vertices,col):
        self.f.append(list(vertices));self.m.append(col)
    def shell(self,lines,col,closed=True):
        rings=[self.ring(line) for line in lines]
        for i,(a,b) in enumerate(zip(rings,rings[1:])):
            for j in range(len(a)):
                self.face((a[j-1],a[j],b[j],b[j-1]),col(i,j) if callable(col) else col)
        if closed:
            self.face(rings[0][::-1],col(0,0) if callable(col) else col)
            self.face(rings[-1],col(len(rings)-2,0) if callable(col) else col)
    # Profile rows are (height, half-width, half-depth, forward offset, centre X).
    def lathe(self,rows,col,n=16,shape=None):
        # One continuous unroll around a limb or strip of linen. The seam is
        # on the back, away from the face. Cap UVs remain planar.
        # Preserve individual embroidered pleats and scallops, add resolution
        # to the cylindrical castings, the glass bottle and the exposed skin.
        if shape!=fold:
            n*=2
        r=max((v[1]+v[2])*.5 for v in rows)
        start=len(self.v)
        def loop(i,line):
            y,rx,rz,z,x=(*line,0,0)[:5]
            for j in range(n):
                a=tau*j/n
                pt=row(x+rx*sin(a),y,z+rz*cos(a))
                yield shape(pt,i,j,a) if shape else pt
        self.shell([loop(i,line) for i,line in enumerate(rows)],col)
        if self.name!='Vintage':
            for i in range(len(rows)):
                for j in range(n):
                    self.arcs[start+i*n+j]=(j/n,r)
    def oval(self,at,r,col,n=10,bands=6,rot=None):
        n=max(9,n+4)
        bands+=3
        loc=V(at);lines=[]
        for i in range(1,bands+1):
            b=pi*((i-.84)/(bands-.68)-.5)
            ring=[]
            for j in range(n):
                a=tau*j/n
                p=row(r[0]*sin(a)*cos(b),r[1]*sin(b),r[2]*cos(a)*cos(b))
                ring.append(loc+(rot@p if rot else p))
            lines.append(ring)
        self.shell(lines,col)
    def tube(self,pts,r,col,n=6):
        n=max(7,n+2)
        pts=[V(p) for p in pts];lines=[];side=row(0,0,1)
        for i,p in enumerate(pts):
            d=(pts[min(len(pts)-1,i+1)]-pts[max(i-1,0)]).normalized()
            if abs(d.dot(side))>.965:side=row(1,0,0)
            a=d.cross(side).normalized();side=a.cross(d).normalized()
            size=r[i] if type(r) in (tuple,list) else r
            lines.append([p+size*(cos(tau*k/n)*side+sin(tau*k/n)*a) for k in range(n)])
        self.shell(lines,col)
    def band(self,y,rx,rz,z,x,h,c,n=14):
        self.lathe([(y-h*.5,rx*.954,rz*.954,z,x),(y-h*.32,rx,rz,z,x),
                    (y+h*.32,rx,rz,z,x),(y+h*.5,rx*.954,rz*.954,z,x)],c,n)
    def plaque(self,points,c,thick=.009):
        centre=sum((V(t) for t in points),V((0,0,0)))/len(points)
        self.shell([[V(t)-row(0,0,thick) for t in points],points,
                    [V(t).lerp(centre,.12)+row(0,0,thick*.39) for t in points]],c)
    def gem(self,x,y,z,w,h,c):
        self.plaque([(x,y+h,z),(x+w,y,z),(x,y-h,z),(x-w,y,z)],gilt)
        self.oval((x,y,z+.007),(w*.69,h*.7,.011),c,8,4)
    def finish(self,parent=None):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata([blend(v-self.pivot) for v in self.v],[],self.f)
        for mat,*_ in palette:mesh.materials.append(mat)
        for face,col in zip(mesh.polygons,self.m):face.material_index=col
        assert not mesh.validate(verbose=True),self.name
        bm=bmesh.new();bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        assert all(e.is_manifold for e in bm.edges),self.name
        for f in bm.faces:f.smooth=True
        for e in bm.edges:e.smooth=e.calc_face_angle()<radians(55)
        bm.to_mesh(mesh);bm.free();mesh.update()
        ob=bpy.data.objects.new(self.name,mesh);scene.collection.objects.link(ob)
        ob.parent=parent.obj if parent else None
        ob.location=blend(self.pivot-parent.pivot if parent else self.pivot)
        self.obj=ob
        uv=mesh.uv_layers.new(name='Festival')
        for f in mesh.polygons:
            k=max(range(3),key=lambda j:abs(f.normal[j]))
            layer=palette[f.material_index][3]
            unwrap=len(f.vertices)==4 and f.vertices[0] in self.arcs and layer in (6,7,11,13,14)
            if unwrap:seam=max(self.arcs[j][0] for j in f.vertices)>.5
            for j in f.loop_indices:
                vertex=mesh.loops[j].vertex_index
                p=mesh.vertices[vertex].co
                scale=3.55 if layer==11 else 1.14 if layer in (6,7,13) else 2.7
                if layer==14:
                    # Cranial UVs follow constant-height contours. Keep the seam
                    # behind the ears so the painted folds span both temples.
                    u,r=self.arcs[vertex]
                    u=(u-1 if seam and u>=.5 else u)
                    uv.data[j].uv=(.5+u,(p.z+self.pivot.y-1.64)/.391)
                elif unwrap:
                    u,r=self.arcs[vertex]
                    u=(u-1 if seam and u>=.5 else u)*r*tau
                    uv.data[j].uv=((u+.08*p.z)*scale,(p.z-.08*u)*scale)
                else:uv.data[j].uv=(p[(k+1)%3]*scale,p[(k+2)%3]*scale)
        mesh.calc_loop_triangles()
        vertices={};tris=[]
        for tri in mesh.loop_triangles:
            _,rgb,g,layer,m=palette[tri.material_index]
            for j in tri.loops:
                v=game(mesh.vertices[mesh.loops[j].vertex_index].co)+self.pivot
                norm=game(mesh.corner_normals[j].vector)
                assert norm.length>.99
                # Explicit palette index for scanned cloth, leather, skin,
                # enamel and metal. The Blender material survives the import.
                data=struct.pack('<3f3f2fB',*v,*norm,*uv.data[j].uv,tri.material_index)
                tris.append(vertices.setdefault(data,len(vertices)))
        assert len(vertices)<65535
        self.data=struct.pack('<b3fII',self.parent,*self.pivot,len(vertices),len(tris))
        self.data+=self.name.encode('ascii')+b'\x00'+b''.join(vertices.keys())+struct.pack('<%dH'%len(tris),*tris)
        return len(vertices),len(tris)//3

bones=[]
def bone(name,pivot,parent=-1):
    b=Part(name,pivot,parent)
    bones.append(b)
    return b

# Wrap a strip around a tapered limb. Frayed and dipped edges show age in
# silhouette, while the weave, stains and nicks remain one surface pass.
def strip(p,x,y,z,rx,rz,h,tilt,colour,n=12,fringe=.003):
    def shape(v,i,j,a):
        v.y+=tilt*sin(a)+.005*sin(2*a+y*8)+fringe*sin(17*j+y*290)*(1 if not i else .56)
        v.y-=fringe*2.6 if not i and j==int(y*101)%n else 0
        return v
    p.lathe([(y-h*.5,rx,rz,z,x),(y+h*.38,rx+.002,rz+.002,z,x),
             (y+h*.5,rx-.002,rz-.002,z,x)],lambda i,j:colour if not i else pleat,n,shape)
def shard(p,x,y,z,w,h,d,c):
    p.plaque([(x-w,y+h,z),(x+w,y+h*.78,z),(x+w*.8,y-h*.9,z+d),
              (x-w*.37,y-h*.66,z+d),(x-w*.83,y-h,z+d)],c,.003)

# Shorter, torn shendyt. The front apron clears a bent knee.
p=bone('Belt',(0,.987,0))
def fold(pt,i,j,a):
    d=(.009 if j%2==0 else -.006)*(1-.22*i)
    pt.x+=sin(a)*d;pt.z+=cos(a)*d
    pt.y+=(.027*sin(a)+.039*cos(2*a)-.026*cos(3*a)+.013*sin(9*a)+
           (.047 if j in (6,15,31,38) else -.027 if j in (7,21,40,43) else 0)) if i<2 else .003*cos(a)
    return pt
p.lathe([(.672,.254,.216,.024),(.693,.251,.215,.024),
         (.923,.187,.146,.013),(1.011,.162,.134,.011)],
        lambda i,j:((fray if j%4 else bronze),pleat if j%2 else linen,linen)[i],48,fold)
p.lathe([(.935,.192,.152,.013),(.953,.193,.153,.013),(.963,.19,.152,.013),
         (1.026,.188,.15,.012),(1.041,.188,.148,.012),(1.048,.178,.145,.012)],
        lambda i,j:(purple,gilt,blue if j%3 else ink,gilt,bronze)[i],28)
for s in [-1,1]:
    p.tube([(s*.071,.958,.158),(s*.091,.826,.184),(s*.115,.663,.223)],.008,gilt,5)
    p.tube([(s*.099,.942,.147),(s*.131,.837,.153),(s*.169,.676,.188)],.009,blue,5)
    for i in range(3):
        a=.53+i*.303
        p.oval((s*.19*sin(a),.995,.012+.15*cos(a)),(.011,.02,.011),patina if i==1 else gilt,6,3)
# Fraying around the pleats and half-rotted stitching at the torn hem.
for i in range(31):
    a=(i-15)*.07
    y=.67+.027*sin(a)+.039*cos(2*a)-.026*cos(3*a)+.013*sin(9*a)
    x=.254*sin(a);z=.024+.216*cos(a)
    if abs(x)<.112:continue
    h=.019+.016*sin(i*8.7)
    p.tube([(x,y+.034,z-.003),(x+.004,y+.009,z+.004),(x+.005*sin(i*21),y-h,z+.006)],
           [.0024,.0018,.0003],fray if i%3 else linen,4)
# A broken trailing edge, a cracked central plate and an alternating faience inlay.
for x,y,z,w,h in [(-.158,.682,.19,.023,.064),(-.182,.679,.171,.014,.086),(.143,.696,.202,.018,.056)]:
    shard(p,x,y,z,w,h,.014,pleat)
p.plaque([(-.069,.97,.173),(.069,.97,.173),(.107,.677,.245),(.044,.624,.252),
          (.028,.642,.253),(.025,.614,.253),(0,.596,.255),(-.108,.68,.245)],gilt,.012)
p.plaque([(-.058,.946,.183),(.058,.946,.183),(.094,.69,.253),(0,.616,.258),(-.094,.69,.253)],ink)
for k in range(7):
    y=.68+.037*k;w=.081-.005*k;z=.256-.0095*k
    p.plaque([(-w,y+.024,z),(0,y-.003,z+.009),(w,y+.024,z),(w,y+.007,z),
        (0,y-.019,z+.009),(-w,y+.007,z)],(patina,gilt,blue,carn,teal,gilt,teal)[k],.005)
p.gem(0,.996,.173,.068,.069,carn)
p.oval((0,.997,.188),(.017,.029,.009),pale,8,4)
for s in (-1,1):
    p.tube([(s*.012,1.017,.192),(s*.028,1.002,.188),(s*.015,.982,.193)],.003,bronze,4)

# A thin rib cage wrapped with overlapping linen and a torn red sash.
p=bone('Chest',(0,1.022,.003),0)
p.lathe([(.98,.167,.132,.012),(1.05,.158,.121,.007),(1.115,.146,.108,.001),
         (1.19,.151,.116,-.009),(1.27,.176,.14,-.009),(1.344,.201,.156,-.005),
         (1.43,.222,.159,-.01),(1.509,.239,.146,-.014),(1.56,.214,.128,-.018),
         (1.603,.167,.105,-.015),(1.631,.076,.065,.004),(1.736,.064,.068,.013)],
         lambda i,j: (shade if i>=9 else pleat if i<5 else linen),20)
for i,(y,w,d,z,h,r,c) in enumerate([
    (1.071,.166,.135,.007,.076,.027,linen),(1.122,.159,.125,.002,.054,-.024,pleat),
    (1.174,.163,.128,-.003,.067,.02,wrap),(1.221,.176,.141,-.003,.059,.029,linen),
    (1.272,.193,.15,-.004,.062,-.042,pleat),(1.31,.205,.164,-.006,.042,-.036,linen)]):
    strip(p,0,y,z,w,d,h,r,c,18,.006)
def scarf(pt,i,j,a):
    pt.y+=.091*sin(a)-.023*cos(a*2)
    return pt
p.lathe([(1.109,.178,.15,.004),(1.119,.18,.154,.004),(1.161,.181,.155,.004),(1.17,.179,.151,.004)],
    lambda i,j:(bronze,purple,gilt)[i],24,scarf)
for s in (-1,1):
    p.tube([(s*.03,1.587,.08),(s*.044,1.638,.065),(s*.059,1.699,.043)],[.014,.009,.004],warm,5)
# The wesekh collar has chipped faience tiles and a little winged scarab.
def chest(pt,i,j,a):
    pt.y-=(.139-.009*i)*max(0,cos(a))**2
    return pt
p.lathe([(1.458,.239,.17,.009),(1.474,.24,.175,.009),(1.497,.241,.177,.009),
         (1.511,.238,.177,.009),(1.531,.235,.175,.008),(1.541,.234,.174,.008),
         (1.555,.222,.168,.007),(1.568,.213,.16,.006),(1.595,.186,.146,.004),
         (1.618,.156,.126,.003),(1.645,.115,.102,.002),(1.655,.084,.085,0)],
       lambda i,j:bronze if (j*7+i*3)%27==0 else
       (gilt,blue if j%2 else teal,pale,ink if j%3 else carn,gilt,teal,bronze,
        blue if j%2 else ink,gilt if j%3 else patina,blue,gilt)[i],36,chest)
for i in range(-8,9):
    if i in [-6,5]:continue
    a=i*.162
    p.oval((.238*sin(a),1.449-.139*cos(a)**2,.01+.173*cos(a)),(.008,.015,.008),
           gilt if i%2 else teal,5,3)
for s in (-1,1):
    for i in range(3):
        y=1.324+i*.022;w=.094+.016*i
        p.plaque([(s*.024,y,.202),(s*w,y+.054,.166),(s*(w+.013),y+.077,.157),
                  (s*.026,y+.019,.203)],(gilt,blue,pale)[i])
    for j in range(5):
        a=.19+.235*j
        x=s*.229*sin(a);y=1.547-.094*cos(a)**2;z=.009+.176*cos(a)
        p.oval((x,y,z),(.007,.008,.006),pale if j!=3 else patina,5,3)
p.oval((0,1.354,.199),(.04,.055,.015),gilt)
p.oval((0,1.354,.211),(.03,.046,.014),teal,8,5)
p.tube([(0,1.317,.225),(0,1.357,.226),(0,1.388,.221)],.004,blue,5)
p.oval((0,1.43,.195),(.025,.026,.011),carn,8,4)

# Raise the wire cloisonne settings between rows of stones on the usekh.
for r in range(3):
    rx,rz,y,drop=[(.243,.18,1.48,.128),(.237,.179,1.539,.098),(.213,.166,1.57,.076)][r]
    arc=[]
    for j in range(57):
        a=(j-28)*.056
        arc.append((rx*sin(a),y-drop*cos(a)**2,.009+rz*cos(a)))
    p.tube(arc,.0027,gilt,6)
    for k in range(0,57,4):
        if k in (24,28,32) and r==0:continue
        x,y,z=arc[k]
        p.oval((x,y-.006,z+.002),(.0043,.005,.004),pale if k%8 else carn,5,3)
# Scalp exposed above a thin uraeus. Recede the temples, sockets and sides
# of the mouth. Preserve the projecting zygoma, bony ridge and pointed chin.
p=bone('Head',(0,1.661,.004),1)
skull=[(1.647,.037,.057,.046),(1.659,.056,.088,.052),(1.673,.072,.105,.042),
       (1.686,.091,.107,.031),(1.7,.096,.114,.022),(1.717,.094,.121,.016),
       (1.736,.092,.124,.012),(1.756,.097,.131,.008),(1.775,.116,.139,.003),
       (1.788,.127,.144,.002),(1.803,.124,.137,.002),(1.82,.118,.136,0),
       (1.837,.119,.14,0),(1.85,.119,.146,0),(1.862,.121,.151,-.002),
       (1.881,.124,.153,-.004),(1.908,.127,.152,-.006),(1.934,.126,.148,-.009),
       (1.962,.118,.141,-.012),(1.985,.104,.123,-.012),(2.005,.078,.095,-.012),
       (2.018,.047,.06,-.012),(2.024,.018,.024,-.012)]
def sculpt(pt,i,j,a):
    x=abs(pt.x);y=pt.y;f=max(0,cos(a))
    def bell(x0,y0,w,h):return exp(-((x-x0)/w)**2-((y-y0)/h)**2)
    pt.z+=f*(.015*bell(.074,1.786,.036,.014)-.03*bell(.05,1.821,.036,.021)+
        .019*bell(.047,1.855,.041,.011)-.024*bell(.067,1.746,.027,.025)+
        .008*bell(.008,1.736,.049,.015)+.008*bell(.015,1.67,.036,.014)-
        .013*bell(.028,1.713,.033,.012))+.00077*sin(123*pt.x+y*57)+.00058*sin(217*y+43*pt.x)*cos(151*pt.x)
    return pt
# Intermediate loops let the hollow eye sockets, cheek hollows and
# irregular erosion alter the actual contours instead of just the colour.
profile=[]
for a,b in zip(skull,skull[1:]):
    profile.extend([a,tuple(.5*(j+k) for j,k in zip(a,b))])
profile.append(skull[-1])
p.lathe(profile,cranium,48,sculpt)
def face(x,y):
    for a,b in zip(skull,skull[1:]):
        if a[0]<=y<=b[0]:
            t=(y-a[0])/(b[0]-a[0])
            rx,rz,z=[v*(1-t)+w*t for v,w in zip(a[1:],b[1:])]
            f=sqrt(max(.001,1-(x/rx)**2))
            return sculpt(row(x,y,z+rz*f),0,0,atan2(x,rx*f)).z
    raise ValueError(y)
def cut(path,c,r=.002,z=.0011):
    p.tube([(x,y,face(x,y)+z) for x,y in path],
           [r*(.28 if i in (0,len(path)-1) else 1) for i in range(len(path))],c,4)
for s in [-1,1]:
    p.oval((s*.125,1.789,-.009),(.024,.049,.016),skin,8,4)
    p.oval((s*.134,1.793,.001),(.014,.03,.009),crease,7,4)
    p.tube([(s*.126,1.754,.001),(s*.12,1.725,.006),(s*.136,1.704,.013),
            (s*.153,1.722,.008),(s*.15,1.74,.002),(s*.133,1.754,.003)],.0047,gilt,5)
    p.oval((s*.13,1.752,.012),(.008,.011,.006),teal,6,3)
    # The cartilage has thinned to a split outer rim.
    p.tube([(s*.123,1.82,.002),(s*.13,1.831,-.001),(s*.144,1.82,-.004),
                (s*.149,1.79,-.001),(s*.139,1.766,.004)],.0034,warm)
    # Kohl clings to one ragged lid. The eye is opaque, with a cool annular
    # iris, a pinprick of reflected light and no living pupil.
    rot=Matrix.Rotation(s*.35,3,'Y')@Matrix.Rotation(s*.12,3,'Z')
    def eye(pos,r,c,n=10,b=4):
        p.oval((s*pos[0],pos[1],pos[2]),r,c,n,b,rot)
    size=1 if s>0 else .75
    eye((.052,1.82,.111),(.045,.027,.023),mouth,12,6)
    eye((.05,1.82,.128),(.031,.013*size,.011),kohl)
    eye((.05,1.818,.135),(.019,.0096*size,.007),iris,12,5)
    eye((.047,1.818,.142),(.0078,.008*size,.0035),glaze,10,5)
    p.tube([(s*.022,1.824,.141),(s*.036,1.832,.144),(s*.055,1.833,.14),
            (s*.076,1.83,.123),(s*.1,1.837,.086)],[.0015,.004,.005,.004,.001],kohl,5)
    p.tube([(s*.021,1.807,.14),(s*.045,1.798,.144),(s*.064,1.795,.134),
            (s*.089,1.804,.111)],[.001,.003,.004,.001],shade,5)
    cut([(s*.016,1.852),(s*.039,1.86),(s*.065,1.861+.004*s),(s*.086,1.852),(s*.103,1.846)],crease,.0045)
    cut([(s*.027,1.848),(s*.054,1.851),(s*.078,1.848),(s*.094,1.841)],warm,.004)
    cut([(s*.044,1.777),(s*.069,1.774),(s*.094,1.783),(s*.11,1.79)],warm,.003)
    cut([(s*.038,1.766),(s*.05,1.752),(s*.056,1.735),(s*.068,1.707)],crease,.003)
    cut([(s*.043,1.768),(s*.058,1.75),(s*.063,1.733),(s*.074,1.71)],warm,.003)
    cut([(s*.081,1.772),(s*.078,1.75),(s*.075,1.747),(s*.079,1.72)],shade,.002)
    cut([(s*.066,1.698),(s*.051,1.689),(s*.037,1.68),(s*.024,1.678)],warm,.0025)
# Collapsed cartilage leaves two dark, irregular nasal openings.
p.lathe([(1.755,.013,.009,.147),(1.767,.026,.014,.15),(1.778,.02,.016,.152),
         (1.81,.012,.014,.144),(1.848,.014,.01,.142)],skin,10)
for s in (-1,1):
    p.plaque([(s*.003,1.766,.167),(s*.017,1.764,.164),(s*.02,1.77,.162),
              (s*.008,1.794+.004*s,.162),(s*.004,1.789,.165)],mouth,.007)
    # Curl of the eyelid, clefts from cheek to jaw and exposed nasal margin.
    p.tube([(s*.028,1.809,.142),(s*.046,1.806,.148),(s*.062,1.807,.141),(s*.077,1.812,.129)],
           [.001,.0038,.0025,.0004],shade,6)
    p.tube([(s*.023,1.826,.141),(s*.041,1.831,.148),(s*.058,1.83,.144),(s*.074,1.828,.131)],
           [.0007,.0029,.0031,.0005],warm,6)
    for k in range(4):
        x=.052+k*.006
        cut([(s*x,1.739+k*.004),(s*(x+.007),1.743+k*.004),(s*(x+.011),1.751+k*.004)],crease,.00135,.0007)
    cut([(s*.019,1.773),(s*.026,1.767),(s*.036,1.76)],shade,.003)
# A rictus with individually chipped teeth. The scar pulls up one corner.
p.tube([(-.055,1.707,.104),(-.039,1.71,.13),(-.019,1.712,.14),
        (.004,1.714,.143),(.026,1.716,.14),(.046,1.723,.128),(.058,1.737,.102)],
       [.003,.011,.015,.016,.015,.011,.002],mouth,8)
for i in range(-4,5):
    x=i*.0105;y=1.716+.15*x+.004*(i/4)**2;z=.16-.028*(i/4)**2
    h=.00485+.00155*cos(i*7)
    if i not in (-3,4):shard(p,x,y+h*.64,z,.0044,h,.001,ivory)
    if i not in (-2,-1,3,4):shard(p,x+.001,y-.008,z-.003,.0039,.0037+.001*sin(i*4),.001,ivory)
p.tube([(-.04,1.698,.126),(-.018,1.696,.146),(.01,1.697,.149),(.03,1.702,.14),(.048,1.718,.118)],
       [.001,.004,.004,.003,.001],lip,5)
cut([(.053,1.725),(.063,1.741),(.077,1.758),(.072,1.765),(.09,1.781)],crease,.0024)
# Splits run over the dome, along the temple and down from a damaged socket.
for line in [
    [(-.04,2.004),(-.056,1.981),(-.044,1.967),(-.055,1.961),(-.052,1.944),(-.07,1.925),(-.068,1.895)],
    [(-.053,1.944),(-.034,1.937),(-.026,1.927),(-.008,1.929)],
    [(.079,1.97),(.072,1.956),(.083,1.939),(.077,1.927),(.089,1.914)],
    [(-.096,1.835),(-.1,1.813),(-.091,1.795),(-.102,1.783),(-.091,1.77)],
    [(.018,1.94),(.037,1.934),(.044,1.917),(.053,1.913),(.046,1.899)],
    [(-.03,1.8),(-.043,1.79),(-.04,1.777),(-.048,1.762),(-.045,1.751)]]:
    cut(line,crease,.0019,.001)
for i in range(2):
    y=1.909+i*.011
    cut([(-.06,y+.002),(-.028,y),(0,y+.001),(.024,y-.001),(.053,y+.002)],shade,.0013)
# Branches along the cracks and shallow crosswise creases between them.
for s in [-1,1]:
    for i in range(4):
        a=.058+.005*i
        h=1.805-.0048*i
        cut([(s*a,h),(s*(a+.009),h+.0012),(s*(a+.018),h+.004),(s*(a+.026),h+.0031)],shade,.00083,.00045)
    for i in range(3):
        a=.062+.004*i
        h=1.768-.007*i
        cut([(s*a,h),(s*(a+.01),h+.005),(s*(a+.016),h+.011)],warm,.00096,.00052)
    cut([(s*.084,1.82),(s*.099,1.824),(s*.105,1.819),(s*.115,1.811)],crease,.0011,.0008)
cut([(-.047,1.968),(-.037,1.97),(-.031,1.967),(-.023,1.968)],crease,.0012)
cut([(.073,1.954),(.065,1.951),(.062,1.945),(.053,1.947)],crease,.0011)
# A dented diadem, cobra hood, garnet and bound beard.
p.lathe([(1.875,.128,.156,-.003),(1.88,.132,.158,-.003),(1.893,.133,.159,-.003),
        (1.899,.129,.157,-.003)],lambda i,j:(gilt,(blue if j%2 else teal) if j not in [3,21] else bronze,pale)[i],32)
p.gem(0,1.887,.16,.022,.022,carn)
p.tube([(0,1.901,.154),(0,1.921,.16),(0,1.948,.148),(0,1.961,.161),(0,1.957,.174)],
       [.007,.01,.011,.01,.005],gilt,7)
for s in (-1,1):
    p.plaque([(s*.004,1.907,.155),(s*.019,1.938,.15),(s*.015,1.952,.15),(s*.004,1.95,.153)],gilt)
    p.oval((s*.007,1.956,.168),(.003,.003,.004),carn,5,3)
p.lathe([(1.54,.013,.012,.201),(1.551,.02,.016,.198),(1.563,.021,.016,.192),
        (1.65,.026,.018,.151),(1.677,.031,.019,.14)],lambda i,j:(gilt,gilt,ink,kohl)[i],10)
for i in range(4):
    p.band(1.566+.022*i,.022+.0018*i,.018+.001*i,.191-.01*i,0,.007,blue if i%2 else gilt,8)

# Each limb has its own rigid fragment. The forearm axis still runs through
# the curled fingers, so the throw and drink use the same grip as the bottle.
for s,suffix in [(1,'R'),(-1,'L')]:
    x=.26*s
    p=bone('Arm'+suffix,(s*.223,1.501,0),1)
    p.lathe([(1.13,.037,.038,0,x),(1.165,.053,.052,-.004,x),
        (1.215,.048,.052,0,x),(1.286,.056,.069,.004,x),
        (1.357,.052,.063,.002,x),(1.42,.063,.068,0,x),
        (1.495,.073,.082,-.004,s*.242),(1.541,.062,.068,-.009,s*.231),
        (1.572,.043,.051,-.008,s*.215),(1.584,.019,.026,-.008,s*.208)],skin,12)
    for i,c in enumerate([gilt,patina if s<0 else blue,gilt]):
        p.band(1.346+.019*i,.064,.074,.004,x,.023,c,10)
    for i in range(3 if s<0 else 2):
        strip(p,x,1.245+.034*i,.005,.058+i*.002,.066+i*.003,.043,s*.018,
              (linen,fray,wrap)[i],10)
    if s>0:strip(p,s*.252,1.449,0,.072,.079,.045,-.019,pleat,10,.009)
    p=bone('Wrist'+suffix,(x,1.167,0),len(bones)-1)
    p.lathe([(.851,.036,.035,.005,x),(.933,.039,.044,.006,x),
             (1.025,.045,.053,.004,x),(1.088,.055,.062,.003,x),
             (1.128,.057,.056,0,x),(1.19,.045,.043,0,x),(1.206,.026,.031,0,x)],skin,12)
    p.lathe([(.87,.043,.043,.006,x),(.882,.047,.047,.006,x),
             (.899,.048,.049,.006,x),(.909,.046,.052,.006,x),
             (.98,.052,.057,.004,x),(.996,.055,.059,.004,x),(1.007,.05,.056,.004,x)],
            lambda i,j:(bronze,blue,gilt,teal if j%2 else ink,pale,bronze)[i],12)
    for i in range(3):
        strip(p,x,1.03+.036*i,.004,.05+i*.005,.056+i*.006,.046,s*(.015 if i!=1 else -.014),
              (linen,pleat,wrap)[i],10)
    if s<0:
        shard(p,x-.037,1.034,.051,.016,.078,.027,linen)
        shard(p,x-.046,1.021,.047,.008,.096,.024,pleat)
    p.oval((x+s*.021,.819,.003),(.04,.066,.046),skin,8,5)
    for i in range(4):
        y=.865-i*.026;d=1-.09*abs(i-1)
        if s>0:
            pts=[(x+.035,y,.028),(x+.021,y-.012,.045),(x-.011,y-.014,.053),
                (x-.036,y-.008,.039),(x-.043,y,.014)]
        else:
            # Open, crooked fingers reaching for support.
            f=.011*abs(i-1);y=.84
            z=.041-.025*i
            pts=[(x-.019,y,z),(x-.015,.796,z),(x-.005,.759+f,z+.004),
                 (x+.017,.735+f,z+.008),(x+.034,.746+f,z+.013)]
        p.tube(pts,[.014*d,.013*d,.011*d,.012*d,.008*d],warm,5)
    p.tube([(x+s*.009,.854,-.026),(x-s*.021,.847,-.037),
            (x-s*.039,.827,-.017),(x-s*.046,.814,.007)],[.018,.016,.014,.011],skin,6)
for s,suffix in [(1,'R'),(-1,'L')]:
    x=.104*s
    p=bone('Thigh'+suffix,(x,.953,0),0)
    p.lathe([(.453,.045,.046,.021,x),(.484,.056,.062,.023,x),
        (.575,.06,.063,.014,x),(.724,.078,.09,.006,x),
        (.843,.088,.093,.004,x),(.94,.076,.082,0,x)],skin,12)
    for i in range(3):
        strip(p,x,.57+i*.041,.014,.066+i*.004,.072+i*.006,.054,s*.018,
              (pleat,wrap,linen)[i],10,.008)
    p=bone('Calf'+suffix,(x,.496,.026),len(bones)-1)
    p.lathe([(.079,.035,.042,0,x),(.149,.036,.041,-.004,x),
             (.232,.041,.049,-.014,x),(.326,.057,.068,-.017,x),
             (.379,.054,.06,-.008,x),(.445,.047,.05,.012,x),
             (.499,.057,.063,.028,x),(.537,.045,.047,.027,x)],skin,12)
    for y,r,c in [(.144,.043,gilt),(.163,.045,blue),(.181,.046,gilt)]:
        p.band(y,r,r+.006,-.007,x,.021,c,10)
    for i in range(4 if s>0 else 2):
        strip(p,x,.227+.039*i,-.014,.045+i*.006,.054+i*.007,.05,
              s*(.019 if i!=2 else -.021),(linen,fray,wrap,linen)[i],10,.007)
    if s<0:strip(p,x,.404,.001,.058,.066,.048,.017,pleat,10)
    p=bone('Sandal'+suffix,(x,.108,0),len(bones)-1)
    p.lathe([(.004,.068,.17,.071,x),(.02,.072,.174,.071,x),
             (.033,.071,.171,.071,x),(.04,.062,.157,.07,x)],lambda i,j:(sandal,bronze,sandal)[i],14)
    p.oval((x,.071,.039),(.059,.051,.13),skin,9,5)
    for i in range(5):
        p.oval((x+s*(i*.022-.042),.055,.187-.009*i),(.015-.001*i,.016,.041),warm,5,3)
    for j in [-1,1]:
        p.tube([(x+j*.062,.036,.172),(x+j*.052,.085,.155),
                 (x,.113,.098),(x-j*.048,.109,.021),(x-j*.061,.04,-.007)],.011,sandal,5)
    p.oval((x,.115,.096),(.019,.011,.021),gilt,6,3)

# Keep the familiar projectile and its readable green and gold silhouette.
gilt=dye('Bottle gilding','FFCC62',.83,1,.81)
bottle=Part('Vintage',(0,0,0))
p=bottle
p.lathe([(-.148,.067,.067),(-.141,.083,.083),(-.127,.089,.089),(-.102,.087,.087),
         (.016,.09,.09),(.053,.086,.086),(.081,.071,.071),(.108,.039,.039),
         (.124,.031,.031),(.203,.029,.029),(.21,.038,.038),(.233,.037,.037),(.238,.031,.031)],
        lambda i,j:(deep,glass,gilt,glass if j%5 else deep,deep,glass,glass,deep,glass,gilt,deep,glint)[i],16)
p.band(.245,.029,.029,0,0,.03,cork,12)
p.band(.254,.033,.033,0,0,.022,wax,12)
p.band(.085,.071,.071,0,0,.012,gilt,16)
p.band(-.08,.091,.091,0,0,.013,gilt,16)
for s in [-1,1]:
    p.oval((0,-.026,.089*s),(.047,.048,.007),gilt,10,4)
    p.oval((0,-.025,.095*s),(.034,.036,.006),wax,9,4)
    p.oval((0,-.022,.10*s),(.016,.021,.004),gilt,7,4)
    p.tube([(s*.061,-.072,s*.067),(s*.063,.024,s*.066),(s*.059,.054,s*.065),
            (s*.046,.083,s*.054)],[.001,.005,.004,.001],glint,4)
# Two raised wires catch the torch at the edge of the shoulder and heel.
p.band(.116,.034,.034,0,0,.007,gilt,22)
p.band(-.118,.09,.09,0,0,.009,deep,26)
# The family seal is an embossed sun with two curved papyrus stems.
for side in [-1,1]:
    for s in [-1,1]:
        p.tube([(s*.005,-.048,.101*side),(s*.021,-.039,.1*side),
            (s*.026,-.027,.1*side),(s*.025,-.016,.101*side)],[.001,.0024,.002,.0006],gilt)
# Save one rest-pose arrangement with clickable pivots and material previews.
objects=bones+[bottle]
total=[0,0]
for part in objects:
    n,t=part.finish(bones[part.parent] if part.parent>=0 else None)
    total[0]+=n;total[1]+=t
    print(part.name,n,t)
print('Total vertices, triangles:',*total)
assert total[0]<270000
print('Body triangles:',total[1]-t)
assert total[1]-t<145000 and t<13000
with (dst/'Mikhail.p3dking').open('wb') as f:
    f.write(b'P3K1'+bytes([len(bones),len(palette)]))
    for mat,rgb,gloss,layer,metal in palette:
        f.write(mat.name.encode('ascii')+b'\x00'+rgb+bytes([gloss,layer,metal]))
    for part in objects:f.write(part.data)
bottle.obj.location=blend((.65,1.061,.04))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(src/'Mikhail.blend'),compress=True)
