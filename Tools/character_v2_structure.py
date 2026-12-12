"""V2: semantic hair mesh separation, dedicated chains, corrected arm pivots and finger rig.
Original vertex positions/UVs are preserved; v1 remains in its own scene/file.
"""
import bpy,numpy as np,math,os,json
from mathutils import Vector
ROOT='C:/Repos/hxrxra_game'
previous=bpy.data.scenes.get('Horora_V2_Workshop')
if previous:
    for obj in list(previous.objects):bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.scenes.remove(previous)
old=bpy.data.scenes['Horora_Rig_Workshop'];srcmesh=next(o for o in old.objects if o.type=='MESH');srcrig=next(o for o in old.objects if o.type=='ARMATURE')
scene=bpy.data.scenes.new('Horora_V2_Workshop');bpy.context.window.scene=scene
rig=srcrig.copy();rig.data=srcrig.data.copy();rig.name='Horora_V2_Rig';rig.animation_data_clear();scene.collection.objects.link(rig);rig.data.pose_position='REST'
mesh=srcmesh.copy();mesh.data=srcmesh.data.copy();mesh.name='Horora_Body';scene.collection.objects.link(mesh);mesh.parent=rig
mesh.modifiers.clear();mesh.vertex_groups.clear()
for p in rig.pose.bones:p.rotation_mode='QUATERNION';p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0);p.scale=(1,1,1)
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
for b in list(rig.data.edit_bones):
    if b.name.startswith('Hair_'):rig.data.edit_bones.remove(b)
def bone(name,h,t,parent):
    b=rig.data.edit_bones.get(name) or rig.data.edit_bones.new(name);b.head=h;b.tail=t
    if parent:b.parent=rig.data.edit_bones[parent]
    return b
fingerpaths={
 'Index':[(.705,-.043,1.327),(.741,-.048,1.329),(.766,-.05,1.33),(.784,-.05,1.33)],
 'Middle':[(.708,-.044,1.309),(.746,-.05,1.307),(.772,-.05,1.303),(.789,-.05,1.3)],
 'Ring':[(.703,-.044,1.289),(.737,-.05,1.282),(.759,-.05,1.275),(.775,-.05,1.272)],
 'Little':[(.69,-.043,1.276),(.718,-.05,1.265),(.738,-.05,1.26),(.752,-.05,1.258)],
 'Thumb':[(.668,-.04,1.329),(.69,-.039,1.345),(.709,-.04,1.36),(.724,-.04,1.369)]}
for s,sg in [('L',1),('R',-1)]:
    bone('UpperArm.'+s,(sg*.155,-.025,1.285),(sg*.405,-.035,1.305),'Chest')
    bone('Forearm.'+s,(sg*.405,-.035,1.305),(sg*.642,-.039,1.31),'UpperArm.'+s)
    bone('Hand.'+s,(sg*.642,-.039,1.31),(sg*.709,-.044,1.306),'Forearm.'+s)
    for finger,path in fingerpaths.items():
        for i in range(3):bone(f'{finger}{i+1}.{s}',(sg*path[i][0],*path[i][1:]),(sg*path[i+1][0],*path[i+1][1:]),'Hand.'+s if i==0 else f'{finger}{i}.{s}')
hairdefs={'Back_C':(0,.15),'Back_L':(.14,.12),'Back_R':(-.14,.12),'Side_L':(.24,.025),'Side_R':(-.24,.025),'Front_L':(.17,-.13),'Front_R':(-.17,-.13)}
for key,(x,y) in hairdefs.items():
    for i,(top,bot) in enumerate([(1.43,1.18),(1.18,.94),(.94,.68)]):bone('Hair_'+key+'_'+str(i+1),(x,y,top),(x,y,bot),'Head' if i==0 else 'Hair_'+key+'_'+str(i))
