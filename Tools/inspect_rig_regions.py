import bpy,json
scene=bpy.data.scenes['Horora_Rig_Workshop'];mesh=next(o for o in scene.objects if o.type=='MESH')
parents=list(range(len(mesh.data.vertices)))
def find(a):
    while parents[a]!=a:parents[a]=parents[parents[a]];a=parents[a]
    return a
for e in mesh.data.edges:
    a,b=e.vertices;parents[find(a)]=find(b)
groups={}
for v in mesh.data.vertices:groups.setdefault(find(v.index),[]).append(v.index)
out=[]
for ids in groups.values():
    if len(ids)<100:continue
    out.append({'n':len(ids),'min':[round(min(mesh.data.vertices[v].co[i] for v in ids),3) for i in range(3)],'max':[round(max(mesh.data.vertices[v].co[i] for v in ids),3) for i in range(3)]})
print(json.dumps(sorted(out,key=lambda v:-v['n'])[:35]))
for n in ['UpperArm.L','UpperArm.R']:
    print(n, list(bpy.data.objects['Horora_Rig'].data.bones[n].matrix_local.to_quaternion()))
