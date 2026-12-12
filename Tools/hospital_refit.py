"""Offline mesh edits to the Rodin hospital fixtures, in Blender metres."""
import math
from pathlib import Path
import bpy, bmesh
from mathutils import Vector
from math import exp, sin

ART = Path(__file__).resolve().parents[1] / 'Assets/Game/Art/Hospital'

def ease(lo,hi,v):
    u=max(0,min(1,(v-lo)/(hi-lo)))
    return u*u*(3-2*u)

def ramp(v,anchors):
    for (a,b),(c,d) in zip(anchors,anchors[1:]):
        if a<=v<=c:return b+(v-a)/(c-a)*(d-b)
    return v

def tint(mesh):
    layer=mesh.color_attributes.new(name="Finish",type='FLOAT_COLOR',domain='POINT')
    for c in layer.data:c.color=(1,1,1,1)
    return layer.data

def restroom_plate(mesh,women):
    """Keep the Rodin face, rim and fasteners. Cut off the extra side inscriptions."""
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000003)
    uv=bm.loops.layers.uv.active
    def split(point,axis,cut=False):
        normal=Vector();normal[axis]=1
        origin=Vector();origin[axis]=point
        bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
            plane_co=origin,plane_no=normal,dist=1e-7,clear_inner=cut)
    depth=.018 if women else .0001
    split(depth,1,True)
    # Isolated patches of the original enamel away from the border and symbol.
    enamel=(.42879,.29641) if women else (.83977,.44553)
    def coat(face):
        for loop in face.loops:
            x,y,z=loop.vert.co
            loop[uv].uv=(enamel[0]+(z-.18)*.068,enamel[1]+x*.06)
    trim=[e for e in bm.edges if e.is_boundary and all(abs(v.co.y-depth)<.000002 for v in e.verts)]
    assert trim
    extrusion=bmesh.ops.extrude_edge_only(bm,edges=trim)['geom']
    for element in extrusion:
        if isinstance(element,bmesh.types.BMVert):element.co.y=-.034
        if isinstance(element,bmesh.types.BMFace):coat(element)
    # Rear edge is tucked into the plaster. Leave the colored return visible.
    for v in bm.verts:
        if v.co.y>=depth-.000002:
            v.co.y=(.001+(v.co.y-.0196)) if women else -.007+v.co.y*.55
    if women:
        # Flatten the old relief and restore the red background in its entirety.
        for edge in [-.091,.091]:split(edge,0)
        for edge in [.044,.312]:split(edge,2)
        center=[f for f in bm.faces if abs(f.calc_center_median().x)<.091
                and .044<f.calc_center_median().z<.312 and f.calc_center_median().y>-.004]
        bmesh.ops.delete(bm,geom=center,context='FACES')
        edges=[e for e in bm.edges if e.is_boundary and all(abs(v.co.x)<.09101 and
               .04399<v.co.z<.31201 and v.co.y>-.004 for v in e.verts)]
        for e in edges:
            for v in e.verts:v.co.y=.001
        cap=bmesh.ops.holes_fill(bm,edges=edges,sides=0)['faces']
        assert cap
        for face in cap:coat(face)
        bm.normal_update()
        bmesh.ops.triangulate(bm,faces=cap,ngon_method='EAR_CLIP')
        # Half profile traced in mm. One continuous silhouette with open gaps
        # under the arms and a horizontal hem that meets two separated legs.
        half=[(0,260),(25,260),(30,259),(34,256),(37,252),(39,247),
              (56,185),(56,181),(54,177),(50,175),(46,175),(42,177),
              (40,181),(28,227),(26,229),(22,229),(20,227),(20,225),
              (42,145),(42,142),(40,139),(37,138),(22,138),(22,68),
              (21,64),(18,61),(14,59),(11,59),(7,61),(5,64),(4,68),
              (4,135),(2,137),(0,138)]
        body=half+[(-x,z) for x,z in half[-2:0:-1]]
        head=[(22*math.sin(i*math.tau/48),288+22*math.cos(i*math.tau/48)) for i in range(48)]
        for contour in [body,head]:
            front,back=[[bm.verts.new((x*.001,y,z*.001)) for x,z in contour] for y in (.004,.0006)]
            faces=[bm.faces.new(front),bm.faces.new(back[::-1])]
            for j in range(len(front)):
                faces.append(bm.faces.new((front[j],front[j-1],back[j-1],back[j])))
            for f in faces:
                for loop in f.loops:
                    x,y,z=loop.vert.co
                    loop[uv].uv=(.47325+x*.035,.21203+(z-.18)*.02)
            bm.normal_update()
            bmesh.ops.triangulate(bm,faces=faces[:2],ngon_method='EAR_CLIP')
    bm.normal_update()
    bm.to_mesh(mesh);bm.free()
    if mesh.has_custom_normals:mesh.normals_split_custom_set([(0,0,0)]*len(mesh.loops))