bone('TorchGrip',(.724,-.067,1.295),(.724,-.067,1.40),'Hand.L')
bone('TorchLens',(.724,-.067,1.405),(.724,-.067,1.44),'TorchGrip')
bone('TorchAim',(.724,-.067,1.50),(.724,-.067,1.53),'TorchGrip')
bpy.ops.object.mode_set(mode='OBJECT')
# Classify polygons rather than allowing arm weights to drag long hair inward.
img=bpy.data.images.load(ROOT+'/Assets/Horora/Source/shaded.png',check_existing=True);w,h=img.size
pixels=np.empty(w*h*4,np.float32);img.pixels.foreach_get(pixels);pixels=pixels.reshape(h,w,4)
uv=mesh.data.uv_layers.active.data
labels=[]
for p in mesh.data.polygons:
    pos=p.center if p.center.length else sum((mesh.data.vertices[i].co for i in p.vertices),Vector())/len(p.vertices)
    x,y,z=pos;cols=[]
    for li in p.loop_indices:
        u,v=uv[li].uv;cols.append(pixels[min(h-1,max(0,int(v*h))),min(w-1,max(0,int(u*w))),:3])
    r,g,b=np.mean(cols,axis=0)
    pink=r>.07 and r>g*1.38 and g>r*.16 and b>r*.35
    hair=pink and abs(x)<.40 and z>.57 and (z>1.37 or y>.035 or abs(x)>.13)
    if not hair or z>1.45:labels.append('Body');continue
    s='L' if x>=0 else 'R'
    key=('Back_C' if abs(x)<.075 else 'Back_'+s) if y>.07 else ('Front_'+s if y<-.055 else 'Side_'+s)
    labels.append(key)
# Reject tiny pink skin/shirt islands; long locks have significant vertical extent.
parent=list(range(len(labels)))
def find(i):
    while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
    return i
edgefaces={}
for p in mesh.data.polygons:
    if labels[p.index]=='Body':continue
    for edge in p.edge_keys:
        if edge in edgefaces:parent[find(p.index)]=find(edgefaces[edge])
        else:edgefaces[edge]=p.index
components={}
for i,label in enumerate(labels):
    if label!='Body':components.setdefault(find(i),[]).append(i)
for ids in components.values():
    zs=[mesh.data.polygons[i].center.z for i in ids]
    if len(ids)<100 or max(zs)-min(zs)<.12:
        for i in ids:labels[i]='Body'
# Fill small enclosed non-hair islands. Texture shadows are still part of a lock;
# leaving these triangles on the torso tears the surface during locomotion.
neighbors=[set() for _ in labels];edgefaces={}
for p in mesh.data.polygons:
    for edge in p.edge_keys:
        if edge in edgefaces:
            other=edgefaces[edge];neighbors[p.index].add(other);neighbors[other].add(p.index)
        else:edgefaces[edge]=p.index
visited=set()
for start,label in enumerate(labels):
    if label!='Body' or start in visited:continue
    stack=[start];visited.add(start);island=[];boundary=[]
    while stack:
        i=stack.pop();island.append(i)
        for j in neighbors[i]:
            if labels[j]!='Body':boundary.append(labels[j])
            elif j not in visited:visited.add(j);stack.append(j)
    if boundary and len(island)<1500:
        key=max(set(boundary),key=boundary.count)
        for i in island:labels[i]=key
