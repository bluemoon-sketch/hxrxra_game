import bpy,math
from mathutils import Vector,Quaternion
ROOT='C:/Repos/hxrxra_game'
for kind in ['Guard','Boss']:
    scene=bpy.data.scenes.new(kind+'_Animation_Workshop');bpy.context.window.scene=scene
    bpy.ops.import_scene.fbx(filepath=ROOT+'/Assets/Game/Art/Environment/'+kind+'.fbx')
    meshes=[o for o in scene.objects if o.type=='MESH']
    data=bpy.data.armatures.new(kind+'_Bones');rig=bpy.data.objects.new(kind+'_Rig',data);scene.collection.objects.link(rig)
    bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
    specs={'Root':((0,0,0),(0,0,.5),None)}
    if kind=='Guard':
        specs.update({'Head':((0,0,1.4),(0,0,1.9),'Root'),'ArmL':((.25,0,1.35),(.39,-.08,.57),'Root'),'ArmR':((-.25,0,1.35),(-.39,-.08,.57),'Root'),'LegL':((.13,0,.8),(.15,0,.12),'Root'),'LegR':((-.13,0,.8),(-.15,0,.12),'Root')})
    else:specs.update({'Head':((0,0,2.7),(0,0,3.9),'Root'),'ArmL':((.7,0,2.5),(2.7,-1,.65),'Root'),'ArmR':((-.7,0,2.5),(-2.7,-1,.65),'Root')})
    for name,(head,tail,parent) in specs.items():
        bone=data.edit_bones.new(name);bone.head=head;bone.tail=tail
        if parent:bone.parent=data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in meshes:
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
        name=o.name.split('.')[0];center=sum((o.matrix_world@Vector(p) for p in o.bound_box),Vector())/8
        if any(s in name for s in ['Head','Mask','Eye','Mouth']):group='Head'
        elif any(s in name for s in ['Arm','Hand','Finger']):group='ArmL' if center.x>0 else 'ArmR'
        elif kind=='Guard' and any(s in name for s in ['Leg','Boot']):group='LegL' if center.x>0 else 'LegR'
        else:group='Root'
        o.vertex_groups.new(name=group).add(range(len(o.data.vertices)),1,'REPLACE');mod=o.modifiers.new('Rigid skin','ARMATURE');mod.object=rig;o.parent=rig
    rig.animation_data_create()
    for act in ['Idle','Walk','Attack']:
        action=bpy.data.actions.new(kind+'_'+act);rig.animation_data.action=action
        for f in range(1,31):
            t=(f-1)/29;wave=math.sin(t*math.tau)
            for p in rig.pose.bones:
                p.rotation_mode='XYZ';p.rotation_euler=(0,0,0)
                if p.name=='Head':p.rotation_euler.y=.06*wave
                if act=='Walk' and p.name.startswith('Leg'):p.rotation_euler.x=(1 if p.name.endswith('L') else -1)*.35*wave
                if act=='Attack' and p.name.startswith('Arm'):p.rotation_euler.x=-.8*math.sin(t*math.pi)
                p.keyframe_insert('rotation_euler',frame=f,group=p.name)
        action.use_fake_user=True
    rig.animation_data.action=bpy.data.actions[kind+'_Idle'];scene.frame_set(1);scene.render.fps=30
    bpy.ops.object.select_all(action='DESELECT');rig.select_set(True)
    for o in meshes:o.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=ROOT+'/Assets/Game/Art/Environment/'+kind+'_Animated.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y')
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Enemy_Animations.blend')
print('Guard and boss skeletal idle/walk/attack clips authored and exported.')
