"""Bake the Rodin exam key once for both inventory states (Blender CLI)."""
from pathlib import Path
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

root = Path.cwd()
# Clean and Rusted prefabs in Resources share this mesh and its baked textures.
folder = root / 'Assets/Game/Art/ExamKey'
folder.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root / 'ArtSource/Rodin/ExamKey.glb'))
obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
mesh = obj.data
mesh.transform(obj.matrix_world)
obj.parent = None
obj.matrix_world = Matrix.Identity(4)
# The rear stamp came out backwards. Keep one authentic stamp on the front
# and restore flat metal on the reverse, sampling adjacent oxidised material.
mesh.calc_loop_triangles()
tree = BVHTree.FromPolygons([v.co for v in mesh.vertices],
    [tri.vertices for tri in mesh.loop_triangles], all_triangles=True)
uv = mesh.uv_layers.active.data
from mathutils.geometry import barycentric_transform
def sample(x,z):
    hit, _, idx, _ = tree.ray_cast(Vector((x, .2, z)),Vector((0,-1,0)))
    tri = mesh.loop_triangles[idx]
    return barycentric_transform(hit, *[mesh.vertices[i].co for i in tri.vertices],
        *[uv[i].uv.to_3d() for i in tri.loops]).to_2d()
# Only alter the stamp area, away from the hole and rim.
for v in mesh.vertices:
    x,y,z = v.co
    if y>0 and abs(x)<.125 and .39<z<.707:
        v.co.y=.0335
mesh.update()
mat=obj.active_material
nodes=mat.node_tree.nodes
links=mat.node_tree.links
original=next(t for t in nodes if t.type=='TEX_IMAGE' and t.image.colorspace_settings.name=='sRGB')
# Bake both variations against the same UV set. Use a second coordinate
# stream for the back patch so the final UVs remain unique.
src=mesh.uv_layers.new(name='BackRepair')
mesh.uv_layers[0].active_render=True
mesh.uv_layers.active_index=0
for f in mesh.polygons:
    x,y,z=f.center
    if y>0 and abs(x)<.134 and .385<z<.713:
        for i in f.loop_indices:
            p=mesh.vertices[mesh.loops[i].vertex_index].co
            src.data[i].uv=sample(.217+p.x*.69,.515+(p.z-.55)*.83)
coords=nodes.new('ShaderNodeUVMap')
coords.uv_map=src.name
links.new(coords.outputs[0],original.inputs[0])
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=5
sc.render.bake.margin=6
sc.render.bake.margin_type='EXTEND'
out=next(t for t in nodes if t.type=='OUTPUT_MATERIAL')
emit=nodes.new('ShaderNodeEmission')
links.new(emit.outputs[0],out.inputs[0])
target=nodes.new('ShaderNodeTexImage')
nodes.active=target
bpy.context.view_layer.objects.active=obj
obj.select_set(True)
def bake(name,color):
    links.new(color,emit.inputs[0])
    img=bpy.data.images.new(name,1024,1024,alpha=False)
    target.image=img
    nodes.active=target
    bpy.ops.object.bake(type='EMIT')
    img.filepath_raw=str(folder/(name+'.png'))
    img.file_format='PNG'
    img.save()

# Deepen the stamped groove so the digit stays legible in the shared
# inventory viewer, which uses albedo without scene reflections.
groove=mesh.color_attributes.new(name="Stamp",domain='POINT',type='FLOAT_COLOR')
for v in mesh.vertices:
    x,y,z=v.co
    factor=1.
    if y<0 and abs(x)<.105 and .418<z<.697:
        factor=1-.92*min(1,max(0,(y+.0328)/.0036))
    groove.data[v.index].color=(factor,factor,factor,1)
stamp=nodes.new('ShaderNodeVertexColor')
stamp.layer_name=groove.name
mul=nodes.new('ShaderNodeMixRGB')
mul.blend_type='MULTIPLY'
mul.inputs[0].default_value=1
links.new(stamp.outputs[0],mul.inputs[2])
links.new(original.outputs[0],mul.inputs[1])
bake("Oxide",mul.outputs[0])
# Cleaned steel, retaining the original machining and recessed number.
ao=nodes.new('ShaderNodeAmbientOcclusion')
ao.inputs['Distance'].default_value=.075
ao.inputs['Color'].default_value=(.48,.44,.346,1)
ao.samples=16
links.new(ao.outputs[0],mul.inputs[1])
bake("Steel",mul.outputs[0])
mesh.uv_layers.remove(src)
mesh.color_attributes.remove(groove)
mesh.materials.clear()
obj.name=mesh.name='ExamKey'
center=Vector(tuple((min(v.co[a] for v in mesh.vertices)+max(v.co[a] for v in mesh.vertices))/2 for a in range(3)))
mesh.transform(Matrix.Scale(.148/1.90048,4) @ Matrix.Translation(-center))
mesh.update()
bpy.ops.export_scene.fbx(filepath=str(folder/'Key.fbx'),object_types={'MESH'},bake_anim=False,
                         axis_forward='-Z',axis_up='Y',path_mode='STRIP')