# Keep scalp with the head. Long locks become physically disconnected meshes with original UVs.
mesh.data.update()
parts=[];allfaces=list(mesh.data.polygons);origuv=[[tuple(uv[li].uv) for li in p.loop_indices] for p in allfaces]
coords=[v.co.copy() for v in mesh.data.vertices]
for key in ['Body']+list(hairdefs):
    indices=[i for i,l in enumerate(labels) if l==key];used=sorted(set(vi for i in indices for vi in allfaces[i].vertices));remap={v:i for i,v in enumerate(used)}
    data=bpy.data.meshes.new('Horora_'+key);data.from_pydata([coords[i] for i in used],[],[[remap[v] for v in allfaces[i].vertices] for i in indices]);data.update()
    uvs=data.uv_layers.new(name='UVMap')
    for poly,oldi in zip(data.polygons,indices):
        poly.use_smooth=True
        for li,uvvalue in zip(poly.loop_indices,origuv[oldi]):uvs.data[li].uv=uvvalue
    obj=bpy.data.objects.new('Horora_'+key,data);scene.collection.objects.link(obj);obj.parent=rig;data.materials.append(srcmesh.data.materials[0]);parts.append(obj)
    for b in rig.data.bones:obj.vertex_groups.new(name=b.name)
    mod=obj.modifiers.new('Skin','ARMATURE');mod.object=rig
    def assign(vi,weights):
        total=sum(weights.values())
        for n,val in weights.items():
            if val>0:obj.vertex_groups[n].add([vi],val/total,'REPLACE')
    def dist(p,a,b):
        d=b-a;return (p-(a+max(0,min(1,(p-a).dot(d)/d.length_squared))*d)).length
    for v in data.vertices:
        x,y,z=v.co;s='L' if x>=0 else 'R';ax=abs(x)
        if key!='Body':
            # Only arc-length-adjacent bones within this lock can influence it.
            centers=[1.39,1.18,.94,.68];names=['Head']+['Hair_'+key+'_'+str(j) for j in [1,2,3]]
            if z>=centers[0]:weights={'Head':1}
            elif z<=centers[-1]:weights={names[-1]:1}
            else:
                j=next(i for i in range(3) if centers[i]>=z>=centers[i+1]);t=(centers[j]-z)/(centers[j]-centers[j+1]);t=t*t*(3-2*t);weights={names[j]:1-t,names[j+1]:t}
            assign(v.index,weights);continue
        if ax>.642 and z>1.24:
            if ax<.710 and not (z>1.337 and ax>.675):assign(v.index,{'Hand.'+s:1});continue
            names=['Hand.'+s]+[f'{finger}{j}.{s}' for finger in fingerpaths for j in [1,2,3]]
            # Prevent a nearby lower finger from influencing the raised thumb.
            if z>1.335:names=['Hand.'+s]+[f'Thumb{j}.{s}' for j in [1,2,3]]
            ds=sorted((dist(v.co,rig.data.bones[n].head_local,rig.data.bones[n].tail_local),n) for n in names)[:2]
            assign(v.index,{n:1/(d+.002)**5 for d,n in ds});continue
        if z>1.38:names=['Head']
        elif ax>.2 and z>1.06:names=['UpperArm.'+s,'Forearm.'+s,'Hand.'+s,'Chest']
        elif z<.49:names=['Shin.'+s,'Foot.'+s,'Thigh.'+s]
        elif z<.84:
            # Bare thigh vertices must follow the femur; cloth remains on the pelvis.
            skin=(ax<.19 and y<.08)
            names=['Thigh.'+s,'Hips'] if skin else ['Hips']
        else:names=['Hips','Spine','Chest','Neck','Head']
        ds=sorted((dist(v.co,rig.data.bones[n].head_local,rig.data.bones[n].tail_local),n) for n in names)[:2]
        assign(v.index,{n:1/(d+.015)**4 for d,n in ds})
bpy.data.objects.remove(mesh,do_unlink=True)
# A correctly sized flashlight is modeled in its grip pose and skinned to a dedicated socket.
material=bpy.data.materials.new('Torch_Dark');material.diffuse_color=(.045,.06,.07,1);material.use_nodes=True
next(n for n in material.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=material.diffuse_color
lampmat=bpy.data.materials.new('Torch_Lens');lampmat.diffuse_color=(.85,.85,.65,1);lampmat.use_nodes=True
next(n for n in lampmat.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=lampmat.diffuse_color
torch=[]
for name,z,depth,radius,mat in [('Grip',1.29,.11,.014,material),('Head',1.365,.055,.023,material),('Lens',1.396,.008,.02,lampmat)]:
    bpy.ops.mesh.primitive_cylinder_add(vertices=20,radius=radius,depth=depth,location=(.724,-.067,z));o=bpy.context.object;o.name='Torch_'+name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);o.data.materials.append(mat);o.parent=rig;o.vertex_groups.new(name='TorchGrip').add(range(len(o.data.vertices)),1,'REPLACE');mod=o.modifiers.new('Grip skin','ARMATURE');mod.object=rig;torch.append(o)
rig.data.pose_position='POSE';rig.show_in_front=True
report={o.name:{'vertices':len(o.data.vertices),'faces':len(o.data.polygons)} for o in parts};print(json.dumps(report))
open(ROOT+'/Logs/character-v2-structure.json','w').write(json.dumps(report,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Horora_Character_V2.blend')
