"""Contact-aware in-place gait, two-bone limb solving and maintained flashlight grip.
All sampled motion is baked to Blender actions; Unity only blends/plays the clips.
"""
import bpy,math,json,os
from mathutils import Vector,Quaternion,Matrix
ROOT='C:/Repos/hxrxra_game';scene=bpy.data.scenes['Horora_V2_Workshop'];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE');rig.data.pose_position='POSE'
rig.animation_data_create();rig.animation_data.action=None
for track in list(rig.animation_data.nla_tracks):rig.animation_data.nla_tracks.remove(track)
def pose_rotation(name,worlddelta):
    p=rig.pose.bones[name];rest=p.bone.matrix_local.to_quaternion();target=worlddelta@rest
    parent= p.parent.matrix.to_quaternion()@p.parent.bone.matrix_local.to_quaternion().inverted() if p.parent else Quaternion()
    p.rotation_quaternion=rest.inverted()@parent.inverted()@target
    bpy.context.view_layer.update()
def orient(name,head,tail):
    p=rig.pose.bones[name];rest=p.bone.matrix_local.to_quaternion();delta=(p.bone.tail_local-p.bone.head_local).normalized().rotation_difference((tail-head).normalized())
    p.matrix=Matrix.LocRotScale(head,delta@rest,Vector((1,1,1)));bpy.context.view_layer.update()
def limb(upper,lower,origin,target,pole):
    a=rig.data.bones[upper].length;b=rig.data.bones[lower].length;direction=target-origin;distance=min(a+b-.001,max(abs(a-b)+.001,direction.length));forward=direction.normalized()
    bend=(pole-forward*pole.dot(forward)).normalized();along=(a*a-b*b+distance*distance)/(2*distance);height=math.sqrt(max(0,a*a-along*along))
    joint=origin+forward*along+bend*height;end=origin+forward*distance
    orient(upper,origin,joint);orient(lower,joint,end);return end
def hand(name,position,side):
    # Rest X -> fingers downward; rest Z -> beam forward. Palms face inward.
    sg=1 if side=='L' else -1
    delta=Matrix(((0,sg,0),(0,0,-1),(-sg,0,0))).to_quaternion()
    p=rig.pose.bones[name];p.matrix=Matrix.LocRotScale(position,delta@p.bone.matrix_local.to_quaternion(),Vector((1,1,1)));bpy.context.view_layer.update()
