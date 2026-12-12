import bpy,math,os
from mathutils import Vector,Quaternion
scene=bpy.data.scenes['Horora_Rig_Workshop'];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE');mesh=next(o for o in scene.objects if o.type=='MESH')
actions=[track.strips[0].action for track in rig.animation_data.nla_tracks]
for action in actions:
    rig.animation_data.action=action;name=action.name.split('.')[0];end=int(action.frame_range[1])
    for f in range(1,end+1):
        scene.frame_set(f);t=(f-1)/(end-1);impact=math.sin(t*math.pi);cyc=math.sin(t*math.tau)
        for s,sg in [('L',1),('R',-1)]:
            p=rig.pose.bones['UpperArm.'+s]
            rest=p.bone.matrix_local.to_quaternion()
            direction=Vector((sg*.38,0,-.925))
            if name in ('Walk','Run'):direction.y=sg*.3*cyc
            if name in ('Punch','Heavy') and (s=='R' or name=='Heavy'):direction=direction.lerp(Vector((sg*.08,-1,.08)),impact)
            if name=='Interact' and s=='R':direction=direction.lerp(Vector((sg*.15,-.9,-.2)),impact)
            world=(p.bone.tail_local-p.bone.head_local).normalized().rotation_difference(direction.normalized())
            p.rotation_euler=(rest.inverted() @ world @ rest).to_euler('XYZ')
            fore=rig.pose.bones['Forearm.'+s];fore.rotation_euler=(0,0,0)
            p.keyframe_insert('rotation_euler',frame=f);fore.keyframe_insert('rotation_euler',frame=f)
rig.animation_data.action=next(a for a in actions if a.name=='Idle');scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);mesh.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath='C:/Repos/hxrxra_game/Assets/Game/Art/Character/Horora_Rig.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0)
camera=bpy.data.objects.new('Rig_Preview_Camera',bpy.data.cameras.new('Rig_Preview_Camera'));scene.collection.objects.link(camera);camera.location=(0,-3.7,1.1);camera.rotation_euler=(Vector((0,0,.9))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=1.9;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=8;scene.render.resolution_x=640;scene.render.resolution_y=800;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Preview World');scene.world.color=(.07,.07,.07)
scene.render.filepath='C:/Repos/hxrxra_game/Logs/character-rig-preview.png'
bpy.ops.wm.save_as_mainfile(filepath='C:/Repos/hxrxra_game/ArtSource/Horora_Rig.blend')
bpy.ops.render.render(write_still=True)
print('Refined arm axes and rendered idle deformation preview.')
