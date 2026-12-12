import bpy,json
from mathutils import Vector
scene=bpy.data.scenes['Horora_Rig_Workshop'];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE');mesh=next(o for o in scene.objects if o.type=='MESH')
rig.data.pose_position='REST'
vs=[v.co for v in mesh.data.vertices if v.co.x>.58]
print('Hand bounds',[[min(v[i] for v in vs),max(v[i] for v in vs)] for i in range(3)])
for lo,hi in [(.58,.62),(.62,.66),(.66,.7),(.7,.74),(.74,.79)]:
    pts=[v for v in vs if lo<v.x<hi];print(lo,hi,[[round(min(v[i] for v in pts),4),round(max(v[i] for v in pts),4)] for i in [1,2]])
camera=scene.camera;camera.data.type='ORTHO';camera.data.ortho_scale=.28
scene.render.resolution_x=900;scene.render.resolution_y=700;scene.cycles.samples=8
for name,location in [('front',(.69,-2,1.24)),('top',(.69,0,3))]:
    camera.location=location;camera.rotation_euler=(Vector((.69,0,1.24))-camera.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath='C:/Repos/hxrxra_game/Logs/hand-'+name+'.png';bpy.ops.render.render(write_still=True)
rig.data.pose_position='POSE'