specs={'Idle':(121,True),'Walk':(49,True),'Run':(37,True),'Punch':(37,False),'Heavy':(61,False),'Dodge':(37,False),'Interact':(73,False),'Hit':(25,False)}
actions=[]
for name,(end,loop) in specs.items():
    existing=bpy.data.actions.get('V2_'+name)
    if existing:bpy.data.actions.remove(existing)
    action=bpy.data.actions.new('V2_'+name);action.use_fake_user=True;rig.animation_data.action=action;actions.append(action)
    for f in range(1,end+1):
        t=(f-1)/(end-1);phase=t*math.tau;moving=name in ('Walk','Run');running=name=='Run';impact=math.sin(t*math.pi)**2
        for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)
        dz=(-.065+.012*math.cos(phase*2)) if name=='Walk' else (-.075+.025*math.sin(phase*2)) if running else -.025+.0025*math.sin(phase)
        if name=='Dodge':dz-=.14*impact
        hips=rig.pose.bones['Hips'];hips.location=rig.data.bones['Hips'].matrix_local.to_quaternion().inverted()@Vector((.012*math.sin(phase) if moving else .004*math.sin(phase),0,dz));bpy.context.view_layer.update()
        pose_rotation('Hips',Quaternion(Vector((0,0,1)),.035*math.sin(phase) if moving else .01*math.sin(phase)))
        pose_rotation('Spine',Quaternion(Vector((1,0,0)),.10 if running else .025))
        pose_rotation('Chest',Quaternion(Vector((0,0,1)),(-.045*math.sin(phase) if moving else 0)+(.16*impact if name in ['Punch','Heavy'] else 0))@Quaternion(Vector((1,0,0)),.10 if running else .018))
        pose_rotation('Head',Quaternion(Vector((1,0,0)),.015*math.sin(phase)))
        for s,sg in [('L',1),('R',-1)]:
            p=(t+(0 if s=='L' else .5))%1;stance=.42 if running else .6;stride=.59 if running else .54
            if moving:
                if p<stance:
                    q=p/stance;y=-stride/2+stride*q;lift=.008+.025*max(0,(q-.75)/.25);tilt=-.1*(1-q)+.15*max(0,(q-.8)/.2)
                else:
                    q=(p-stance)/(1-stance);smooth=q*q*(3-2*q);y=stride/2-stride*smooth;lift=(.22 if running else .085)*math.sin(math.pi*q)+.012;tilt=-.14*math.sin(math.pi*q)
            else:y=.025 if s=='R' else -.025;lift=0;tilt=0
            origin=rig.pose.bones['Thigh.'+s].head.copy();target=Vector((sg*.095,y,.09+lift))
            endpos=limb('Thigh.'+s,'Shin.'+s,origin,target,Vector((0,-1,0)))
            foot=rig.pose.bones['Foot.'+s];foot.matrix=Matrix.LocRotScale(endpos,Quaternion(Vector((1,0,0)),tilt)@foot.bone.matrix_local.to_quaternion(),Vector((1,1,1)));bpy.context.view_layer.update()
        # Left forearm stays raised and stabilizes the flashlight while the right arm counter-swings.
        shoulder=rig.pose.bones['UpperArm.L'].head.copy()
        leftTarget=Vector((.225,-.255,1.16+dz*.6+(.01*math.sin(phase*2) if moving else .003*math.sin(phase))))
        wrist=limb('UpperArm.L','Forearm.L',shoulder,leftTarget,Vector((1,.15,-.7)));hand('Hand.L',wrist,'L')
        shoulder=rig.pose.bones['UpperArm.R'].head.copy()
        if running:rightTarget=Vector((-.24,-.10-.14*math.sin(phase),1.08+dz))
        else:rightTarget=Vector((-.20,-.025+(.13*math.sin(phase) if moving else 0),.84+dz*.5))
        if name in ['Punch','Heavy']:rightTarget=rightTarget.lerp(Vector((-.12,-.47,1.28)),impact)
        if name=='Interact':rightTarget=rightTarget.lerp(Vector((-.15,-.35,1.12)),impact)
        if name=='Hit':rightTarget.z+=.06*impact
        wrist=limb('UpperArm.R','Forearm.R',shoulder,rightTarget,Vector((-1,.05,-.7)));hand('Hand.R',wrist,'R')
        for s,sg in [('L',1),('R',-1)]:
            for finger in ['Index','Middle','Ring','Little','Thumb']:
                for j in [1,2,3]:
                    p=rig.pose.bones[f'{finger}{j}.{s}'];rest=p.bone.matrix_local.to_quaternion()
                    angles=[.9,1.35,.85] if s=='L' else ([1.1,1.4,1.0] if name in ['Punch','Heavy'] else [.23,.38,.2])
                    delta=Quaternion(Vector((0,0,1)),-sg*angles[j-1])
                    if finger=='Thumb':delta=Quaternion(Vector((1,0,0)),.75 if j==1 else .3)@Quaternion(Vector((0,0,1)),-sg*(.35 if j==1 else .65))
                    p.rotation_quaternion=rest.inverted()@delta@rest
        for p in rig.pose.bones:
            if p.name.startswith('Hair_'):
                j=int(p.name[-1]);amp=(.014 if name=='Idle' else .024 if name=='Walk' else .04)
                # Similar phase across neighboring locks avoids gaps at cut boundaries.
                sway=amp*(j/3)*math.sin(phase-j*.28);p.rotation_quaternion=Quaternion(Vector((1,0,0)),sway)
            p.keyframe_insert('rotation_quaternion',frame=f,group=p.name);p.keyframe_insert('location',frame=f,group=p.name)
    track=rig.animation_data.nla_tracks.new();track.name=name;track.strips.new(name,1,action);track.mute=True
scene.render.fps=60;scene.frame_start=1;scene.frame_end=121;rig.animation_data.action=actions[0];scene.frame_set(1)
os.makedirs(ROOT+'/Assets/Game/Art/CharacterV2',exist_ok=True)
# Only this rig's actions are export candidates. Other workshop actions remain saved intact.
others=[]
for a in bpy.data.actions:
    if a not in actions:
        others.append((a,a.use_fake_user));a.use_fake_user=False
bpy.ops.object.select_all(action='DESELECT')
for o in scene.objects:
    if o.type in ['ARMATURE','MESH']:o.select_set(True)
bpy.context.view_layer.objects.active=rig
# NLA strips are the explicit eight export takes, preventing unrelated actions from leaking in.
rig.animation_data.action=None
for tr in rig.animation_data.nla_tracks:tr.mute=False
bpy.ops.export_scene.fbx(filepath=ROOT+'/Assets/Game/Art/CharacterV2/Horora_V2.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y')
for tr in rig.animation_data.nla_tracks:tr.mute=True
rig.animation_data.action=actions[0];scene.frame_set(1)
for a,fake in others:a.use_fake_user=fake
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Horora_Character_V2.blend')
print('V2 exported: 7 separate long-hair meshes, finger grip, 8 actions at 60fps.')
