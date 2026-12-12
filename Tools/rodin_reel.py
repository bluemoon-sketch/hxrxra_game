"""Render the three locomotion clips simultaneously in a temporary Blender scene."""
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
    scene.frame_end=120
    r.fps=25
    r.resolution_x=1200
    r.resolution_y=720
    r.resolution_percentage=100
    r.image_settings.media_type='VIDEO'
    r.image_settings.file_format='FFMPEG'
    r.ffmpeg.format='MPEG4'
    r.ffmpeg.codec='H264'
    r.ffmpeg.constant_rate_factor='HIGH'
    r.filepath='C:/Repos/hxrxra_game/Logs/Horora_Twins.mp4'
    c=src.camera.copy()
    c.data=c.data.copy()
    scene.collection.objects.link(c)
    scene.camera=c
    c.location=(0,-5,1.3)
    c.rotation_euler=(Vector((0,0,.82))-c.location).to_track_quat('-Z','Y').to_euler()
    c.data.ortho_scale=3.06
    orig=src.objects['Twins_Rig']
    for i,clip in enumerate(('Idle','Walk','Run')):
        arm=orig.copy()
        arm.animation_data_clear()
        scene.collection.objects.link(arm)
        arm.location.x=(i-1)*.98
        anim=arm.animation_data_create()
        track=anim.nla_tracks.new()
        strip=track.strips.new(clip,1,bpy.data.actions['Twins_'+clip])
        strip.scale=25/60
        strip.repeat=9
        pivot=bpy.data.objects.new('Turntable',None)
        scene.collection.objects.link(pivot)
        pivot.location.x=arm.location.x
        arm.parent=pivot
        arm.location.x=0
        for frame,angle in [(1,0),(26,15),(65,169),(86,188),(121,360)]:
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
