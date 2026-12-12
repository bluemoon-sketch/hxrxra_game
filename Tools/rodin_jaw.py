"""Round the mandibular arc below the lower lip in the rig's rest space."""
import bpy, math
def refine(data):
    if data.get('chin_arc'):return
    def ramp(v):
        v=max(0,min(v,1))
        return v*v*(3-2*v)
    # Taper to zero before reaching the cheeks, lip and neck.
    for v in data.vertices:
        x,y,z=v.co
        w=ramp((1.370-z)/.020)*ramp((-y-.027)/.039)*ramp((.064-abs(x))/.027)
        if not w:continue
        u=abs(x)/.048
        v.co.z+=w*(.007*math.exp(-u*u*3.0)+.0006)
        v.co.y+=w*.0028*math.exp(-u*u*1.8)
        v.co.x+=w*x*.054
    data.update()
    lay=data.uv_layers.active.data
    for f in data.polygons:
        if f.material_index!=1 or f.center.z>1.399:continue
        for j in f.loop_indices:
            x,y,z=data.vertices[data.loops[j].vertex_index].co
            if z>=1.37:continue
            lay[j].uv=((496+x*925)/992,1-(214-(z-1.433)*973)/1586)
    data['chin_arc']=True
    data.update()
refine(bpy.data.scenes['Rodin_Game'].objects['Twins_Body'].data)
