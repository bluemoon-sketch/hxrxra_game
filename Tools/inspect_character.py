import bpy, json
from mathutils import Vector
old = list(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath='C:/Repos/hxrxra_game/Assets/Horora/Source/base_basic_shaded.fbx')
objs = [o for o in bpy.data.objects if o not in old]
out=[]
for o in objs:
    if o.type=='MESH':
        pts=[o.matrix_world@Vector(c) for c in o.bound_box]
        out.append(dict(name=o.name,vertices=len(o.data.vertices),dimensions=list(o.dimensions),min=[min(v[i] for v in pts) for i in range(3)],max=[max(v[i] for v in pts) for i in range(3)],materials=[m.name for m in o.data.materials]))
print(json.dumps(out))
for o in objs: bpy.data.objects.remove(o,do_unlink=True)
