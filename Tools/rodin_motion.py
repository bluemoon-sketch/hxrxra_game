"""Contact-aware in-place gait, two-bone limb solving and maintained flashlight grip.
All sampled motion is baked to Blender actions; Unity only blends/plays the clips.
"""
import bpy,math,json,os
from runpy import run_path
from mathutils import Vector,Quaternion,Matrix
ROOT='C:/Repos/hxrxra_game';scene=bpy.data.scenes['Rodin_Game'];bpy.context.window.scene=scene
exec(compile(open(ROOT+'/Tools/rodin_jaw.py',encoding='utf8').read(),'rodin_jaw.py','exec'),{})
run_path(ROOT+'/Tools/rodin_portrait.py')['finish'](scene,ROOT+'/Assets/Game/Art/Rodin/Horora_Color.png')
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
    sg=1 if side=='L' else -1
    u=Vector((sg*.65,0,-.76)).normalized();v=Vector((0,-1,0));n=v.cross(u)
    target=Vector((0,-.38,-.925)).normalized() if side=='L' else (rig.pose.bones['Forearm.R'].tail-rig.pose.bones['Forearm.R'].head).normalized()
    across=Vector((0,-1,0)) if side=='L' else target.cross(Vector((1,0,0)))
    across=(across-target*across.dot(target)).normalized()
    if side=='L':target=Vector((0,0,1));across=Vector((0,-1,0))
    if side=='R':across=Quaternion(target,-.54 if not attacking else -.1)@across
    if side=="R" and arc:
        # Roll the forearm into the stroke and cant the fist down slightly at contact.
        drive=ease(.16,mark,t)*(1-ease(mark+.075,.89,t))
        across=Quaternion(target,(-.84 if name=="ArcOut" else .88 if name=="ArcIn" else .29)*drive)@across
        pivot=target.cross(across).normalized()
        tilt=Quaternion(pivot,-.48*drive)
        target=tilt@target;across=tilt@across
    delta=(Matrix((target,across,across.cross(target))).transposed()@Matrix((u,v,n))).to_quaternion()
    p=rig.pose.bones[name];p.matrix=Matrix.LocRotScale(position,delta@p.bone.matrix_local.to_quaternion(),Vector((1,1,1)));bpy.context.view_layer.update()
specs={'Idle':(121,True),'Walk':(49,True),'Run':(37,True),'Punch':(37,False),'Heavy':(61,False),'Dodge':(37,False),'Interact':(73,False),'Hit':(25,False)}
specs.update(Crouch=(121,True),Sneak=(73,True),Run=(41,True),Load=(9,False),Jump=(41,False),Leap=(41,False),Land=(16,False))
specs.update(ArcIn=(32,False),ArcOut=(34,False),ArcDown=(45,False),FlyKick=(46,False),Stow=(54,False))
def curve(x,keys):
    # Cubic Hermite interpolation with time-weighted tangents.
    for i in range(len(keys)-1):
        a,b,c,d=[keys[max(0,min(len(keys)-1,i+k))] for k in (-1,0,1,2)]
        if b[0]<=x<=c[0]:
            span=c[0]-b[0];u=(x-b[0])/span
            return tuple(b[j]+(c[j]-b[j])*u*u*(3-2*u)+span*u*(1-u)*(
              (1-u)*(c[j]-a[j])/(c[0]-a[0])-u*(d[j]-b[j])/(d[0]-b[0])) for j in range(1,len(b)))
def runner(p):
    # Ankle travel along the stance is 2.75 m/s. Roll the heel around the toe.
    if p<=.35:
        tilt,=curve(p,[(0,-.12),(.08,0),(.19,.045),(.29,.34),(.35,.71)])
        off=.15*(math.cos(tilt)-1)-.077*math.sin(tilt) if tilt>0 else 0
        return -.273+p*1.833333+off,max(-.049*math.sin(tilt),.152*math.sin(tilt)+.084*(math.cos(tilt)-1)),tilt
    return curve(p,[(.35,.277,.079,.71),(.42,.378,.16,1.03),(.54,.448,.319,1.28),(.64,.334,.35,1.1),(.755,.052,.252,.64),(.865,-.237,.134,.12),(.939,-.327,.055,-.17),(1,-.273,.006,-.12)])
