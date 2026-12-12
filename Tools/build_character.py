"""Blender-authored prototype skeleton, hair chains and baked FBX actions.
Source mesh and its UVs are preserved. This file is reproducible authoring source.
"""
import bpy, math, os, json
from mathutils import Vector
import numpy as np
ROOT='C:/Repos/hxrxra_game'
OUT=ROOT+'/Assets/Game/Art/Character'
os.makedirs(OUT,exist_ok=True)
os.makedirs(ROOT+'/ArtSource',exist_ok=True)
scene=bpy.data.scenes.new('Horora_Rig_Workshop')
bpy.context.window.scene=scene
bpy.ops.import_scene.fbx(filepath=ROOT+'/Assets/Horora/Source/base_basic_shaded.fbx')
mesh=next(o for o in scene.objects if o.type=='MESH'); mesh.name='Horora_Skinned'
bpy.context.view_layer.objects.active=mesh
mesh.select_set(True)
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
scale=1.65/max(v.co.z for v in mesh.data.vertices)
for v in mesh.data.vertices: v.co*=scale
armdata=bpy.data.armatures.new('Horora_Skeleton'); rig=bpy.data.objects.new('Horora_Rig',armdata); scene.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
bones={}
def bone(name,h,t,parent=None):
    b=armdata.edit_bones.new(name); b.head=h; b.tail=t
    if parent: b.parent=armdata.edit_bones[parent]
    bones[name]=(Vector(h),Vector(t))
bone('Root',(0,0,0),(0,0,.15))
bone('Hips',(0,0,.78),(0,0,.94),'Root')
bone('Spine',(0,0,.94),(0,0,1.12),'Hips')
bone('Chest',(0,0,1.12),(0,0,1.29),'Spine')
bone('Neck',(0,0,1.29),(0,0,1.39),'Chest')
bone('Head',(0,0,1.39),(0,0,1.63),'Neck')
for s,sg in [('L',1),('R',-1)]:
    bone('UpperArm.'+s,(sg*.14,0,1.27),(sg*.39,0,1.25),'Chest')
    bone('Forearm.'+s,(sg*.39,0,1.25),(sg*.62,0,1.25),'UpperArm.'+s)
    bone('Hand.'+s,(sg*.62,0,1.25),(sg*.77,0,1.25),'Forearm.'+s)
    bone('Thigh.'+s,(sg*.09,0,.81),(sg*.10,0,.43),'Hips')
    bone('Shin.'+s,(sg*.10,0,.43),(sg*.10,0,.09),'Thigh.'+s)
    bone('Foot.'+s,(sg*.10,0,.09),(sg*.10,-.13,.045),'Shin.'+s)
    for label,y,x in [('Back',.12,.13),('Side',.03,.23),('Front',-.13,.19)]:
        parent='Head'
        for i,(top,bot) in enumerate([(1.46,1.15),(1.15,.85),(.85,.58)]):
            name=f'Hair_{label}_{s}_{i+1}'; bone(name,(sg*x,y,top),(sg*(x+.025),y,bot),parent); parent=name
bpy.ops.object.mode_set(mode='OBJECT')
for name in bones: mesh.vertex_groups.new(name=name)
# Texture samples separate pink locks from skin/ribbon without remeshing the face.
img=bpy.data.images.load(ROOT+'/Assets/Horora/Source/shaded.png',check_existing=True)
w,h=img.size; pix=np.empty(w*h*4,dtype=np.float32); img.pixels.foreach_get(pix); pix=pix.reshape(h,w,4)
uv=mesh.data.uv_layers.active.data
colors=np.zeros((len(mesh.data.vertices),3),np.float32); counts=np.zeros(len(mesh.data.vertices))
for poly in mesh.data.polygons:
    for li in poly.loop_indices:
        vi=mesh.data.loops[li].vertex_index; u,v=uv[li].uv
        colors[vi]+=pix[min(h-1,max(0,int(v*h))),min(w-1,max(0,int(u*w))),:3]; counts[vi]+=1
colors/=np.maximum(counts[:,None],1)
def distance(p,a,b):
    ab=b-a; t=max(0,min(1,(p-a).dot(ab)/ab.length_squared)); return (p-(a+t*ab)).length
hair_count=0
for v in mesh.data.vertices:
    x,y,z=v.co; r,g,b=colors[v.index]; side='L' if x>=0 else 'R'
    hair=(r>g*1.22 and g>r*.25 and b>r*.42 and abs(x)<.36 and z>.55 and (z>1.36 or y>.055 or abs(x)>.135))
    if hair and z<1.48:
        label='Back' if y>.065 else ('Front' if y<-.055 else 'Side')
        names=[f'Hair_{label}_{side}_{i}' for i in (1,2,3)]; hair_count+=1
    elif z>1.38: names=['Head']
    elif abs(x)>.19 and z>1.06: names=['UpperArm.'+side,'Forearm.'+side,'Hand.'+side,'Chest']
    elif z<.48: names=['Shin.'+side,'Foot.'+side,'Thigh.'+side]
    elif z<.84: names=['Hips'] if z>.58 else ['Hips','Thigh.'+side]
    else: names=['Hips','Spine','Chest','Neck','Head']
    ds=sorted([(distance(v.co,*bones[n]),n) for n in names])[:2]
    if len(ds)==1: mesh.vertex_groups[ds[0][1]].add([v.index],1,'REPLACE')
    else:
        weights=[1/(d+.015)**4 for d,n in ds]; total=sum(weights)
        for (_,n),val in zip(ds,weights): mesh.vertex_groups[n].add([v.index],val/total,'REPLACE')
