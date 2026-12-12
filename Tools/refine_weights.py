import bpy,numpy as np,json
from mathutils import Vector
scene=bpy.data.scenes['Horora_Rig_Workshop'];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE');mesh=next(o for o in scene.objects if o.type=='MESH')
bones={b.name:(b.head_local.copy(),b.tail_local.copy()) for b in rig.data.bones}
ROOT='C:/Repos/hxrxra_game'
for group in mesh.vertex_groups:group.remove(range(len(mesh.data.vertices)))
source=open(ROOT+'/Tools/build_character.py',encoding='utf-8').read()
section=source[source.index("img=bpy.data.images.load"):source.index('mesh.parent=rig')]
section=section.replace('r>g*1.22 and g>r*.25','r>g*1.5 and g>r*.2').replace('abs(x)<.36','abs(x)<.45')
exec(section)
# Blend abrupt region boundaries over mesh adjacency, excluding the rigid face.
n=len(mesh.data.vertices);ng=len(mesh.vertex_groups);weights=np.zeros((n,ng),np.float32)
for v in mesh.data.vertices:
    for g in v.groups:weights[v.index,g.group]=g.weight
edges=np.array([list(e.vertices) for e in mesh.data.edges]);a=edges[:,0];b=edges[:,1];degree=np.bincount(np.concatenate([a,b]),minlength=n).astype(np.float32)
for iteration in range(5):
    accum=np.zeros_like(weights);np.add.at(accum,a,weights[b]);np.add.at(accum,b,weights[a]);weights=weights*.65+accum/np.maximum(degree[:,None],1)*.35
for v in mesh.data.vertices:
    # The entire facial surface stays rigid. No face morph or geometry editing.
    if v.co.z>1.4 and v.co.y<.035:
        weights[v.index]=0;weights[v.index,mesh.vertex_groups['Head'].index]=1
    indices=np.argsort(weights[v.index])[-4:];vals=weights[v.index,indices];total=sum(vals)
    for old in list(v.groups):mesh.vertex_groups[old.group].remove([v.index])
    for idx,val in zip(indices,vals):
        if val>.0001:mesh.vertex_groups[int(idx)].add([v.index],float(val/total),'REPLACE')
print('Weights refined. Hair candidates',hair_count)
exec(compile(open(ROOT+'/Tools/refine_character.py',encoding='utf-8').read(),'<refine>','exec'))