def ease(a,b,x):
    u=max(0,min(1,(x-a)/(b-a)));return u*u*(3-2*u)
actions=[]
for name,(end,loop) in specs.items():
    # Retain the reviewed takes when extending the existing performance.
    if globals().get('extend',False) and name not in ('ArcIn','ArcOut','ArcDown','FlyKick','Stow'):
        prev=bpy.data.actions.get('Twins_'+name)
        if prev:
            actions.append(prev)
            track=rig.animation_data.nla_tracks.new();track.name=name;track.strips.new(name,1,prev);track.mute=True
            continue
    existing=bpy.data.actions.get('Twins_'+name)
    if existing:bpy.data.actions.remove(existing)
    action=bpy.data.actions.new('Twins_'+name);action.use_fake_user=True;rig.animation_data.action=action;actions.append(action)
    for f in range(1,end+1):
        t=(f-1)/(end-1);phase=t*math.tau;moving=name in ('Walk','Run');running=name=='Run';impact=math.sin(t*math.pi)**2
        for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)
        dz=(-.0255-.022*math.cos(phase*2+.14)) if name=='Walk' else (-.067+.02*math.sin(phase*2)) if running else -.012+.0035*math.sin(phase)
        arc=name.startswith('Arc');kick=name=='FlyKick';stow=name=='Stow'
        attacking=name in ('Punch','Heavy') or arc or kick;strong=name=='Heavy' or arc or kick
        air=name in ('Jump','Leap');leap=name=='Leap'
        mark=.49 if kick else .49 if name=='ArcDown' else .42 if strong else .38333
        wind=ease(0,mark*.64,t)*(1-ease(mark*.64,mark,t)) if attacking else 0
        snap=ease(mark*.56,mark,t)*(1-ease(mark+.046,.95,t)) if attacking else 0
        plant=ease(.04,mark,t)*(1-ease(.62,1,t)) if attacking else 0
        power=1. if strong else .71
        if attacking:dz-=power*(.105*wind+.054*plant)
        load=0;floatup=math.sin(math.pi*t) if air else 0
        if name=='Land':load,=curve(t,[(0,.18),(.31,1),(.72,.23),(1,0)])
        if name=='Load':load,=curve(t,[(0,0),(.6,.83),(1,.04)])
        if name in ('Load','Land'):dz-=.13*load
        if air:dz=.031*(1-floatup)-.024*floatup
        drive=math.cos(phase+.17)
        if running:dz=-.051-.047*math.cos(phase*2-1.49)
        low=name in ('Crouch','Sneak');sneak=name=='Sneak'
        if low:dz=-.309+(.012*math.sin(phase*2) if sneak else .004*math.sin(phase))
        if name=='Dodge':dz-=.14*impact
        if kick:
            fly=ease(.13,.42,t)*(1-ease(.56,.83,t))
            dz=-.015-.108*wind+.18*fly-.094*math.exp(-((t-.83)/.075)**2)
        if stow:dz=-.021-.275*ease(.03,.89,t)
        hips=rig.pose.bones['Hips'];hips.location=rig.data.bones['Hips'].matrix_local.to_quaternion().inverted()@Vector((.012*math.sin(phase) if moving else .004*math.sin(phase),0,dz));bpy.context.view_layer.update()
        pose_rotation('Hips',Quaternion(Vector((0,0,1)),.035*math.sin(phase) if moving else .01*math.sin(phase)))
        pose_rotation('Spine',Quaternion(Vector((1,0,0)),.10 if running else .025))
        pose_rotation('Chest',Quaternion(Vector((0,0,1)),(-.045*math.sin(phase) if moving else 0)+(.16*impact if name in ['Punch','Heavy'] else 0))@Quaternion(Vector((1,0,0)),.10 if running else .018))
        pose_rotation('Head',Quaternion(Vector((1,0,0)),.015*math.sin(phase)))
        if low:
            hips.location+=rig.data.bones['Hips'].matrix_local.to_quaternion().inverted()@Vector((.025*math.sin(phase) if sneak else 0,.126,0))
            twist=.09*math.cos(phase) if sneak else 0
            pose_rotation('Hips',Quaternion((0,0,1),-twist)@Quaternion((1,0,0),.18))
            pose_rotation('Spine',Quaternion((1,0,0),.54))
            pose_rotation('Chest',Quaternion((0,0,1),twist)@Quaternion((1,0,0),.49))
            pose_rotation('Head',Quaternion((1,0,0),.08))
        if running or air or name in ('Load','Land'):
            swing=drive if running else (-.75 if leap else .21)*floatup
            lean=.25+.035*math.sin(2*phase) if running else .05+.39*load+(.22 if leap else .12)*floatup
            pose_rotation('Hips',Quaternion((0,0,1),-.123*swing))
            pose_rotation('Spine',Quaternion((0,0,1),.082*swing)@Quaternion((1,0,0),lean*.83))
            pose_rotation('Chest',Quaternion((0,0,1),.198*swing)@Quaternion((1,0,0),lean))
            pose_rotation('Head',Quaternion((0,0,1),.031*swing)@Quaternion((1,0,0),lean*.23))
        if attacking:
            hips.location+=rig.data.bones['Hips'].matrix_local.to_quaternion().inverted()@Vector((.042*wind-.038*snap,power*(.057*wind-.104*plant),0))
            angle=power*(-.61*wind+.79*snap)
            if arc:
                angle,=curve(t,[(0,0),(.24,-.64),(mark,.31),(.64,.90),(1,0)])
                angle*= -1 if name=='ArcOut' else .62 if name=='ArcDown' else 1
            pose_rotation('Hips',Quaternion((0,0,1),angle*.48))
            pose_rotation('Spine',Quaternion((0,0,1),angle*.74)@Quaternion((1,0,0),.09+.15*snap))
            pose_rotation('Chest',Quaternion((0,0,1),angle)@Quaternion((1,0,0),.075+.28*snap))
            pose_rotation('Head',Quaternion((0,0,1),angle*.16)@Quaternion((1,0,0),.11*wind))
        if kick:
            pose_rotation('Chest',Quaternion((1,0,0),-.39*fly)@Quaternion((0,0,1),.34*fly))
            pose_rotation('Head',Quaternion((1,0,0),.15*fly))
        if stow:
            pose_rotation('Spine',Quaternion((1,0,0),.48*t))
            pose_rotation('Chest',Quaternion((0,0,1),-.31*impact)@Quaternion((1,0,0),.42*t))
            pose_rotation('Head',Quaternion((0,0,1),-.55*impact))
        for s,sg in [('L',1),('R',-1)]:
            p=(t+(0 if s=='L' else .5))%1;stance=.42 if running else .6;stride=.59 if running else .54
            if running:y,lift,tilt=runner(p)
            elif moving:
                if p<stance:
                    q=p/stance;y=-stride/2+stride*q;lift=.001+.058*ease(.65,1,q);tilt=-.1*(1-q)+.418*ease(.65,1,q)
                else:
                    q=(p-stance)/(1-stance);smooth=q*q*(3-2*q);y=stride/2-stride*smooth;lift=.055*math.sin(math.pi*q)+.001+.058*(1-q)**2;tilt=.32*math.sin(math.pi*q)+.418*(1-q)**2-.1*q**5
            else:y=.025 if s=='R' else -.025;lift=0;tilt=0
            if attacking:
                y+=power*(-.337*plant if s=='R' else .102*wind)
                lift=.079*math.sin(plant*math.pi) if s=='R' else .054*snap
                tilt=.24*snap if s=='L' else -.15*lift
            if kick:
                if s=='R':
                    y,lift,tilt=curve(t,[(0,.01,0,0),(.14,.06,0,.12),(.32,-.26,.39,.6),(.49,-.96,.97,-.62),(.545,-.86,.84,-.51),(.7,-.31,.37,.19),(.85,-.18,0,0),(1,.01,0,0)])
                else:y=.28*fly;lift=.31*fly;tilt=.75*fly
            if stow:
                y=(-.1 if s=='L' else .16)*t
                lift=.09*max(0,math.sin(math.pi*(t*2-(s=='R'))))
            if air:
                lead=s=='R'
                tuck=ease(.03,.51 if lead else .59,t)*(1-ease(.52,.99,t))
                y+=tuck*((-.238 if lead else .326) if leap else (.035 if lead else .14))
                tilt=.44*(1-t)+tuck*((-.155 if lead else .77) if leap else (.24 if lead else .56))
                lift=.068*(1-t)+tuck*((.267 if lead else .212) if leap else (.196 if lead else .136))
            if sneak:
                if p<.64:y=.045+(p-.32)*.84
                else:
                    q=(p-.64)/.36
                    y=.045+.2688*math.cos(math.pi*q);lift=.054*math.sin(math.pi*q)**2;tilt=.19*math.sin(math.pi*q)**2
            elif low:y=-.066 if s=='L' else .149
            if name=='Load':lift=.063*ease(.69,1,t);tilt=.42*ease(.69,1,t)
            origin=rig.pose.bones['Thigh.'+s].head.copy();target=Vector((sg*(.069 if running else .109+.044*plant),y+.029,.09+lift))
            endpos=limb('Thigh.'+s,'Shin.'+s,origin,target,Vector((sg*.19 if low else 0,-1,0)))
            foot=rig.pose.bones['Foot.'+s];foot.matrix=Matrix.LocRotScale(endpos,Quaternion(Vector((1,0,0)),tilt)@foot.bone.matrix_local.to_quaternion(),Vector((1,1,1)));bpy.context.view_layer.update()
        # Left forearm stays raised and stabilizes the flashlight while the right arm counter-swings.
        shoulder=rig.pose.bones['UpperArm.L'].head.copy()
        leftTarget=Vector((.236,-.247,1.213+dz*.6+(.01*math.sin(phase*2) if moving else .003*math.sin(phase))))
        leftTarget+=Vector((.075*snap,.125*snap,.04*wind+.05*impact*air))
        if running:
            pump=math.cos(phase-.09)
            leftTarget=shoulder+Vector((.093+.026*pump,-.244+.069*pump,-.033-.041*math.cos(phase-.36)-.016*math.cos(phase*2)))
            leftTarget.z-=.46*dz
        if low:leftTarget=shoulder+Vector((.098,-.269+.028*twist,-.065+.008*math.sin(phase)))
        if air or load:leftTarget+=Vector((.059*floatup,-.114*floatup-.077*load,.09*floatup-.075*load))
        wrist=limb('UpperArm.L','Forearm.L',shoulder,leftTarget,Vector((.35,.1,-1)));hand('Hand.L',wrist,'L')
        shoulder=rig.pose.bones['UpperArm.R'].head.copy()
        rightTarget=Vector((-.239,-.068+(.139*math.cos(phase-.33) if moving else 0),.814+dz*.8))
        if attacking:
            ready=ease(0,mark*.49,t)*(1-ease(.74,1,t))
            rightTarget=rightTarget.lerp(Vector((-.23,-.175+.16*wind,1.088-.117*wind)),ready)
            rightTarget=rightTarget.lerp(Vector((.012,-.82,1.32 if strong else 1.255)),snap)
        if arc:
            # Three separate contact arcs. Outside cut, reverse sweep, overhead finish.
            a,b,c={
              'ArcIn':((-.69,-.055,1.24),(-.298,-.77,.994),(.33,-.41,.842)),
              'ArcOut':((.291,-.36,.871),(-.048,-.795,1.006),(-.76,-.17,1.161)),
              'ArcDown':((-.504,-.084,1.604),(-.239,-.866,.976),(-.161,-.53,.722))}[name]
            rightTarget=Vector(curve(t,[(0,*rightTarget),(.245,*a),(mark,*b),(.664,*c),(1,*rightTarget)]))
        if kick:rightTarget=rightTarget.lerp(Vector((-.46,.218,1.016)),fly)
        if stow:rightTarget=rightTarget.lerp(Vector((-.154,-.304,.885)),ease(0,.72,t))
        if air:rightTarget=rightTarget.lerp(Vector((-.335,.206 if leap else -.293,1.024 if leap else 1.288)),floatup)
        if low:rightTarget=shoulder+Vector((-.139,-.23-twist*1.28,-.282+.045*math.cos(phase)*sneak))
        if load:rightTarget+=Vector((-.055,.245 if name=='Load' else -.21,.005))*load
        if name=='Interact':rightTarget=rightTarget.lerp(Vector((-.15,-.35,1.12)),impact)
        if name=='Hit':rightTarget.z+=.06*impact
        if running:
            # Swing about the shoulder. Let the forearm lag and open on the backswing.
            angle=-.214+.683*math.cos(phase+.07)
            fore=1.40+.817*math.cos(phase-.18)
            elbow=shoulder+rig.data.bones['UpperArm.R'].length*Vector((-.351+.045*drive,-math.sin(angle),-math.cos(angle))).normalized()
            wrist=elbow+rig.data.bones['Forearm.R'].length*Vector((.103+.197*drive,-math.sin(fore),-math.cos(fore))).normalized()
            orient('UpperArm.R',shoulder,elbow);orient('Forearm.R',elbow,wrist)
        else:
            wrist=limb('UpperArm.R','Forearm.R',shoulder,rightTarget,Vector((-.21,.85,-.6)))
        hand('Hand.R',wrist,'R')
        for s,sg in [('L',1),('R',-1)]:
            for finger in ['Index','Middle','Ring','Little','Thumb']:
                for j in [1,2]:
                    p=rig.pose.bones[f'{finger}{j}.{s}'];rest=p.bone.matrix_local.to_quaternion()
                    curl=['Index','Middle','Ring','Little','Thumb'].index(finger)
                    angles=[1.14,1.5] if s=='L' else ([1.34,1.68] if attacking else [1.19,1.49] if running else [.21+.103*curl,.33+.101*curl])
                    delta=Quaternion(Vector((0,-1,0)),angles[j-1])
                    if finger=='Thumb':delta=Quaternion(Vector((0,-1,0)),.26)@Quaternion(Vector((1,0,0)),-.18)
                    if finger=='Thumb' and (attacking or running) and s=='R':
                        delta=Quaternion(Vector((-.65,0,-.76)).normalized(),-1.12)@Quaternion(Vector((0,-1,0)),.29)
                    if attacking and s=='R' and finger!='Thumb' and j==1:
                        delta=Quaternion(Vector((.76,0,-.65)),(1.5-curl)*.107)@delta
                    p.rotation_quaternion=rest.inverted()@delta@rest
        for p in rig.pose.bones:
            if p.name.startswith('Hair_'):
                j=int(p.name[-1]);amp=(.014 if name in ('Idle','Crouch') else .024 if name in ('Walk','Sneak') else .04)
                sg=1 if '_L' in p.name else -1
                follow=phase-j*.36+sg*.25
                sway=amp*(j/5)*math.sin(follow)
                lift=(.074 if running else .017 if moving else .007)+amp*.54*math.sin(2*phase-j*.40)+.089*floatup+.046*load
                p.rotation_quaternion=Quaternion(Vector((1,0,0)),lift)@Quaternion(Vector((0,0,1)),sway)
            p.keyframe_insert('rotation_quaternion',frame=f,group=p.name);p.keyframe_insert('location',frame=f,group=p.name)
    track=rig.animation_data.nla_tracks.new();track.name=name;track.strips.new(name,1,action);track.mute=True
