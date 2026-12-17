"""Build only the black scorpion. Run with Blender -b --factory-startup --python ArtSource/build_scorpion.py."""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import COLOURS, export, finish, material, select_only, sphere

# Blender -Y points toward the player. The animator uses the origins at the
# coxae, shoulder joints, movable fingers and base of the metasoma.
SHELL, HORN, FLEX, PALM = "chitin", "chitin_glass", "chitin_hinge", "chitin_grain"
COLOURS.update({SHELL: (.024, .026, .031), HORN: (.012, .008, .007),
                FLEX: (.045, .022, .014), PALM: (.027, .031, .036)})
X = Vector((1, 0, 0))
Z = Vector((0, 0, 1))


def grow_cuticle():
    """One seamless 21 cm patch for HDRP. The normal, gloss, occlusion and
    pigment all come from the same raised granules and recessed sensory pits."""
    import numpy as np
    size = 512
    rng = np.random.default_rng(2361)

    def field(spacing):
        # Band-limited periodic noise, also seamless at lower mip levels.
        f = np.fft.fftfreq(size)
        spectrum = np.fft.fft2(rng.normal(size=(size,size)))
        smooth = np.fft.ifft2(spectrum * np.exp(-((f[:,None]**2 + f**2)*spacing**2))).real
        return smooth / smooth.std()

    grain, mottling, clouds = field(2), field(14), field(51)
    height = grain * .042 + field(5)*.11 + mottling*.13 + clouds*.24
    pits = np.zeros_like(height)
    edges = np.zeros_like(height)
    for pitch,radius in ((32,12),(16,5),(8,2.4)):
        for y in range(0,size,pitch):
            for x in range(0,size,pitch):
                if rng.random() < .19:
                    continue
                cx,cy = (x,y) + rng.uniform(-.42,.42,2)*pitch
                r = rng.uniform(.54,1.3)*radius
                ix = np.arange(int(cx-r*1.5),int(cx+r*1.5)+1)[None,:]
                iy = np.arange(int(cy-r*1.5),int(cy+r*1.5)+1)[:,None]
                d = np.hypot(ix-cx, (iy-cy)*rng.uniform(.84,1.24))/r
                loc = (iy%size,ix%size)
                bump = np.maximum(0,1-d*d)**2
                ring = np.exp(-((d-.80)*6)**2)
                if rng.random()<.32:
                    height[loc] += r * (.094*ring - .255*bump)
                    pits[loc] += bump
                else:
                    height[loc] += r * (.37*bump - .054*ring)
                    edges[loc] += bump
                    pits[loc] += ring*.29
    # Fine scratches cross the granules, with a pale edge on one side.
    scratches = np.zeros_like(height)
    for _ in range(72):
        x,y = rng.integers(0,size,2)
        n = rng.integers(12,79)
        slope = rng.normal(0,.54)
        t = np.arange(n)
        loc = ((y+t)%size,(x+np.rint(t*slope+t*t*.001).astype(int))%size)
        scratches[loc] += np.sin(t*np.pi/n)
    height -= .37*scratches
    dx = (np.roll(height,1,axis=1)-np.roll(height,-1,axis=1))*.5
    dy = (np.roll(height,1,axis=0)-np.roll(height,-1,axis=0))*.5
    nz = 1/np.sqrt(dx*dx+dy*dy+1)
    light = .164+.014*clouds+.013*mottling+.009*grain+.025*edges-.074*pits+.079*scratches
    brown = np.maximum(0,clouds*.8+mottling*.46-.41)
    gloss = .59+.072*clouds-.073*mottling-.039*grain+.21*edges-.40*pits-.33*scratches
    one = np.ones_like(light)
    channels = {
        "diff": (light*.93+brown*.035, light, light*1.12-brown*.022, one),
        "nor": (dx*nz*.5+.5, dy*nz*.5+.5, nz*.5+.5, one),
        "mask": (.045*one,one-.47*pits,.5*one,gloss)
    }
    folder = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                          "Assets","Resources","Textures")
    for suffix, data in channels.items():
        # Supply encoded channel values directly, including tangent normals.
        image = bpy.data.images.new("Chitin_"+suffix,size,size,alpha=True,is_data=True)
        image.alpha_mode = 'CHANNEL_PACKED'
        image.pixels.foreach_set(np.clip(np.stack(data,axis=-1),0,1).astype(np.float32).ravel())
        image.filepath_raw = os.path.join(folder,"chitin_"+suffix+".png")
        image.file_format = 'PNG'
        image.save()
        bpy.data.images.remove(image)


