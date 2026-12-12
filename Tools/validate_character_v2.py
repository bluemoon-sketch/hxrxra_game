"""Blender MCP validation of lock ownership and seamless animation loops."""
import bpy,json
scene=bpy.data.scenes['Horora_V2_Workshop'];bpy.context.window.scene=scene
rig=next(o for o in scene.objects if o.type=='ARMATURE')
report={'hair':{},'loops':{}}
locks=[o for o in scene.objects if o.type=='MESH' and any(o.name.startswith('Horora_'+s) for s in ['Back_','Side_','Front_'])]
assert len(locks)==7
for o in locks:
    key=o.name.replace('Horora_','');allowed={'Head'}|{'Hair_'+key+'_'+str(j) for j in [1,2,3]}
    bad=0;norm=0
    for v in o.data.vertices:
        weights=[g for g in v.groups if g.weight>1e-6]
        bad+=any(o.vertex_groups[g.group].name not in allowed for g in weights)
        norm=max(norm,abs(1-sum(g.weight for g in weights)))
    assert bad==0 and norm<1e-5,(o.name,bad,norm)
    report['hair'][key]={'vertices':len(o.data.vertices),'foreign_influences':bad,'max_normalization_error':norm}
for name in ['Idle','Walk','Run']:
    rig.animation_data.action=bpy.data.actions['V2_'+name]
    start,end=rig.animation_data.action.frame_range
    scene.frame_set(int(start));first={p.name:p.matrix.copy() for p in rig.pose.bones}
    scene.frame_set(int(end));error=max(abs(p.matrix[i][j]-first[p.name][i][j]) for p in rig.pose.bones for i in range(4) for j in range(4))
    assert error<1e-4,(name,error)
    report['loops'][name]={'frames':int(end-start+1),'endpoint_matrix_error':error}
rig.animation_data.action=bpy.data.actions['V2_Idle'];scene.frame_set(1)
report['status']='PASS'
open('C:/Repos/hxrxra_game/Logs/character-v2-validation.json','w').write(json.dumps(report,indent=2));print(json.dumps(report))
