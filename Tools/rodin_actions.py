"""Render the walk, run and two jumps simultaneously in a temporary Blender scene."""
import bpy, math
from mathutils import Vector
src=bpy.data.scenes['Rodin_Game']
scene=bpy.data.scenes.new('Twins_Reel')
old=bpy.context.window.scene
try:
    bpy.context.window.scene=scene
    r=scene.render
    r.engine='CYCLES'
    scene.cycles.samples=2
    scene.cycles.use_denoising=False
    scene.view_settings.view_transform='Standard'
    scene.world=src.world
    scene.frame_start=1
    scene.frame_end=144
    r.fps=30
    r.resolution_x=1200
    r.resolution_y=760
    r.resolution_percentage=100
    r.image_settings.media_type='VIDEO'
    r.image_settings.file_format='FFMPEG'
    r.ffmpeg.format='MPEG4'
    r.ffmpeg.codec='H264'
    r.ffmpeg.constant_rate_factor='HIGH'
    r.filepath='C:/Repos/hxrxra_game/Logs/Hospital/Motion.mp4'
    c=src.camera.copy()
    c.data=c.data.copy()
    scene.collection.objects.link(c)
    scene.camera=c
    c.location=(0,-6,1.23)
    c.rotation_euler=(Vector((0,0,1.13))-c.location).to_track_quat('-Z','Y').to_euler()
    c.data.ortho_scale=3.96
    orig=src.objects['Twins_Rig']
    for i,clip in enumerate(('Walk','Run','Jump')):
        arm=orig.copy()
        arm.animation_data_clear()
        scene.collection.objects.link(arm)
        arm.location.x=(i-1)*1.27
        anim=arm.animation_data_create()
        track=anim.nla_tracks.new()
        def take(name,first,duration,repeat=1):
            strip=track.strips.new(name,first,bpy.data.actions['Twins_'+name])
            strip.scale=duration/(strip.action_frame_end-strip.action_frame_start)
            strip.repeat=repeat
            strip.blend_in=0
            strip.extrapolation='HOLD_FORWARD'
        if i<2:take(clip,1,24 if i==0 else 20,8)
        else:
            for start,motion in [(1,'Jump'),(49,'Leap'),(97,'Leap')]:
                take('Idle',start,44,0.25)
                take('Load',start+11,4)
                take(motion,start+15,20)
                take('Land',start+35,8)
                take('Idle',start+43,20,.25)
                for j in range(21):
                    arm.location.z=.58*4*(j/20)*(1-j/20)
                    arm.keyframe_insert('location',index=2,frame=start+15+j)
        pivot=bpy.data.objects.new('Turntable',None)
        scene.collection.objects.link(pivot)
        pivot.location.x=arm.location.x
        arm.parent=pivot
        arm.location.x=0
        for frame,angle in [(1,90),(35,90),(80,27),(128,143),(145,150)]:
            pivot.rotation_euler.z=math.radians(angle)
            pivot.keyframe_insert('rotation_euler',frame=frame)
        for o in src.objects:
            if o.type!='MESH':continue
            piece=o.copy()
            scene.collection.objects.link(piece)
            piece.parent=arm
            for mod in piece.modifiers:
                if mod.type=='ARMATURE':mod.object=arm
    bpy.ops.render.render(animation=True,scene=scene.name)
finally:
    bpy.context.window.scene=old
    for obj in list(scene.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.scenes.remove(scene)