mesh.parent=rig; mod=mesh.modifiers.new('Skin','ARMATURE'); mod.object=rig
mat=bpy.data.materials.new('Horora_Shaded'); mat.use_nodes=True
nodes=mat.node_tree.nodes; nodes.clear(); tex=nodes.new('ShaderNodeTexImage'); tex.image=img
em=nodes.new('ShaderNodeEmission'); out=nodes.new('ShaderNodeOutputMaterial'); mat.node_tree.links.new(tex.outputs['Color'],em.inputs[0]);mat.node_tree.links.new(em.outputs[0],out.inputs[0]); mesh.data.materials.clear();mesh.data.materials.append(mat)
# Every action is authored and sampled in Blender; no Unity procedural bone animation.
specs={'Idle':(60,True),'Walk':(30,True),'Run':(22,True),'Punch':(22,False),'Heavy':(36,False),'Dodge':(22,False),'Interact':(48,False),'Hit':(18,False)}
rig.animation_data_create()
for name,(end,loop) in specs.items():
    action=bpy.data.actions.new(name); rig.animation_data.action=action
    for f in range(1,end+1):
        t=(f-1)/(end-1); cyc=math.sin(t*math.tau); impact=math.sin(t*math.pi)
        for p in rig.pose.bones: p.rotation_mode='XYZ';p.rotation_euler=(0,0,0);p.location=(0,0,0)
        # Local Z lowers T-pose arms; original shoulder axes run laterally.
        rig.pose.bones['UpperArm.L'].rotation_euler.z=-1.18
        rig.pose.bones['UpperArm.R'].rotation_euler.z=1.18
        rig.pose.bones['Forearm.L'].rotation_euler.x=-.12
        rig.pose.bones['Forearm.R'].rotation_euler.x=.12
        rig.pose.bones['Chest'].rotation_euler.x=.018*cyc
        if name in ('Walk','Run'):
            amp=.48 if name=='Walk' else .8
            for s,sg in [('L',1),('R',-1)]:
                rig.pose.bones['Thigh.'+s].rotation_euler.x=sg*amp*cyc
                rig.pose.bones['Shin.'+s].rotation_euler.x=max(0,-sg*cyc)*amp
                rig.pose.bones['UpperArm.'+s].rotation_euler.x=sg*.3*cyc
            rig.pose.bones['Hips'].location.y=.015*abs(cyc)
        if name in ('Punch','Heavy'):
            rig.pose.bones['UpperArm.R'].rotation_euler.z=1.18-1.1*impact
            rig.pose.bones['UpperArm.R'].rotation_euler.x=-1.45*impact
            rig.pose.bones['Forearm.R'].rotation_euler.x=.9*(1-impact)
            rig.pose.bones['Chest'].rotation_euler.y=.35*impact
            if name=='Heavy': rig.pose.bones['UpperArm.L'].rotation_euler.x=-1.3*impact
        if name=='Dodge': rig.pose.bones['Hips'].location.y=-.2*impact;rig.pose.bones['Spine'].rotation_euler.x=.5*impact
        if name=='Interact': rig.pose.bones['UpperArm.R'].rotation_euler.x=-1.1*impact
        if name=='Hit': rig.pose.bones['Spine'].rotation_euler.x=-.25*impact
        for p in rig.pose.bones:
            if p.name.startswith('Hair_'):
                seg=int(p.name[-1]); p.rotation_euler.x=math.sin(t*math.tau-seg*.6)*(.025 if name=='Idle' else .065)*seg
                p.rotation_euler.z=math.cos(t*math.tau-seg*.5)*.015*seg
            p.keyframe_insert('rotation_euler',frame=f,group=p.name);p.keyframe_insert('location',frame=f,group=p.name)
    action.use_fake_user=True
    track=rig.animation_data.nla_tracks.new();track.name=name
    strip=track.strips.new(name,1,action); track.mute=True
rig.animation_data.action=bpy.data.actions['Idle'];scene.frame_start=1;scene.frame_end=60;scene.render.fps=30;scene.frame_set(1)
rig.show_in_front=True
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);mesh.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Horora_Rig.blend')
bpy.ops.export_scene.fbx(filepath=OUT+'/Horora_Rig.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='AUTO')
report={'bones':len(bones),'hair_bones':18,'hair_weighted_vertices':hair_count,'vertices':len(mesh.data.vertices),'actions':list(specs),'height':1.65}
open(ROOT+'/Logs/character-build.json','w').write(json.dumps(report,indent=2));print(report)
