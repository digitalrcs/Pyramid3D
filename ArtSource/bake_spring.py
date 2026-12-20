"""Bake the landing of a wall spring with Blender 5.3. See Art-2.17.12.md.
Use a new output directory. The simulation cache and meshes are intermediate files.
"""
import sys
from pathlib import Path
import bpy
import numpy as np

if not bpy.app.background:
    raise RuntimeError("Run in a background process with --factory-startup")
args = sys.argv[sys.argv.index("--") + 1:]
if len(args) != 3:
    raise SystemExit("Use -- output-directory 144 116")
path = Path(args[0]).resolve()
path.mkdir(parents=True, exist_ok=False)
frames = int(args[1])
resolution = int(args[2])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = frames
scene.render.fps = 30
scene.gravity = (0, 0, -9.81)


def solid(name, pos, size):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return obj


def assign(obj, kind):
    modifier = obj.modifiers.new('Water', 'FLUID')
    modifier.fluid_type = kind
    bpy.context.view_layer.update()
    return modifier


def source(obj, kind):
    flow = assign(obj, "FLOW").flow_settings
    flow.flow_type = 'LIQUID'
    flow.flow_behavior = kind
    flow.surface_distance = 0
    return flow


# One metre in the game is one metre in the domain. Pool surface is Z = 0.
box = solid("Stair pool", (0, 0, .212), (1.18, 1.16, .70))
mod = assign(box, 'DOMAIN')
d = mod.domain_settings
d.domain_type = 'LIQUID'
d.cache_directory = str(path / 'cache')
d.resolution_max = resolution
d.cache_type = 'ALL'
d.cache_frame_start = 1
d.cache_frame_end = frames
d.cache_data_format = 'UNI'
d.cache_mesh_format = 'BOBJECT'
d.flip_ratio = .846
d.particle_randomness = .12
d.mesh_scale = 2
d.mesh_particle_radius = 1.66
d.use_mesh = True
d.timesteps_min = 3
d.timesteps_max = 14
d.cfl_condition = 2.0
d.time_scale = 1
d.use_adaptive_timesteps = True

source(solid('Shallows', (0, 0, -.091), (1.19, 1.17, .182)), 'GEOMETRY')
# Low spillways beyond the sampled patch keep the surface level stable.
for i in (-1, 1):
    source(solid('Drain', (0, i*.546, .285), (1.2, .095, .48)), 'OUTFLOW')
    source(solid('Drain', (i*.548, 0, .285), (.095, 1.2, .48)), 'OUTFLOW')

bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=.028, depth=.114, location=(-.076, 0, .405))
jet = bpy.context.active_object
jet.name = "Falling jet"
jet.rotation_euler[1] = -.212
f = source(jet, 'INFLOW')
f.use_initial_velocity = True
f.velocity_coord = (.871, .022, -3.92)

bpy.ops.object.select_all(action='DESELECT')
box.select_set(True)
bpy.context.view_layer.objects.active = box
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(path / "impact.blend"))
print('BAKE', resolution, frames, flush=True)
result = bpy.ops.fluid.bake_all()
print("BAKED", result, flush=True)
if 'FINISHED' not in result:
    raise RuntimeError("Liquid bake failed")

for frame in range(1, frames + 1):
    scene.frame_set(frame)
    dep = bpy.context.evaluated_depsgraph_get()
    evaluated = box.evaluated_get(dep)
    mesh = evaluated.to_mesh()
    mesh.calc_loop_triangles()
    verts = np.empty((len(mesh.vertices), 3), dtype=np.float32)
    mesh.vertices.foreach_get('co', verts.ravel())
    tri = np.empty((len(mesh.loop_triangles), 3), dtype=np.int32)
    mesh.loop_triangles.foreach_get('vertices', tri.ravel())
    m = np.asarray(evaluated.matrix_world, dtype=np.float32)
    verts = verts @ m[:3, :3].T + m[:3, 3]
    if len(verts) < 50:
        raise RuntimeError(f'No surface for frame {frame} ({len(verts)})')
    np.savez(path / f"surface{frame:03}.npz", p=verts, t=tri)
    if frame == frames or frame % 10 == 0:
        print('SURFACE', frame, len(verts), verts.min(axis=0), verts.max(axis=0), flush=True)
    evaluated.to_mesh_clear()