scene.render.fps=60;scene.frame_start=1;scene.frame_end=121;rig.animation_data.action=actions[0];scene.frame_set(1)
os.makedirs(ROOT+'/Assets/Game/Art/Rodin',exist_ok=True)
# Only this rig's actions are export candidates. Other workshop actions remain saved intact.
others=[]
for a in bpy.data.actions:
    if a not in actions:
        others.append((a,a.use_fake_user));a.use_fake_user=False
bpy.ops.object.select_all(action='DESELECT')
for o in scene.objects:
    if o.type in ['ARMATURE','MESH']:o.select_set(True)
bpy.context.view_layer.objects.active=rig
# NLA strips are the explicit selected export takes, preventing unrelated actions from leaking in.
rig.animation_data.action=None
for tr in rig.animation_data.nla_tracks:tr.mute=False
bpy.ops.export_scene.fbx(filepath=ROOT+'/Assets/Game/Art/Rodin/Horora_Twins.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y')
for tr in rig.animation_data.nla_tracks:tr.mute=True
rig.animation_data.action=actions[0];scene.frame_set(1)
for a,fake in others:a.use_fake_user=fake
for o in scene.objects:
    if o.type=='MESH':
        for mat in o.data.materials:
            if mat and mat.node_tree:
                for node in mat.node_tree.nodes:
                    if node.type=='TEX_IMAGE' and node.image and not node.image.packed_file:node.image.pack()
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Rodin/Horora_Twins.blend',copy=True,compress=True)
print('Twins exported',len(actions),'actions at 60fps')
