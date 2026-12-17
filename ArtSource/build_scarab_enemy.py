"""Emerald and jewel beetles for roaming enemies. The gold puzzle relic is separate.

Run from Game3D with blender -b --factory-startup --python ArtSource/build_scarab_enemy.py
The six legs pivot at their coxae. Wings are exported tucked under the elytra.
Unity uses the jewel variant’s dorsal UVs to colour its iridescent shell.
"""

import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import COLOURS, cylinder, export, finish, join, material, sphere

SHELL, DARK = "scarab_green", "scarab_jet"
BLUE, COPPER = "scarab_azure", "scarab_copper"
JEWEL = "scarab_jewel"


def prepare_materials():
    # Unity's Art.Named replaces these slots. Keep the same appearance when
    # opening the FBX by itself in Blender.
    for slot, rgb, metal, smooth in [
        (SHELL, (.11, .52, .12), .49, .64), (DARK, (.064, .06, .073), .15, .56),
        (JEWEL, (.14, .42, .22), .62, .72), (BLUE, (.13, .20, .36), .38, .68), (COPPER, (.47, .20, .115), .33, .6)
    ]:
        colour = tuple(((v + .055) / 1.055) ** 2.4 for v in rgb)
        COLOURS[slot] = colour
        mat = material(slot)
        mat.use_nodes = True
        shader = mat.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = (*colour, 1)
        shader.inputs["Metallic"].default_value = metal
        shader.inputs["Roughness"].default_value = 1 - smooth


