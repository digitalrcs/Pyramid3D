"""Shared lofting and carving tools for the movable furnishings. Blender uses metres, front = -Y."""
import math
from math import sin, cos, pi, tau, radians
from contextlib import contextmanager

import bmesh
import bpy
from mathutils import Matrix, Vector
import build_models as bm

# Diffuse swatches for Blender. Art.Named supplies tiled materials in the player.
SWATCHES = {
    "gilt": (.92, .47, .072), "electrum": (1, .76, .32), "faience": (.008,.37,.435),
    "turquoise": (.045,.57,.49), "garnet": (.55,.027,.006), "carnelian": (.72,.073,.018),
    "patinated_bronze": (.031,.071,.061), "ebony": (.016,.012,.014), "kohl": (.007,.01,.017),
    "honey_calcite": (.83,.665,.431), "glaze_blue": (.009,.047,.19), "w_walnut": (.213,.079,.034),
    "w_leather": (.205,.082,.038), "hide": (.095,.035,.012), "jasper_red": (.315,.039,.008),
    "royal_basalt": (.063,.072,.09), "papyrus_green": (.039,.189,.037),
    "leaf_light": (.153,.322,.037), "fresh_reed": (.278,.413,.069),
    "leaf_dark": (.016,.105,.034), "bread": (.53,.206,.051), "bread_cut": (.903,.556,.215),
    "grape": (.073,.014,.051), "pomegranate": (.42,.024,.016), "dates": (.146,.041,.016),
    "porphyry": (.302,.089,.042), "clay_ochre": (.478,.157,.048),
    "worn_lime": (.56,.419,.269), "fresh_lime": (.7,.585,.413), "flax": (.653,.502,.305),
    "sunstone": (.82,.061,.007), "old_gilt": (.58,.255,.037), "teal_glow": (.008,.65,.72),
}
bm.COLOURS.update(SWATCHES)
PARTS = []
GOLD, PALE, RED, BLUE, INK, GREEN = "gilt", "electrum", "garnet", "glaze_blue", "kohl", "turquoise"
STONE, EBONY, BRONZE, IVORY = "royal_basalt", "ebony", "patinated_bronze", "honey_calcite"
X, Y, Z = (1,0,0), (0,1,0), (0,0,1)


def reset():
    PARTS.clear()


def keep(obj):
    PARTS.append(obj)
    return obj


def box(mat, loc, dims, bevel=0):
    return keep(bm.box("Block", mat, loc, dims, bevel))


