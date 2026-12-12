"""Inspect the Hyper3D source in its own Blender scene and render texture-faithful views."""
import bpy,os
from mathutils import Vector
ROOT='C:/Repos/hxrxra_game'
src=ROOT+'/ArtSource/Rodin/'
scene=bpy.data.scenes.get('Rodin_Source') or bpy.data.scenes.new('Rodin_Source')
bpy.context.window.scene=scene
if not any(o.type=='MESH' for o in scene.objects):
    bpy.ops.import_scene.gltf(filepath=src+'Horora_Twins.glb')
for o in scene.objects:
    if o.type!='MESH':continue
    print(o.name,len(o.data.vertices),len(o.data.polygons),o.dimensions[:],o.matrix_world)
    for mat in o.data.materials:
        print(mat.name,[(n.image.name,n.image.size[:],n.image.colorspace_settings.name) for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image])
        shader=next((n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
        if shader and shader.inputs['Base Color'].is_linked:
            mat.node_tree.links.new(shader.inputs['Base Color'].links[0].from_socket,shader.inputs['Emission Color'])
            shader.inputs['Emission Strength'].default_value=1
if not scene.camera:
    cam=bpy.data.objects.new('Inspect',bpy.data.cameras.new('Inspect'));scene.collection.objects.link(cam);scene.camera=cam
cam=scene.camera;cam.data.type='ORTHO'
scene.render.engine='CYCLES';scene.cycles.samples=3
scene.render.resolution_percentage=100
scene.render.resolution_x=720;scene.render.resolution_y=900
scene.world=bpy.data.worlds.new('Inspection');scene.world.color=(.048,.061,.082)
scene.view_settings.view_transform='Standard'
pts=[o.matrix_world@Vector(p) for o in scene.objects if o.type=='MESH' for p in o.bound_box]
lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)])
print('bounds',lo,hi)
for tag,direction in [('front',(0,-1,0)),('side',(1,0,0)),('back',(0,1,0))]:
    target=(lo+hi)*.5
    cam.location=target+Vector(direction)*(hi.z-lo.z)*3
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=(hi.z-lo.z)*1.085
    scene.render.filepath=ROOT+'/Logs/rodin-'+tag+'.png';bpy.ops.render.render(write_still=True)
