"""Blender -b -P Tools/generator_key.py from the Unity root. Rodin 094ac8c5-b348-432f-a0de-08cc1afeb5ea."""
import bpy
from pathlib import Path
from mathutils import Matrix
from math import pi, radians
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(Path.cwd()/'ArtSource/Rodin/GeneratorKey.glb'))
key=bpy.context.object
mat=key.data.materials[0]

out=Path.cwd()/'Assets/Game/Resources/ClinicSafe'
key.name=key.data.name=mat.name='GeneratorKey'
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.shading_system=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
shader=nodes.new('ShaderNodeScript')
shader.mode='INTERNAL'
shader.script=bpy.data.texts.load(str(Path(__file__).with_name('generator_key.osl')))
shader.update()
bsdf=nodes.get('Principled BSDF')
link(bsdf.inputs['Base Color'].links[0].from_socket,shader.inputs['Blade'])
link(shader.outputs['Finish'],bsdf.inputs['Base Color'])
link(shader.outputs['Metal'],bsdf.inputs['Metallic'])
link(shader.outputs['Rough'],bsdf.inputs['Roughness'])
bump=nodes.new('ShaderNodeBump')
link(shader.outputs['Relief'],bump.inputs['Height'])
bump.inputs['Distance'].default_value=0.002
link(bump.outputs['Normal'],bsdf.inputs['Normal'])

# The safe and inspection shaders share a single albedo. Bake it without lighting.
# Keep the paper and ink on one UV island. Read the original blade finish
# through the source UV set while baking to the new one.
mesh=key.data
# Flatten the old embossed emblem where the paper sits.
for vertex in mesh.vertices:
    x,y,z=vertex.co
    if abs(x)<0.35 and 0.215<z<0.66 and abs(y)>0.04:
        vertex.co.y=0.055 if y>0 else -0.055
mesh.update()
source=mesh.uv_layers.active
uv=nodes.new('ShaderNodeUVMap')
uv.uv_map=source.name
for node in list(nodes):
    if node.type=='TEX_IMAGE':
        link(uv.outputs[0],node.inputs['Vector'])
game_uv=mesh.uv_layers.new(name='Game')
mesh.uv_layers.active=game_uv
game_uv.active_render=True
for face in mesh.polygons:
    front=face.center.y < -0.04 and face.center.z>0.18
    for i in face.loop_indices:
        if front:
            x,y,z=mesh.vertices[mesh.loops[i].vertex_index].co
            game_uv.data[i].uv=(0.5+0.46*x,0.79+0.46*(z-0.56))
        else:
            u,v=game_uv.data[i].uv
            game_uv.data[i].uv=(u,0.57*v)
target=nodes.new('ShaderNodeTexImage')
base=target.image=bpy.data.images.new('GeneratorKeyBase',width=1024,height=1024,alpha=False)
nodes.active=target
emit=nodes.new('ShaderNodeEmission')
link(shader.outputs['Finish'],emit.inputs['Color'])
surface=nodes.get('Material Output').inputs['Surface']
link(emit.outputs[0],surface)
scene.cycles.samples=5
bpy.ops.object.bake(type='EMIT',margin=5)
base.filepath_raw=str(out/'GeneratorKeyBase.png')
base.file_format='PNG'
base.save()
link(bsdf.outputs[0],surface)

# Orthographic inventory render, with the same angle as the inspection view.
scene.cycles.samples=24
scene.render.resolution_x=scene.render.resolution_y=256
scene.render.resolution_percentage=100
scene.render.film_transparent=True
scene.world=bpy.data.worlds.new('Studio')
scene.world.color=(.66,.66,.66)
bpy.ops.object.camera_add()
cam=scene.camera=bpy.context.object
cam.data.type='ORTHO'
cam.data.ortho_scale=2.34
def light(pos,power):
    bpy.ops.object.light_add(type='AREA',location=pos)
    o=bpy.context.object
    o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
    o.data.energy=power
    o.data.size=3
light((-2,-3,4),280)
light((2,3,1),215)
light((2,-1,-2),70)
def render(pos,path):
    cam.location=pos
    cam.rotation_euler=(-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)

key.rotation_mode='XYZ'
key.rotation_euler=(0,radians(24),radians(-13))
render((0,-4,.28),out/'GeneratorKeyIcon.png')
key.rotation_euler=(0,0,0)
bpy.context.view_layer.update()
nodes.clear()
mesh.uv_layers.remove(mesh.uv_layers[0])

# Match Vault.fbx's Key origin and axes. The pin is at (-.112, .312, .055).
mount=Matrix.Translation((.112,-.055,.310))
key.data.transform(mount @ Matrix.Rotation(pi,4,'Z') @
                   Matrix.Scale(.213/key.dimensions.z,4) @ Matrix.Translation((0,0,-.778)))
bpy.ops.export_scene.fbx(filepath=str(out/'GeneratorKey.fbx'),object_types={'MESH'},
                         bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')