def join(name, objects, pivot=(0,0,0)):
    # Keep the physical-density UVs from the sweeps, even on small spurs.
    select_only(objects)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bpy.context.scene.cursor.location = pivot
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return obj


def loft(name, mat, rows, count=16, axis=X, relief=None):
    """Smooth closed sweeps through (centre, half width, half depth) stations.
    Transport the cross-section so that the sting never twists across a bend."""
    centres = [Vector(p) for p, w, h in rows]
    verts, faces = [], []
    for i, (p, w, h) in enumerate(rows):
        direction = (centres[min(i+1, len(rows)-1)] - centres[max(0, i-1)]).normalized()
        axis = (axis - direction * axis.dot(direction)).normalized()
        normal = direction.cross(axis)
        for j in range(count):
            a = j * math.tau / count
            x, y = math.cos(a), math.sin(a)
            factor = relief(i, a) if relief else 1
            verts.append(centres[i] + (axis * (w*x) + normal * (h*y)) * factor)
            if i:
                n = (i-1)*count
                j1 = (j+1) % count
                faces.append((n+j, n+j1, n+j1+count, n+j+count))
    faces.append(tuple(reversed(range(count))))
    faces.append(tuple(range(len(verts)-count, len(verts))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    # Unroll the curved cuticle along its arc. Close the U seam on an integer
    # repeat. Taper the ends with the limb instead of pinching the full plate.
    uv = mesh.uv_layers.new(name="UVMap")
    repeats = max(1,round(math.pi*max(w+h for p,w,h in rows)/.21))
    lengths = [0.]
    for k in range(1,len(rows)):
        lengths.append(lengths[-1]+(centres[k]-centres[k-1]).length/.21)
    for face in mesh.polygons:
        if len(face.vertices)==4:
            i,j = divmod(face.index,count)
            for loop,di,dj in zip(face.loop_indices,(0,0,1,1),(0,1,1,0)):
                uv.data[loop].uv = ((j+dj)*repeats/count,lengths[i+di])
        else:
            for k,loop in enumerate(face.loop_indices):
                a = math.tau*k/count
                uv.data[loop].uv = (.5+.27*math.cos(a),.5+.27*math.sin(a))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, mat)


def limb(a, b, r, mat=SHELL, depth=.94, count=12, carina=0):
    p, q = Vector(a), Vector(b)
    axis = Z if abs((q-p).normalized().z) < .92 else X
    profile = [(-.055, .48), (.03, .80), (.19, 1), (.57, .98), (.83, .86), (1, .62), (1.04, .42)]
    return loft("Sclerite", mat, [(p.lerp(q, t), r*u, r*u*depth) for t, u in profile],
                count, axis, lambda i, a: 1+carina*math.cos(5*a))


def joint(p, r, mat=SHELL):
    return sphere("Hinge", mat, p, (r, r, r*.96), 12, 6)


def body():
    parts = [loft("Carapace", SHELL, [((0, y, z), w, h) for y,z,w,h in [
        (-.464,.193,.044,.024),(-.449,.210,.116,.052),(-.404,.221,.156,.079),
        (-.333,.225,.184,.095),(-.273,.229,.194,.102),(-.222,.228,.192,.096),
        (-.197,.227,.189,.089),(-.178,.213,.163,.077)]], 32,
        relief=lambda i,a: 1 + .028*math.cos(6*a) - .050*math.cos(a*2)**42),
        sphere("Sternum", FLEX, (0,.039,.204),(.171,.423,.082), 24, 12)]
    # Broad articulated tergites with a rolled posterior edge and a narrow,
    # recessed overlap. Dark joins come from the geometry itself.
    for k, w in enumerate([.194,.204,.207,.204,.190,.166,.137]):
        y = -.209 + k*.089
        z = .232 + .018*math.sin(k*.47) + .016*(k/6)**4
        rows = [((0,y+d,z+v), w*width, height) for d,width,height,v in [
            (-.018,.88,.077,-.002),(.005,.97,.094,.002),(.041,1,.099,.004),
            (.074,1,.101,.003),(.084,1.007,.102,.002),(.091,.985,.099,0),
            (.095,.95,.082,-.002),(.099,.86,.076,-.003)]]
        parts.append(loft("Tergite", SHELL, rows, 36,
                          relief=lambda i,a: 1+.018*math.cos(8*a)+.012*math.cos(14*a)))
    for s in (-1, 1):
        # A low ocular tubercle and paired, polished lateral eyes.
        parts += [joint((s*.027,-.353,.315),.022),joint((s*.024,-.363,.329),.013,HORN)]
        for i in range(3):
            parts.append(joint((s*(.102+i*.014),-.432+.008*i,.249+.003*i),.009,HORN))
        parts.append(limb((s*.044,-.416,.191),(s*.041,-.490,.190),.036))
        parts.append(loft("Mandible", HORN, [((s*x,y,z),r,r*.9) for x,y,z,r in [
            (.052,-.470,.203,.021),(.047,-.505,.188,.017),
            (.028,-.520,.175,.010),(.012,-.521,.155,.001)]],12))
    return join("Body", parts)


def claw(s, name):
    def p(x,y,z):
        return Vector((s*x,y,z))
    shoulder, elbow, wrist = p(.132,-.355,.209),p(.312,-.407,.303),p(.404,-.583,.200)
    parts = [joint(shoulder,.055), limb(shoulder,elbow,.058,depth=.89,count=18,carina=.05),
             joint(elbow,.047), limb(elbow,wrist,.060,count=18,carina=.045),joint(wrist,.053)]
    # A heavy, asymmetric palm. A dense pebbled upper surface and two flanking
    # keels catch small glints while the undersides stay smooth.
    rng = random.Random(591+s)
    rows = []
    for i in range(41):
        t = i/40
        radius = (.28 + .72*math.sin(t*math.pi)**.56) * (1+.15*t)
        rows.append((p(.404-.084*t,-.553-.337*t,.201-.055*t+.02*math.sin(math.pi*t)),
                     .135*radius,.099*radius))
    def grain(i,a):
        rough = rng.uniform(-.036,.041) * (.3+.7*max(0,math.sin(a))) * math.sin(math.pi*i/40)
        return 1+rough+.025*math.cos(a*6)+.020*math.cos(a*10)
    parts.append(loft("Granulated manus",PALM,rows,64,X,grain))
    # Dactyl and fixed finger curve toward one another, with a row of
    # interdigital teeth. Their tips remain open until the wind-up.
    fixed = [(p(x,y,z),r,r*.85) for x,y,z,r in [
        (.401,-.78,.144,.062),(.389,-.845,.123,.058),(.378,-.901,.101,.044),
        (.351,-.963,.081,.032),(.313,-1.014,.067,.023),(.272,-1.046,.062,.013),
        (.241,-1.051,.067,.006),(.231,-1.047,.073,.0007)]]
    moving = [(p(x,y,z),r,r*.94) for x,y,z,r in [
        (.254,-.762,.17,.049),(.230,-.827,.163,.041),(.205,-.885,.156,.032),
        (.184,-.936,.139,.023),(.170,-.979,.119,.014),(.164,-.999,.103,.007),
        (.169,-1.011,.092,.0006)]]
    parts.append(loft("Fixed",HORN,fixed,18,Z))
    thumb = [loft("Dactyl",HORN,moving,16,Z),joint(moving[0][0],.053)]
    for finger, path, sign in ((parts,fixed,-1),(thumb,moving,1)):
        for j in range(1,5):
            here = path[j][0]
            r = path[j][1]*.74
            off = p(sign,-.30,.17*sign)
            finger.append(loft("Tooth",HORN,[(here+off*r,.011,.011),
                                (here+off*(r+.019),.001,.001)],7,Z))
    return [join("Claw"+name,parts,shoulder),join("Thumb"+name,thumb,moving[0][0])]

def tail():
    # Five fluted segments arch back up, then return over the abdomen.
    path = [Vector((0,y,z)) for y,z in [
        (.371,.253),(.565,.356),(.645,.545),(.605,.743),(.438,.863),(.228,.858)]]
    parts = []
    for i, radius in enumerate((.093,.086,.080,.074,.069)):
        a, b = path[i:i+2]
        parts += [joint(a,radius*.82),
                  limb(a,b,radius,depth=.92,count=22,carina=.048)]
    parts.append(loft("Telson",SHELL,[((0,y,z),w,h) for y,z,w,h in [
        (.264,.859,.047,.039),(.205,.850,.066,.061),(.153,.827,.077,.076),
        (.126,.785,.063,.061),(.115,.749,.046,.046),(.111,.724,.034,.035)]],22))
    parts.append(loft("Aculeus",HORN,[((0,y,z),r,r) for y,z,r in [
        (.112,.748,.036),(.112,.722,.034),(.106,.687,.026),(.090,.650,.019),
        (.061,.616,.012),(.023,.591,.007),(-.017,.576,.003),(-.036,.574,.0005)]],16))
    return join("Tail",parts,path[0])


def leg(s,i):
    y = (-.30,-.185,-.072,.04)[i]
    reach = (-.192,-.048,.142,.359)[i]
    hip = Vector((s*.135,y,.195))
    knee = Vector((s*(.30+.026*i), y+reach*.41,.312+.018*i))
    elbow = Vector((s*(.435+.028*i),y+reach*.72,.20+.014*i))
    ankle = Vector((s*(.503+.036*i),y+reach,.046))
    toe = Vector((s*(.579+.032*i),y+reach*1.14,.012))
    parts = [limb(hip,knee,.032,depth=.85), limb(knee,elbow,.035,depth=.82),
             limb(elbow,ankle,.022), limb(ankle,toe,.013),
             joint(knee,.028), joint(elbow,.023), joint(ankle,.014)]
    for sign in (-1,1):
        parts.append(loft("Tarsus",HORN,[(toe+Vector((s*dx,sign*dy,z)),r,r) for dx,dy,z,r in [
            (-.012,.001,0,.009),(.009,.007,.003,.007),(.023,.011,-.004,.004),(.029,.011,-.011,.0008)]],8,Z))
    return join("Leg%d" % (i if s<0 else i+4),parts,hip)


def build_scorpion():
    grow_cuticle()
    for slot, roughness in ((SHELL,.28), (HORN,.20), (FLEX,.51), (PALM,.35)):
        m = material(slot)
        if not m.use_nodes:
            m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (*COLOURS[slot], 1)
        bsdf.inputs["Roughness"].default_value = roughness
    objects = [body(),tail()]
    for s,name in ((-1,"L"),(1,"R")):
        objects.extend(claw(s,name))
        objects.extend(leg(s,i) for i in range(4))
    assert len({o.name for o in objects}) == 14
    triangles = sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in objects)
    print("Scorpion:",triangles,"triangles")
    export("enemy_scorpion",objects)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_scorpion()
