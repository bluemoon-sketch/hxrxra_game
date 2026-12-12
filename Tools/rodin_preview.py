import bpy
from mathutils import Vector
s=bpy.data.scenes['Rodin_Game'];bpy.context.window.scene=s
rig=next(o for o in s.objects if o.type=='ARMATURE')
if not s.camera:
 c=bpy.data.objects.new('Twins_Review',bpy.data.cameras.new('Twins_Review'));s.collection.objects.link(c);s.camera=c
c=s.camera;c.data.type='ORTHO';s.render.engine='CYCLES';s.cycles.samples=4;s.render.resolution_percentage=100
s.render.resolution_x=720;s.render.resolution_y=900
s.world=bpy.data.worlds.new('Twins Studio');s.world.color=(.036,.043,.056);s.view_settings.view_transform='Standard'
for name,clip,f,eye,target,scale in [('idle','Idle',1,(0,-4,.94),(0,0,.82),1.81),('walk','Walk',4,(1.3,4,1.7),(0,0,.82),1.81),('run','Run',11,(2,-4,1.45),(0,0,.82),1.81),('hand','Idle',1,(2,-3,1.45),(.20,-.30,1.09),.44)]:
 rig.animation_data.action=bpy.data.actions['Twins_'+clip];s.frame_set(f)
 c.location=eye;c.rotation_euler=(Vector(target)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale
 s.render.filepath='C:/Repos/hxrxra_game/Logs/twins-'+name+'.png';bpy.ops.render.render(write_still=True)
rig.animation_data.action=bpy.data.actions['Twins_Idle'];s.frame_set(1)
