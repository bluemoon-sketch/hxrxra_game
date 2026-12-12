import bpy,json
from mathutils import Vector
m=next(o.data for o in bpy.data.scenes['Horora_Rig_Workshop'].objects if o.type=='MESH')
parent=list(range(len(m.vertices)))
def root(i):
    while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
    return i
for e in m.edges:parent[root(e.vertices[0])]=root(e.vertices[1])
islands={}
for v in m.vertices:islands.setdefault(root(v.index),[]).append(v.co)
result=[]
for pts in sorted(islands.values(),key=len,reverse=True)[:70]:
    result.append({'n':len(pts),'min':[round(min(p[i] for p in pts),4) for i in range(3)],'max':[round(max(p[i] for p in pts),4) for i in range(3)]})
open('C:/Repos/hxrxra_game/Logs/mesh-islands.json','w').write(json.dumps(result,indent=2));print(json.dumps(result))
