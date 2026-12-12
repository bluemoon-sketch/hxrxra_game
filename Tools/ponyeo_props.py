"""Optional reference accessories. Run from ponyeo.py after FBX export."""
import bpy, math
from mathutils import Vector

def add_props():
    group=bpy.data.collections.new("Ponyeo • Props")
    bpy.context.scene.collection.children.link(group)
    def mat(name,col,metal=0):
        m=bpy.data.materials.new(name)
        m.use_nodes=True
        shader=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        shader.inputs['Base Color'].default_value=(*col,1)
        shader.inputs['Metallic'].default_value=metal
        shader.inputs['Roughness'].default_value=.39
        shader.inputs['Emission Color'].default_value=(*col,1)
        shader.inputs['Emission Strength'].default_value=.72
        m.diffuse_color=(*col,1)
        return m
    shell=mat('Canvas',(.016,.014,.021))
    edge=mat('Piping',(.056,.049,.064))
    deep=mat('Rubber',(.006,.004,.01))
    metal=mat('Brushed nickel',(.36,.33,.39),.87)
    red=mat('Enamel',(.37,.012,.031))
    glass=mat('Glass',(.022,.032,.071),.5)
    def empty(name,loc):
        o=bpy.data.objects.new(name,None)
        group.objects.link(o)
        o.location=loc
        o.empty_display_size=.035
        return o
    def mesh(name,verts,faces,parent,material,radius=0):
        data=bpy.data.meshes.new(name)
        data.from_pydata(verts,[],faces)
        data.update()
        obj=bpy.data.objects.new(name,data)
        group.objects.link(obj)
        obj.parent=parent
        data.materials.append(material)
        if radius:
            bevel=obj.modifiers.new("Roundover",'BEVEL')
            bevel.width=radius
            bevel.segments=3
            obj.modifiers.new("Normals",'WEIGHTED_NORMAL')
        return obj
    def panel(name,parent,outline,y,depth,material,radius=0):
        n=len(outline)
        verts=[(x,y+d,z) for d in (-depth/2,depth/2) for x,z in outline]
        faces=[list(range(n)),list(reversed(range(n,2*n)))]
        faces.extend((i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n))
        return mesh(name,verts,faces,parent,material,radius)
    def rect(x,z,w,h,r):
        return [(x+dx*(w/2-r)+r*math.cos((j+i/5)*math.pi/2),
                 z+dz*(h/2-r)+r*math.sin((j+i/5)*math.pi/2))
                 for j,(dx,dz) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))) for i in range(6)]
    def cord(parent,pts,m,r,closed=False):
        data=bpy.data.curves.new("Trim",'CURVE')
        data.dimensions='3D'
        data.bevel_depth=r
        data.bevel_resolution=2
        spline=data.splines.new('BEZIER')
        spline.bezier_points.add(len(pts)-1)
        for b,p in zip(spline.bezier_points,pts):
            b.co=p
            b.handle_left_type=b.handle_right_type='AUTO'
        spline.use_cyclic_u=closed
        o=bpy.data.objects.new("Trim",data)
        group.objects.link(o)
        o.parent=parent
        data.materials.append(m)
    case=empty('Guitar case',(.515,.022,0))
    widths=[(.07,0),(.116,.01),(.164,.038),(.197,.086),(.21,.14),(.208,.213),(.18,.30),(.156,.353),(.15,.41),(.163,.48),(.16,.536),(.139,.59),(.092,.654),(.082,.71),(.083,1.083),(.078,1.12),(.054,1.151),(.023,1.162)]
    outline=widths+[(-x,z) for x,z in reversed(widths)]
    panel('Gig bag',case,outline,0,.132,shell,.015)
    for y in (-.06,.06,0):
        cord(case,[(x,y,z) for x,z in outline],edge if y else deep,.0036 if y else .005,True)
    panel('Sheet pocket',case,rect(0,.212,.293,.301,.064),-.079,.038,deep,.009)
    panel('Pocket flap',case,rect(0,.213,.275,.284,.058),-.098,.01,shell,.002)
    cord(case,[(-.131,-.103,.289),(-.113,-.103,.305),(0,-.103,.313),(.127,-.103,.30)],edge,.003)
    panel('Zip pull',case,rect(-.112,.288,.012,.036,.005),-.108,.004,metal,.001)
    cord(case,[(.151,0,.39),(.197,0,.413),(.203,0,.522),(.15,0,.55)],deep,.012)
    for x in (-.059,.059):
        cord(case,[(x,.066,.27),(x,.162,.465),(x,.149,.69),(x,.061,.814)],edge,.018)
    for x,z,r,m in [(-.079,.177,.031,red),(.019,.915,.022,metal),(-.009,1.035,.028,red)]:
        star=[(x+math.cos(i*math.pi/5+.31)*r*(.45 if i%2 else 1),
               z+math.sin(i*math.pi/5+.31)*r*(.45 if i%2 else 1)) for i in range(10)]
        panel('Star pin',case,star,-.106 if z<.3 else -.069,.005,m,.001)
    phone=empty('Phone',(-.46,-.05,1.03))
    panel('Chassis',phone,rect(0,0,.077,.157,.011),0,.009,edge,.001)
    panel('Back',phone,rect(0,0,.074,.154,.01),-.0045,.002,deep,.0006)
    panel('Display',phone,rect(0,0,.072,.151,.009),.0046,.001,glass)
    for z in (.061,.041):
        for radius,y,m in [(.009,-.006,edge),(.007,-.007,metal),(.006,-.008,glass)]:
            disk=[(-.022+radius*math.cos(a*math.tau/24),z+radius*math.sin(a*math.tau/24)) for a in range(24)]
            panel('Lens',phone,disk,y,.001,m)
    panel('Power',phone,rect(.038,.022,.002,.018,.001),0,.004,metal)
    group.hide_render=True
    group.hide_viewport=True
    return group
