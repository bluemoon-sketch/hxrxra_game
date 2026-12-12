import bpy,json
r=bpy.data.objects['Horora_V2_Rig'];out=[]
for tr in r.animation_data.nla_tracks:
    s=tr.strips[0];out.append({'track':tr.name,'slot':str(s.action_slot),'action':s.action.name,'slots':str(list(s.action.slots))})
print(json.dumps(out))
