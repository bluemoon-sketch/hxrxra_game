import bpy
scene=bpy.data.scenes['Horora_Rig_Workshop'];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
for name,frame in [('Walk',8),('Punch',11)]:
    rig.animation_data.action=bpy.data.actions[name];scene.frame_set(frame);scene.render.filepath='C:/Repos/hxrxra_game/Logs/character-'+name.lower()+'.png';bpy.ops.render.render(write_still=True)
rig.animation_data.action=bpy.data.actions['Idle'];scene.frame_set(1)
print('Walk and punch rendered for deformation review.')
