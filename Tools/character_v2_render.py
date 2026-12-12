import bpy
from mathutils import Vector
scene=bpy.data.scenes['Horora_V2_Workshop'];bpy.context.window.scene=scene;rig=next(o for o in scene.objects if o.type=='ARMATURE')
camera=scene.camera
if not camera:
    camera=bpy.data.objects.new('V2_ReviewCamera',bpy.data.cameras.new('V2_ReviewCamera'));scene.collection.objects.link(camera);scene.camera=camera
camera.data.type='ORTHO';scene.render.engine='CYCLES';scene.cycles.samples=12;scene.render.resolution_x=720;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.get('Preview World') or bpy.data.worlds.new('V2 World');scene.world.color=(.15,.15,.15)
if not any(o.type=='LIGHT' for o in scene.objects):
    light=bpy.data.objects.new('Review_Key',bpy.data.lights.new('Review_Key','AREA'));scene.collection.objects.link(light);light.location=(1,-2,3);light.data.energy=250;light.data.shape='DISK';light.data.size=3
for name,action,frame,pos,target,scale in [
 ('idle','Idle',1,(2,-4,1.8),(0,0,.86),1.9),
 ('grip','Idle',1,(1,-1.4,1.4),(.20,-.27,1.12),.38),
 ('walk-back','Walk',13,(1,4,1.7),(0,0,.85),1.9),
 ('run','Run',10,(3,-4,1.7),(0,0,.85),1.9)]:
    rig.animation_data.action=bpy.data.actions['V2_'+action];scene.frame_set(frame);bpy.context.view_layer.update();camera.location=pos;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=scale
    scene.render.filepath='C:/Repos/hxrxra_game/Logs/v2-'+name+'.png';bpy.ops.render.render(write_still=True)
rig.animation_data.action=bpy.data.actions['V2_Idle'];scene.frame_set(1)
print('Four V2 character inspection renders complete.')
