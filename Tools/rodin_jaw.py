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

def round_tip(x,y,z):
    """Blend the underside into a shallow, centered arc below the lip."""
    def ramp(t):
        t=max(0.,min(1.,t))
        return t*t*(3-2*t)
    if not (1.338<z<1.365 and -.097<y<-.043 and abs(x)<.044):return z
    w=ramp((.044-abs(x))/.016)*ramp((1.365-z)/.012)
    # The jaw sweeps back toward the ears. Follow that curve in depth
    # so the profile retains its slope as the head turns.
    depth=y+.075-10*x*x
    w*=ramp((.021-abs(depth))/.012)
    target=1.3479+6.15*x*x+24*depth*depth
    return z+.91*w*.005*math.tanh((target-z)/.005)

data=bpy.data.scenes['Rodin_Game'].objects['Twins_Body'].data
refine(data)
if not data.get('rounded_tip'):
    for v in data.vertices:
        x,y,z=v.co
        if 1.338<z<1.365:
            v.co.z=round_tip(x,y,z)
    data['rounded_tip']=True
    data.update()