def strip(name, slot, rows, closed=True):
    """Join longitudinal profiles. Closed lofts are capped at both ends."""
    width = len(rows[0])
    faces = []
    for i in range(len(rows)-1):
        for j in range(width if closed else width-1):
            a, b = i*width+j, i*width+(j+1) % width
            faces.append((a,b,b+width,a+width))
    if closed:
        faces += [tuple(reversed(range(width))), tuple(range((len(rows)-1)*width,len(rows)*width))]
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([p for row in rows for p in row], [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, slot)


def elytron(side):
    # The two forewings meet at a recessed black seam. Each side is a
    # quarter-ellipse with shallow longitudinal striae above and a rolled lip.
    rows = []
    for y, width, h, z, gap in [
            (-.061,.086,.056,.109,.021), (-.056,.105,.070,.108,.018),
            (-.043,.112,.077,.108,.014), (-.025,.116,.081,.107,.009),
            (0,.118,.085,.106,.002), (.039,.117,.087,.105,.0015),
            (.078,.114,.085,.103,.0014), (.105,.109,.082,.100,.0014),
            (.137,.099,.074,.096,.0015), (.155,.087,.065,.092,.0016),
            (.169,.072,.053,.090,.0025), (.179,.057,.036,.087,.006),
            (.182,.039,.022,.086,.013), (.183,.028,.010,.084,.019)]:
        row = [(side*gap,y,z-.005), (side*gap,y,z+h*.915)]
        for j in range(24):
            angle = .026 + j*1.494/23
            ridge = 1 - .007*math.cos(angle*31)
            row.append((side*(gap+(width-gap)*math.sin(angle)*ridge), y, z+h*math.cos(angle)*ridge))
        row += [(side*(width-.004),y,z-.006), (side*(width+gap)*.5,y,z-.014)]
        rows.append(row)
    return strip("Elytron", SHELL, rows)


def body():
    parts = [elytron(-1),elytron(1),
             sphere("Abdomen",DARK,(0,.054,.089),(.111,.136,.060),18,8),
             sphere("Head",DARK,(0,-.162,.106),(.054,.048,.031),14,7),
             sphere("Brow",SHELL,(0,-.172,.123),(.043,.031,.015),12,5)]
    # A flared pronotum and a small triangular scutellum at its base.
    rows = []
    for y,w,z,h in [(-.168,.028,.112,.019),(-.158,.056,.108,.035),
                    (-.134,.078,.107,.051),(-.108,.095,.107,.062),
                    (-.082,.102,.105,.070),(-.069,.103,.105,.071),
                    (-.063,.098,.105,.067),(-.061,.091,.105,.050)]:
        rows.append([(w*math.cos(t*math.tau/20),y,z+h*math.sin(t*math.tau/20)) for t in range(20)])
    parts.append(strip("Pronotum",SHELL,rows))
    parts.append(strip("Scutellum",SHELL,[[(w*math.cos(t*math.tau/10),y,z+.009*math.sin(t*math.tau/10))
                                          for t in range(10)] for y,w,z in [
                                          (-.063,.021,.166),(-.053,.022,.175),(-.016,.006,.181),(-.008,.001,.178)]]))
    parts.append(cylinder("Suture",DARK,(0,-.012,.188),(0,.091,.187),.0024,.0021,6))
    parts.append(cylinder("Suture",DARK,(0,.09,.187),(0,.14,.168),.0021,.001,6))
    for s in (-1,1):
        parts.append(sphere("Eye",DARK,(.048*s,-.175,.117),(.012,.015,.012),8,5))
        parts.append(cylinder("Scape",DARK,(.035*s,-.184,.108),(.073*s,-.19,.119),.004,.003,6))
        parts.append(cylinder("Club",DARK,(.072*s,-.19,.119),(.072*s,-.22,.136),.003,.005,6))
        for t in range(3):
            parts.append(cylinder("Lamella",DARK,(.072*s,-.215,.134),((.078+.005*t)*s,-.228+.004*t,.139),.003,.001,5))
            parts.append(cylinder("Clypeus",DARK,(s*(.006+.012*t),-.196,.103),
                                  (s*(.005+.014*t),-.218+.004*t,.110),.009,.002,6))
    return join("Body",parts)


def jewel_body():
    """A second, broader beetle with a lobed pronotum and strongly fluted wing cases."""
    parts = [sphere("Underside",DARK,(0,.050,.092),(.115,.135,.056),18,8),
             sphere("Face",DARK,(0,-.161,.109),(.067,.053,.040),14,7),
             sphere("Frons",DARK,(0,-.165,.128),(.043,.032,.03),12,6)]
    for s in (-1,1):
        rows=[]
        for y,w,z,h in [(-.026,.117,.106,.064),(-.017,.125,.105,.078),(.013,.125,.105,.085),
                        (.046,.120,.105,.087),(.085,.110,.102,.083),(.118,.101,.097,.077),
                        (.145,.092,.092,.064),(.160,.085,.089,.054),(.174,.065,.087,.039),
                        (.182,.035,.084,.018),(.184,.009,.083,.006)]:
            row=[(s*.001,y,z-.008),(s*.001,y,z+h*.95)]
            for i in range(33):
                t=i/32
                a=.024+1.506*t
                # A thin dark groove separates each pair of broad polished ribs.
                ripple=1-.053*(max(0,math.cos(t*math.tau*8))**2)
                row.append((s*(.001+w*math.sin(a)*ripple),y,z+h*math.cos(a)*ripple))
            row.append((s*w*.95,y,z-.008))
            rows.append(row)
        parts.append(strip("Grooved elytron", JEWEL,rows))
        parts.append(sphere("Eye",DARK,(.059*s,-.177,.109),(.013,.015,.012),8,4))
        parts.append(cylinder("Scape",DARK,(.048*s,-.170,.117),(.083*s,-.175,.128),.006,.004,6))
        parts.append(sphere("Club",DARK,(.085*s,-.181,.127),(.008,.012,.008),8,4))
        for i in range(3):
            parts.append(cylinder("Ridge",DARK,(s*(.004+.010*i),-.203,.127),
                                  (s*(.006+.019*i),-.172,.156-.004*i),.005,.003,6))
        parts.append(cylinder("Clypeus",DARK,(s*.039,-.205,.105),(s*.054,-.221,.114),.008,.0005,6))
    rows=[]
    for y,w,z,h,lobe in [(-.154,.047,.117,.025,0),(-.14,.086,.112,.05,0),
                         (-.114,.115,.113,.068,0),(-.079,.135,.115,.079,0),
                         (-.049,.14,.114,.084,.016),(-.031,.136,.113,.085,.035),
                         (-.023,.129,.113,.081,.041),(-.019,.123,.112,.067,.042)]:
        row=[]
        for i in range(36):
            t=math.tau*i/36
            x=math.cos(t)
            ridge=.008*math.cos(t*14)+.021*math.cos(t*8)
            row.append((w*x*(1+ridge),y+lobe*(1-abs(x))**1.9,z+h*math.sin(t)*(1+ridge)))
        rows.append(row)
    parts.append(strip("Shield",JEWEL,rows))
    parts.append(cylinder("Suture",DARK,(0,.018,.187),(0,.091,.182),.0025,.002,6))
    parts.append(cylinder("Suture",DARK,(0,.091,.182),(0,.153,.146),.002,.0015,6))
    obj=join("Body",parts)
    # A continuous dorsal projection keeps the rainbow centred across the
    # two shells. Assign UV0 after join(), which normally smart-projects UVs.
    mesh=obj.data
    uv=mesh.uv_layers[0].data
    coords=[v.co for v in mesh.vertices]
    lo=[min(p[i] for p in coords) for i in range(2)]
    size=[max(p[i] for p in coords)-lo[i] for i in range(2)]
    for loop in mesh.loops:
        p=coords[loop.vertex_index]
        uv[loop.index].uv=tuple((p[i]-lo[i])/size[i] for i in range(2))
    return obj


def leg(s,k,jewel):
    # A broad, serrated digging tibia on the forelegs. Slender tarsi and
    # opposed hooks make contact with the floor on all three pairs.
    def p(x,y,z):
        return Vector((s*x,y,z))
    hip = p(.062,(-.103,-.036,.042)[k],.087)
    knee = p((.116,.143,.134)[k],(-.136,.004,.105)[k],(.104,.102,.089)[k])
    ankle = p((.143,.191,.157)[k],(-.207,.072,.179)[k],.038)
    foot = p((.134,.202,.142)[k],(-.279,.104,.239)[k],.006)
    parts=[cylinder("Femur",DARK,hip,knee,.016,.012,8),
           sphere("Joint",DARK,knee,(.014,.014,.014),8,4)]
    tangent = (ankle-knee).normalized()
    across = tangent.cross(Vector((0,0,1))).normalized()
    if across.x*s < 0:
        across.negate()
    up = tangent.cross(across)
    broad = (.021,.011,.011)[k]
    rows=[]
    for t,r in ((0,.5),(.31,.77),(.84,1),(1,.48)):
        rows.append([knee.lerp(ankle,t) + across*(broad*r*math.cos(a*math.tau/8))
                     + up*(.009*r*math.sin(a*math.tau/8)) for a in range(8)])
    parts.append(strip("Tibia",DARK,rows))
    for t in ((.27,.50,.74,.93) if k==0 else (.71,.92)):
        root=knee.lerp(ankle,t)+across*broad*.51
        parts.append(cylinder("Spur",DARK,root,root+across*broad*1.08+tangent*.009,broad*.34,.0004,5))
    if jewel and k:
        for j in range(6):
            p0=knee.lerp(ankle,.2+.115*j)
            parts.append(cylinder("Seta",DARK,p0+across*.006,p0+across*.018+tangent*.015,.0019,.0001,4))
    middle=ankle.lerp(foot,.49)+p(.003,0,-.009)
    parts.extend([cylinder("Tarsus",DARK,ankle,middle,.006,.004,6),
                  cylinder("Tarsus",DARK,middle,foot,.005,.003,6)])
    for v in (-1,1):
        parts.append(cylinder("Hook",DARK,foot,foot+p(.006*v,-.009 if not k else .008,-.005),.003,.0005,5))
    return join("Leg%d" % (k if s<0 else 3+k),parts,hip)


def wing(s):
    # Corrugated, two-sided hindwing. The membrane changes from indigo at
    # the leading edge to copper at the trailing fan. Veins fan from the hinge.
    hinge=Vector((.088*s,-.047,.111))
    def point(t,f):
        width=(.006+.091*math.sin(t*math.pi)**.59)
        x=.002+.082*t**3 + width*f
        y=t*.187 + .022*math.sin(t*math.pi)*f
        z=.002+.005*math.sin(f*math.pi)+.0017*math.cos(f*math.pi*6)*math.sin(t*math.pi)
        return hinge+Vector((-s*x,y,z))
    parts=[]
    for lo,hi,n,slot in ((0,.66,7,BLUE),(.66,1,4,COPPER)):
        rows=[]
        for j in range(12):
            t=j/11
            crest=[point(t,lo+(hi-lo)*k/n) for k in range(n+1)]
            rows.append(crest+[v-Vector((0,0,.0009)) for v in reversed(crest)])
        parts.append(strip("Membrane",slot,rows))
    for f in (0,.18,.38,.66,.86,1):
        path=[point(k/8,f) for k in range(9)]
        for i,(a,b) in enumerate(zip(path,path[1:])):
            r=(.0018 if f==0 else .00125)*(1-.053*i)
            parts.append(cylinder("Vein",DARK,a,b,r,r*.96,4))
    return join("WingL" if s<0 else "WingR",parts,hinge)


def export_beetle(name,jewel):
    objects=[jewel_body() if jewel else body()]
    for s in (-1,1):
        objects.append(wing(s))
        objects.extend(leg(s,i,jewel) for i in range(3))
    count=sum(sum(len(p.vertices)-2 for p in obj.data.polygons) for obj in objects)
    print(name,count,"triangles",sum(len(o.data.materials) for o in objects),"material slots")
    export(name,objects)


def build_enemy_scarab():
    prepare_materials()
    export_beetle("enemy_scarab",False)
    export_beetle("enemy_scarab_jewel",True)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_enemy_scarab()