def clear_scale(mesh):
    # The scale and two bottles were fused to the Rodin worktop. Trim just that
    # island; its replacements have their own pivots and undistorted proportions.
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000002)
    h=1.0175
    def on_top(p):return .04<p.x<.91 and -.255<p.y<.29
    cut=bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
        plane_co=(0,0,h),plane_no=(0,0,1),dist=1e-7)
    edges=[e for e in cut['geom_cut'] if isinstance(e,bmesh.types.BMEdge)
           and all(on_top(v.co) for v in e.verts)]
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.z>h+.000001 and on_top(v.co)],context='VERTS')
    patches=bmesh.ops.holes_fill(bm,edges=[e for e in edges if e.is_valid and e.is_boundary],sides=0)['faces']
    assert patches
    uv=bm.loops.layers.uv.active
    # Reuse a clean section of the original metal top. The old atlas bakes
    # dark contact shadows and reflections of the removed bottles into it.
    for f in bm.faces:
        p=f.calc_center_median()
        if not (.02<p.x<1.02 and -.31<p.y<.31 and 1.008<p.z<1.018):continue
        for l in f.loops:
            x,y,z=l.vert.co
            l[uv].uv=(.129+(x-.5)*.064+y*.036,.124-(x-.5)*.026+y*.066)
    bmesh.ops.triangulate(bm,faces=patches)
    bm.normal_update()
    bm.to_mesh(mesh);bm.free()
    face_normals(mesh,2,1.016)

def face_normals(mesh,axis,plane):
    # Keep rolled edges, vents, pulls and seams smooth, but don't interpolate
    # their bevel normals across the long triangles in the adjoining flat sheet.
    mesh.update()
    normals=[n.vector.copy() for n in mesh.corner_normals]
    normal=Vector();normal[axis]=1
    for f in mesh.polygons:
        if f.normal[axis]<.97 or abs(f.center[axis]-plane)>.002:continue
        for i in f.loop_indices:normals[i]=normal
    mesh.normals_split_custom_set(normals)

def fixture(name,obj):
    mesh=obj.data
    if name=='Compound':
        for v in mesh.vertices:
            x,y,z=v.co
            if z<1.015 or y<-.265 or abs(x)<.17:continue
            # Restore the mortar's depth without stretching the adjacent jars.
            mortar=x<0
            if not mortar:continue
            u=ease(1.015,1.047,z)*ease(-.265,-.17,y)*ease(.17,.32,abs(x))
            v.co.x-=u*.26*(x+.555)
            v.co.y+=u*.39*(y-.064)
        clear_scale(mesh)
    elif name=='IVStand':
        # Rotate the whole hanging assembly into the plane of the crossbar.
        # The existing loop straddles the free tip; keep the tube with the bag.
        for v in mesh.vertices:
            x,y,z=v.co
            if y<-.05 and z>.5:
                v.co=(-y-.077,x-.007,z+.169)
    elif name=='Waste':
        # Correct the original oval sections, keeping the folds of the liner.
        for v in mesh.vertices:
            x,y,z=v.co
            x+=.005
            y=(y+.002)*.915
            r=math.hypot(x,y)
            rim=ease(.415,.455,z)
            radius=(.151+.042*z)+.011*rim
            factor=radius/(.10+.034*z+.013*rim)
            if r>.001:
                factor*=1-.33*rim*(r-.13)/r
            v.co=(x*factor,y*factor,z*1.13)
    elif name in ('WomenPlate','MenPlate'):
        restroom_plate(mesh,name=='WomenPlate')
    elif name=='DrugShelf':
        # Art-directed bottle sizes, necks, labels and cap finishes in the front row.
        paint=tint(mesh)
        recipes=[
          (.79,.93,(.49,.70,.61),(.31,.47,.35)),
          (1.04,.81,(.55,.71,.90),(.31,.39,.59)),
          (.87,1.18,(1,.62,.46),(.64,.27,.20)),
          (.70,.88,(.79,.64,.36),(.74,.53,.27)),
          (.94,.81,(.67,.65,.63),(.25,.26,.27))]
        centers=[-.794,-.59,-.39,-.218,-.065,.09,.235,.406,.606,.806]
        for v in mesh.vertices:
            x,y,z=v.co
            if not (1.541<z<1.79 and y>.054 and abs(x)<.9):continue
            j=min(range(10),key=lambda j:abs(centers[j]-x))
            k=[0,2,-1,4,1,3,-1,2,1,0][j]
            if k<0:continue
            height,neck,label,cap=recipes[k]
            top=1.746 if j in (3,4,5) else 1.772
            t=(z-1.541)/(top-1.541)
            u=ease(0,.13,t)*ease(.054,.095,y)
            v.co.z+=(z-1.541)*(height-1)*u
            v.co.x+=(x-centers[j])*(neck-1)*ease(.63,.9,t)*u
            paint[v.index].color=(*[1+u*(c-1) for c in (cap if t>.77 else label)],1)
    mesh.update()

