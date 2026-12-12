"""Blender close-up regression cameras in character space, including both sides of grip."""
import bpy,os,math
from mathutils import Vector
s=bpy.data.scenes['Rodin_Game'];bpy.context.window.scene=s
rig=s.objects['Twins_Rig']
if not s.camera:
 c=bpy.data.objects.new('Twins_Review',bpy.data.cameras.new('Twins_Review'));s.collection.objects.link(c);s.camera=c
c=s.camera;c.data.type='ORTHO';s.render.engine='CYCLES';s.cycles.samples=3;s.cycles.use_denoising=False;s.render.resolution_percentage=100
s.render.resolution_x=480;s.render.resolution_y=440
if not s.world:s.world=bpy.data.worlds.new('Twins Studio')
s.world.color=(.036,.043,.056);s.view_settings.view_transform='Standard'
rig.animation_data.action=bpy.data.actions['Twins_Idle'];s.frame_set(1)
centers={'face':(0,-.068,1.424),'palm':rig.pose.bones['Hand.R'].head+Vector((-.009,-.022,-.07)),'grip':rig.pose.bones['TorchGrip'].head+Vector((.012,.0,-.023)),'back':(0,.06,1.188)}
views=[('face',0,0,.35),('face',-47,6,.355),('face',68,-6,.38),('grip',82,4,.21),('grip',-46,-12,.205),('grip',22,15,.205),('palm',-11,0,.20),('palm',-90,0,.20),('back',180,12,.47),('back',120,0,.47),('back',0,0,.49),('grip',148,16,.20)]
for i,(key,yaw,pitch,scale) in enumerate(views):
 if i not in globals().get('which',range(len(views))):continue
 ang=math.radians(yaw)
 d=Vector((math.sin(ang),-math.cos(ang),math.tan(math.radians(pitch))))
 c.location=Vector(centers[key])+3*d;c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=scale
 s.render.filepath='C:/Repos/hxrxra_game/Logs/'+globals().get('prefix','detail')+str(i)+'.png';bpy.ops.render.render(write_still=True)

