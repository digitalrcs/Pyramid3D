"""Bake just the in-place CatX rig poses, coat shades and eye masks consumed
by the Pyramid 3D spectral shader. No Blender scene is saved or overwritten.
Blender -b --disable-autoexec Cat_male_IP_animations.blend --python bake_cats.py
"""
import math
import struct
from pathlib import Path
import bpy
import numpy as np

scene = bpy.context.scene
rig = bpy.data.objects["Arm_Cat"]
cat = bpy.data.objects["Cat_LOD0"]
cat.hide_set(False)
cat.hide_viewport = False
rig.hide_set(False)
for track in rig.animation_data.nla_tracks:
    track.mute = True
mesh = cat.data
count = len(mesh.vertices)
if count != 4197:
    raise ValueError("Expected the original Cat_LOD0 with paired eye meshes")
mesh.calc_loop_triangles()
faces = np.array([tri.vertices[:] for tri in mesh.loop_triangles], dtype="<u2")
uvs = np.zeros((count, 2), dtype=np.float32)
for loop in mesh.loops:
    uvs[loop.vertex_index] = mesh.uv_layers.active.data[loop.index].uv

# The three colour channels carry fur markings for three different cats.
colours = np.zeros((count, 4), dtype=np.uint8)
for index, coat in enumerate(("tiger", "Bl_wt", "orang")):
    source = Path(bpy.data.filepath).parent / "textures" / f"Cat_Color_{coat}.tif"
    image = bpy.data.images.load(str(source), check_existing=True)
    w, h = image.size
    texels = np.empty(w*h*4, dtype="f")
    image.pixels.foreach_get(texels)
    scaled = np.clip((uvs * (w, h)).astype(int), 0, [w-1, h-1])
    rgb = texels.reshape(h, w, 4)[scaled[:,1], scaled[:,0], :3]
    luma = np.sqrt(np.clip(rgb @ [.29,.57,.14], 0, 1))
    colours[:, index] = np.rint(255 * luma)
    del texels
    print("Coat", coat, np.percentile(luma, (5,50,95)))
for start in (3346, 4132):
    # Separate corneal islands. Leave the animated lids on the face opaque.
    colours[start:start+65,3] = 255

width = 1536
rows = math.ceil(count / width)
clips = [("Idle_1",24),("Walk_forward_IP",24),("Run_forward_IP",14)]
frames = np.zeros((sum(n for a,n in clips), 2, rows * width, 4), dtype="<f2")
index = 0
for action, n in clips:
    rig.animation_data.action = act = bpy.data.actions[action]
    for step in range(n):
        f = act.frame_range[0] + (act.frame_range[1] - act.frame_range[0]) * step / n
        scene.frame_set(int(f), subframe=f % 1)
        actor = cat.evaluated_get(bpy.context.evaluated_depsgraph_get())
        posed = actor.data
        assert len(posed.vertices) == count
        points = np.array([actor.matrix_world @ v.co for v in posed.vertices])
        normals = np.array([v.normal[:] for v in posed.vertices])
        # Blender looks down -Y. In the player the cat faces +Z.
        points = points[:, [0,2,1]] * [1,1,-1]
        normals = normals[:, [0,2,1]] * [1,1,-1]
        points[:,1] -= min(0, points[:,1].min())
        assert np.max(np.abs(points)) < .95
        if index == 0:
            base = points.astype("<f4")
        frames[index,0,:count,:3] = points
        frames[index,1,:count,:3] = normals
        index += 1
    print("Baked", action, n)

target = Path(__file__).resolve().parents[1] / "Assets/Resources/Models/TempleCats.bytes"
with target.open("wb") as out:
    out.write(struct.pack("<4sHHHH", b"BAST", count, faces.size, width, rows))
    out.write(base.tobytes())
    out.write(colours.tobytes())
    out.write(faces.tobytes())
    out.write(frames.tobytes())
print("Temple cats", count, len(faces), "triangles", target.stat().st_size)