def variant(family,mesh,k):
    paint=tint(mesh)
    for v in mesh.vertices:
        x,y,z=v.co
        if family=='WardBed':
            # Keep rails, wheels and mattress corners aligned to the common collider.
            fabric=ease(.583,.65,z)*ease(.473,.385,abs(x))*ease(.975,.925,abs(y))
            if not fabric:continue
            pillow=ease(-.34,-.52,y)
            fold=exp(-((y+.074)/.29)**2)
            if k==0: # duvet pulled towards the head
                dy=ramp(y,[(-.92,-.92),(-.48,-.54),(-.12,-.39),(.84,.84)])-y
                dz=.034*fold+.029*pillow
                shade=(.52,.74,.93)
            elif k==1: # foot-end gather with a raised roll
                dy=ramp(y,[(-.42,-.42),(-.12,.33),(.93,.93)])-y
                dz=.09*fold+.021*sin(29*y+4*x)*ease(-.18,.03,y)-.037*pillow
                shade=(.98,.76,.51)
            else: # blanket pulled diagonally to one side, pillow askew
                dy=fold*(.16+.54*x)+.17*x*pillow
                dz=.066*exp(-((x-.27*y+.06)/.16)**2)*ease(-.27,0,y)
                shade=(.66,.61,.76)
            v.co.y+=dy*fabric
            v.co.z+=dz*fabric
            amount=fabric*(1-.72*pillow)
            paint[v.index].color=(*[1+amount*(c-1) for c in shade],1)
        else:
            # Keep the sheet flat. Only vary the vents, pull and painted finish.
            panel=ease(.4,.31,abs(x))
            vent=ease(1.38,1.60,z)*ease(2.01,1.93,z)
            anchors=[(.12,.12),(.48,[.34,.65,.41][k]),(.93,[.85,1.05,.92][k]),
                     (1.28,[1.2,1.4,1.27][k]),(1.62,[1.46,1.73,1.53][k]),(1.9,[1.75,1.92,1.94][k]),(2.012,2.012)]
            v.co.z+=panel*(ramp(z,anchors)-z)
            v.co.x*=1-panel*vent*[.29,.08,.21][k]
            base=[(.75,.84,.98),(.99,.87,.65),(.61,.79,.8)][k]
            wear=ease(.56,.14,z+.054*sin(22*x)+.042*sin(37*x+11*z))*.72
            paint[v.index].color=(*[a*(1-wear)+b*wear for a,b in zip(base,(1,.36,.19))],1)
    if family=='LockerLeaf':face_normals(mesh,1,.37025)
    mesh.update()

def bake_clinic_doors():
    # Width of the viewing pane, bottom and top of frame and kick plate height.
    # The transfer curves are identity at the rails, lock, hinges and perimeter.
    profiles={'B':(.70,1.49,2.055,.354),'C':(1.12,1.675,1.98,.195),
              'D':(.86,1.56,1.953,.438),'E':(1.05,1.457,2.012,.234)}
    for key,(width,low,high,guard) in profiles.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(ART/'ClinicLeaf.fbx'))
        obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
        for v in obj.data.vertices:
            x,y,z=v.co
            side=ease(.427,.395,abs(x))
            if 1.3<z<2.218:
                frame=ease(1.3,1.55,z)*ease(2.218,2.067,z)
                v.co.x+=x*(width-1)*frame*ease(.397,.25,abs(x))
                v.co.z+=side*(ramp(z,[(1.3,1.3),(1.58,low),(2.026,high),(2.218,2.218)])-z)
            elif .025<z<.805:
                v.co.z+=side*(ramp(z,[(.025,.025),(.28,guard),(.805,.805)])-z)
        obj.data.update()
        bpy.ops.export_scene.fbx(filepath=str(ART/('ClinicLeaf'+key+'.fbx')),
            use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')

def bake_variants():
    bake_clinic_doors()
    for family in ['WardBed','LockerLeaf']:
        for k,suffix in enumerate('BCD'):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=str(ART/(family+'.fbx')))
            obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
            variant(family,obj.data,k)
            bpy.ops.export_scene.fbx(filepath=str(ART/(family+suffix+'.fbx')),use_selection=True,
                object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')

if __name__=='__main__':bake_variants()