def bead(mat, loc, radii, n=12):
    if isinstance(radii, (int,float)):
        radii = (radii,)*3
    return keep(bm.sphere("Carving", mat, loc, radii, n, max(4,n//2)))


def rod(mat, start, end, r, tip=None, n=12):
    return keep(bm.cylinder("Rim", mat, start, end, r, tip, n))


def ring(mat, center, r, wire, rx=0, n=24, scale=(1,1,1)):
    return keep(bm.torus("Band", mat, center, r, wire, (math.degrees(rx),0,0), scale, n))


@contextmanager
def place(offset=(0,0,0), scale=1., yaw=0., pitch=0., roll=0.):
    """Transform just this assembly, with scale about its temporary origin."""
    i = len(PARTS)
    yield
    if isinstance(scale,(float,int)):
        scale = (scale,)*3
    t = (Matrix.Translation(offset) @ Matrix.Rotation(yaw,4,"Z") @ Matrix.Rotation(roll,4,"Y")
         @ Matrix.Rotation(pitch,4,"X") @ Matrix.Diagonal((*scale,1.)))
    for ob in PARTS[i:]:
        # Bake the transform into the vertices. Non-uniform scales must not shear rotated trim.
        transform = Matrix.LocRotScale(ob.location, ob.rotation_quaternion if ob.rotation_mode=="QUATERNION"
                                       else ob.rotation_euler, ob.scale)
        ob.data.transform(t @ transform)
        ob.matrix_world = Matrix.Identity(4)


def smooth(points, steps=3):
    """Cardinal interpolant for profiles, including any extra channels such as radius."""
    if steps < 2:
        return list(points)
    result = []
    for i in range(len(points)-1):
        p, a, b, q = points[max(0,i-1)], points[i], points[i+1], points[min(i+2,len(points)-1)]
        for j in range(steps):
            t = j / steps
            result.append(tuple(y + .5*t*((z-x)+t*((2*x-5*y+4*z-w)+t*(3*(y-z)+w-x)))
                                for x,y,z,w in zip(p,a,b,q)))
    return result+[points[-1]]


def mesh(mat, vertices, faces, shading=True, name="Relief"):
    geo = bmesh.new()
    pts = [geo.verts.new(p) for p in vertices]
    for face in faces:
        geo.faces.new([pts[j] for j in face])
    bmesh.ops.recalc_face_normals(geo, faces=geo.faces[:])
    return keep(bm.finish(bm.mesh_object(name, geo), mat, shading))


def section(mat, rows, shading=True, closed=False):
    """Loft any stack of equal length contours. Close the bore or cap both ends."""
    total, n = len(rows), len(rows[0])
    faces = []
    for row in range(total if closed else total-1):
        a,b = row*n, (row+1)%total*n
        faces.extend((a+j,a+(j+1)%n,b+(j+1)%n,b+j) for j in range(n))
    if not closed:
        faces += [tuple(reversed(range(n))), tuple(range((total-1)*n,total*n))]
    return mesh(mat, [v for row in rows for v in row], faces, shading)


def loft(mat, stations, n=24, steps=1, axis="Z", closed=False):
    """Each station is (x,y,z,width radius,depth radius) or the circular shorthand (z,r)."""
    rows = []
    for station in smooth(stations, steps):
        x,y,z,a,b = (0.,0.,station[0],station[1],station[1]) if len(station)==2 else station
        if min(a,b)<=0:
            raise ValueError(f"Invalid radius in {station}")
        points = [(a*cos(tau*i/n),b*sin(tau*i/n)) for i in range(n)]
        if axis=="Y":
            rows.append([(x+u,y,z+v) for u,v in points])
        elif axis=="X":
            rows.append([(x,y+u,z+v) for u,v in points])
        else:
            rows.append([(x+u,y+v,z) for u,v in points])
    return section(mat,rows,closed=closed)


def path(mat, points, radii, n=8, steps=1, squash=1., up=None):
    if isinstance(radii,(float,int)):
        radii = [radii]*len(points)
    if len(radii)!=len(points):
        raise ValueError("Provide one radius per point")
    data = smooth([(*p,r) for p,r in zip(points,radii)],steps)
    pts = [Vector(point[:3]) for point in data]
    rows = []
    for k,(p,point) in enumerate(zip(pts,data)):
        normal = (pts[min(len(pts)-1,k+1)]-pts[max(0,k-1)]).normalized()
        if k==0:
            guide = Vector(up) if up else Vector(Z if abs(normal.z)<.94 else Y)
        u = normal.cross(guide).normalized()
        guide = u.cross(normal).normalized()
        r = max(.0001,point[-1])
        rows.append([p+r*(u*cos(tau*j/n)+guide*(squash*sin(tau*j/n))) for j in range(n)])
    return section(mat,rows)


def plate(mat, outline, y, depth, bevel=0):
    """Face relief in the XZ plane. Bevel at real scale, including thin stamped pieces."""
    ob = section(mat,[[(x,yy,z) for x,z in outline] for yy in (y-depth/2,y+depth/2)],False)
    if bevel>0:
        geo = bmesh.new()
        geo.from_mesh(ob.data)
        bmesh.ops.bevel(geo, geom=geo.edges[:], offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
        geo.to_mesh(ob.data)
        geo.free()
    return ob


def diamond(mat, x,y,z, w,h, relief=.004):
    return mesh(mat,[(x-w,y,z),(x,y,z+h),(x+w,y,z),(x,y,z-h),(x,y-relief,z),(x,y+relief,z)],
                [(i,(i+1)%4,j) for i in range(4) for j in (4,5)],False)


def fuse(idx, mat, tris, pitch=.004, polish=6):
    """Voxel sculpt the last group into one continuous silhouette, retaining a deliberate poly budget."""
    objects=PARTS[idx:]
    bm.select_only(objects)
    if len(objects)>1:
        bpy.ops.object.join()
    core=bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    core.data.remesh_voxel_size=pitch
    bpy.ops.object.voxel_remesh()
    m=core.modifiers.new("Polish","SMOOTH")
    m.factor,m.iterations=.72,polish
    bpy.ops.object.modifier_apply(modifier=m.name)
    m=core.modifiers.new("Carve","DECIMATE")
    m.ratio=min(1.,tris/(len(core.data.polygons)*2))
    bpy.ops.object.modifier_apply(modifier=m.name)
    core.data.validate(clean_customdata=False)
    core.data.update()
    del PARTS[idx:]
    return keep(bm.finish(core,mat))


def assemble(name):
    """Join once per prefab, preserving a single submesh per surface. Project textures at
    physical scale so a small bezel and a slab retain the same grain instead of sharing
    a single auto-packed UV sheet. Unity's material maps repeat.
    """
    bm.select_only(PARTS)
    if len(PARTS)>1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    data = obj.data
    # Triangulate caps explicitly. Non-planar fractures and concave inlays must import
    # with the same edges as the sculpt, regardless of FBX triangulation in the engine.
    geo = bmesh.new()
    geo.from_mesh(data)
    bmesh.ops.recalc_face_normals(geo, faces=geo.faces[:])
    bmesh.ops.triangulate(geo, faces=[f for f in geo.faces if len(f.verts)>3],
                          quad_method="BEAUTY",ngon_method="BEAUTY")
    geo.to_mesh(data)
    geo.free()
    data.update()
    data.set_sharp_from_angle(angle=radians(52))
    while data.uv_layers:
        data.uv_layers.remove(data.uv_layers[0])
    uv = data.uv_layers.new(name="UVMap")
    coords = [tuple(p.co) for p in data.vertices]
    slots = [m.name for m in data.materials]
    density = {"worn_lime":.73,"fresh_lime":.78,"w_walnut":1.15,"honey_calcite":2.45,
               "patinated_bronze":1.6,"royal_basalt":1.1,"bread":4.1,"bread_cut":4.1}
    for f in data.polygons:
        plane = max(range(3),key=lambda k:abs(f.normal[k]))
        scale = density.get(slots[f.material_index],2.2)
        for loop,vi in zip(f.loop_indices,f.vertices):
            x,y,z = coords[vi]
            u,v = ((y,z),(x,z),(x,y))[plane]
            uv.data[loop].uv = (scale*u, scale*v)
    if data.validate(verbose=True) or not data.uv_layers:
        raise ValueError("Invalid mesh "+name)
    if not all(math.isfinite(x) for v in data.vertices for x in (*v.co,*v.normal)):
        raise ValueError("Invalid position or normal in "+name)
    PARTS.clear()
    return obj
