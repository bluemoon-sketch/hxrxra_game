"""Blender -b --factory-startup -P Tools/forest_outfit.py (from project root).
Append -- rain to build Rain instead. Each uses its own ArtSource/Rodin/<name> GLBs.
Set FOREST_BLEND to a new .blend path to also save the separate fitted pieces.
Rodin workspace IDs (https://hyper3d.ai/workspace/rodin/):
Cape   14321fb6-765f-456c-a67c-fc40748625b9
Blouse f3cc1739-48be-4be3-afc7-c4de29b12840
Skirt  efa4153b-b5fc-4e38-aaf6-a17dc1245fd6
Boot   8265aa57-c144-492c-b75e-075dfd5b6b77
Coat       f1196aff-ccc6-48c2-9833-6793ea7f43e6
CameraBag  c0a10b9a-5bf2-4687-bd20-64d5d50b2a75
Pleats     85028a85-d324-414d-a51b-a91631712329
Wellie     b1889619-7e71-4e1f-a333-c79661d64ab7
Keep the master, legacy animation clips and gameplay attachments untouched.
"""
import bpy
import bmesh
import numpy as np
import os
import sys
import math
from mathutils import Matrix
from pathlib import Path

rain = '--' in sys.argv and sys.argv[sys.argv.index('--')+1:] == ['rain']
outfit = 'Rain' if rain else 'Forest'
source = Path("ArtSource/Rodin",outfit).resolve()
dest = Path(os.environ.get("FOREST_OUTPUT","Assets/Game/Resources/"+outfit)).resolve()
dest.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.abspath("Assets/Game/Art/Rodin/Horora_Twins.fbx"),use_anim=False)
rig = bpy.data.objects["Twins_Rig"]
rig.data.pose_position = 'REST'
body = bpy.data.objects['Twins_Body']
hands = bpy.data.objects['Skin_L']
bpy.context.view_layer.update()


def keep(o, predicate):
    # Edit in place, preserving the imported loop normals, both UV sets,
    # HairEdge colours and the original hand shape key deltas.
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(o.data)
    uv = bm.loops.layers.uv["LockFlow"]
    drop = [f for f in bm.faces if not predicate(f.calc_center_median(), f, uv)]
    bmesh.ops.delete(bm,geom=drop,context='FACES')
    bmesh.update_edit_mesh(o.data)
    bpy.ops.object.mode_set(mode='OBJECT')


# The sailor collar is in Skin_L together with both hands and the temple hair.
keep(hands, lambda p,f,u: p.z > 1.50 or (p.z > 1.298 and any(l[u].uv.x > 0 for l in f.loops))
     or abs(p.x) > .30 and p.z < .941)
keep(body, lambda p,f,u: p.z > 1.268 or .122 < p.z < .655)

def smooth(a,b,v):
    t=np.clip((v-a)/(b-a),0,1)
    return t*t*(3-2*t)

# Cut a continuous hem before skinning. Classifying uncut triangles by their
# centres left a serrated colour boundary when the upper legs were stretched.
bm=bmesh.new()
bm.from_mesh(body.data)
for height in [.591, *[mm/1000 for mm in range(596,636,3)], .637]:
    region=[v for v in bm.verts if abs(v.co.z-height)<.05]
    edges={e for v in region for e in v.link_edges}
    faces={f for e in edges for f in e.link_faces}
    bmesh.ops.bisect_plane(bm,geom=region+list(edges)+list(faces),plane_co=(0,0,height),
        plane_no=(0,0,1),dist=.000001,clear_outer=height>.636)
rim=[e for e in bm.edges if e.is_boundary and all(abs(v.co.z-.637)<.0001 for v in e.verts)]
bmesh.ops.holes_fill(bm,edges=rim,sides=0)
bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3 and f.calc_center_median().z<.66])
bm.to_mesh(body.data)
bm.free()
body.data.update()

# Extend the original neck through the new collar and continue the cropped
# legs into an opaque lining so lunges never expose open mesh boundaries.
for f in body.data.polygons:
    if 1.26<f.center.z<1.337 and not (.369<body.data.uv_layers.active.data[f.loop_start].uv.x<.47 and body.data.uv_layers.active.data[f.loop_start].uv.y>.86):
        for i in f.loop_indices:
            body.data.uv_layers.active.data[i].uv=(.42,.935)
    if .596<f.center.z<.68:
        for i in f.loop_indices:
            body.data.uv_layers.active.data[i].uv=(.7413,.2073)
for v in body.data.vertices:
    x,y,z=v.co
    if 1.25<z<1.336:
        k=float(smooth(1.336,1.317,z))
        rad=math.hypot(x,y-.018)
        scale=1-k+k*.041/max(rad,.0001)
        v.co=(x*scale,.018+(y-.018)*scale,z-(.054 if rain else .022)*k)
    if .554<z<.69:
        lift=float(smooth(.563,.637,z))
        v.co.z+=.286*lift
        v.co.x=x*(1-.49*lift)+math.copysign(.024*lift,x)
        v.co.y*=1-.50*lift
        # Preserve the knee and ease out toward the wider shorts hem.
        u=float(smooth(.554,.718,v.co.z))
        width=.087-.033*lift
        centre=.090-.024*lift
        cx=centre-.006*u
        v.co.x=math.copysign(cx+(abs(v.co.x)-centre)*(.087+.019*u)/width,x)
        v.co.y*=1+.37*u
        # Distribute flexion below the belt, including the sewn lining.
        hip=float(smooth(.626,.877,v.co.z))
        if z>.563:
            for group in [g.group for g in v.groups]:
                body.vertex_groups[group].remove([v.index])
            body.vertex_groups['Thigh.L' if x>0 else 'Thigh.R'].add([v.index],1-hip,'REPLACE')
            body.vertex_groups['Hips'].add([v.index],hip,'REPLACE')

def sew_lining():
    # The cropped uniform legs were capped independently at the hips.
    # Keep both leg openings and join them into one closed shorts lining.
    bm=bmesh.new()
    bm.from_mesh(body.data)
    hem=.596+.286*float(smooth(.563,.637,.596))
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if hem+.00001<f.calc_center_median().z<1],context='FACES')
    rim=[v for v in bm.verts if abs(v.co.z-hem)<.00001]
    bmesh.ops.remove_doubles(bm,verts=rim,dist=.000001)
    deform=bm.verts.layers.deform.verify()
    uv=bm.loops.layers.uv.active
    pelvis=body.vertex_groups['Hips'].index
    n=48
    middle={}
    sewn=[]
    for sign,side in [(1,'L'),(-1,'R')]:
        bone=body.vertex_groups['Thigh.'+side].index
        edges=[e for e in bm.edges if e.is_boundary and all(
            v.co.x*sign>0 and abs(v.co.z-hem)<.00001 for v in e.verts)]
        old=None
        for h,centre,width,depth,seat,join in [
            (.735,.074,.054,.060,0,0),(.766,.070,.055,.064,.05,0),
            (.792,.066,.056,.066,.19,.12),(.812,.064,.057,.069,.43,.53),
            (.828,.062,.057,.071,.77,1),(.852,0,.113,.069,.95,1),
            (.880,0,.107,.067,1,1),(.925,0,.098,.061,1,1),
            (.947,0,.086,.054,1,1),(.966,0,.044,.032,1,1)]:
            seat+=(1-seat)*float(smooth(.626,.877,h))
            ring={}
            for j in range(-n//4,(3*n//4 if h<=.828 else n//4+1)):
                t=math.tau*j/n
                # Share the inner half of the top loop and the front and
                # rear centre seams, including identical weights on each side.
                common=join==1 and abs(j)>=n//4
                if common and sign<0:
                    ring[j]=middle[h,j]
                    continue
                x=(centre+width*math.cos(t))*(1-join)+max(0,math.cos(t))*(centre+width)*join
                y=depth*math.sin(t)-.003*smooth(.74,.86,h)
                if rain:
                    # Follow the narrower waist of the raincoat's pleated insert.
                    fit=1-.23*float(smooth(.742,.878,h))
                    x*=fit
                    y*=fit
                v=bm.verts.new((0 if common else sign*x,y,h))
                v[deform][pelvis]=1 if common else seat
                if not common and seat<1:v[deform][bone]=1-seat
                ring[j]=v
                if common:middle[h,j]=v
            if not old:
                border=[bm.edges.new((v,w)) for v,w in zip(ring.values(),list(ring.values())[1:]+[ring[-n//4]])]
                assert edges, 'Missing shorts hem'
                sewn.extend(bmesh.ops.bridge_loops(bm,edges=edges+border)['faces'])
            else:
                for j in ring:
                    k=j+1
                    if k not in ring:
                        if h>.828:continue
                        k=-n//4
                    sewn.append(bm.faces.new((old[j],old[k],ring[k],ring[j])))
            old=ring
        sewn.append(bm.faces.new(list(old.values())))
    for face in sewn:
        face.smooth=True
        face.material_index=0
        for loop in face.loops:
            loop[uv].uv=(.7413,.2073)
    bmesh.ops.recalc_face_normals(bm,faces=sewn)
    bmesh.ops.triangulate(bm,faces=sewn)
    assert not any(e.is_boundary for e in bm.edges if all(hem-.00001<v.co.z<1 for v in e.verts))
    bm.to_mesh(body.data)
    bm.free()
    body.data.update()

sew_lining()

def load(name):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.gltf(filepath=str(source/(name+'.glb')),merge_vertices=True)
    o=max((x for x in bpy.context.selected_objects if x.type=='MESH'),key=lambda a:len(a.data.vertices))
    o.name=name
    img=next(n.image for n in o.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE')
    img.filepath_raw=str(dest/(name+'.png'))
    img.file_format='PNG'
    img.save()
    o.data.materials.clear()
    mat=bpy.data.materials.new(name)
    if not mat.node_tree:
        mat.use_nodes=True
    tex=mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image=img
    tex.location=(-440,320)
    bsdf=mat.node_tree.nodes.get("Principled BSDF")
    mat.node_tree.links.new(tex.outputs["Color"],bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value=.77
    if not img.packed_file:
        img.pack()
    o.data.materials.append(mat)
    v=np.array([o.matrix_world@p.co for p in o.data.vertices])
    o.parent=rig
    o.matrix_parent_inverse=Matrix.Identity(4)
    o.matrix_basis=Matrix.Identity(4)
    o.data.uv_layers.active.name='UVMap'
    if o.data.has_custom_normals:
        bpy.context.view_layer.objects.active=o
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    v=(v-v.min(0))/np.ptp(v,axis=0)-[.5,.5,0]
    return o,v.T

pieces=[]
def finish(o,pos,weights):
    coords=np.column_stack(pos).astype(np.float32)
    o.data.vertices.foreach_set('co',coords.ravel())
    if o.name.startswith('Boot.R'):
        o.data.flip_normals()
    groups={n:o.vertex_groups.new(name=n) for n in weights}
    total=sum(weights.values())
    assert np.min(total)>.99
    for name,w in weights.items():
        assert name in rig.data.bones
        for i in np.where(w>.0005)[0]:
            groups[name].add([int(i)],float(w[i]/total[i]),'REPLACE')
    o.data.update()
    pieces.append(o)


def spine(Z):
    up=smooth(1.035,1.155,Z)
    low=1-smooth(.944,1.065,Z)
    return {'Chest':up,'Spine':1-up-low,'Hips':low}

def arms(X,amount,elbow,z):
    weights={n:w*(1-amount) for n,w in spine(z).items()}
    for side,mask in [('L',X>0),('R',X<=0)]:
        weights['UpperArm.'+side]=mask*amount*(1-elbow)
        weights['Forearm.'+side]=mask*amount*elbow
    return weights

# As a knee comes up the cloth beside it hangs down, taking up the
# flare at both edges of the opening. Keep the waistband and back fixed.
def gather(o,X,Y,Z,hem,cloth=1,release=0):
    if not o.data.shape_keys:
        o.shape_key_add(name='Basis')
    for side,sign in [('L',1),('R',-1)]:
        key=o.shape_key_add(name='Gather'+side)
        d=sign*X
        lower=cloth*smooth(.902,hem,Z)*smooth(.093,-.067,Y)
        outer=smooth(.104,.257,d)
        inner=smooth(-.184,-.038,d)*smooth(.098,-.006,d)
        across=X+sign*lower*(.043*inner-.079*outer)
        forward=Y+lower*(.012*smooth(.02,.116,d)-.031*outer)-release
        # Ease the last fold around the knee instead of stretching the side seam.
        drop=.019*lower*smooth(.011,.084,d)*smooth(.217,.125,d)
        # Roll the leading edge back toward the waist as a high knee
        # passes through it. Feather the correction across adjacent pleats.
        roll=cloth*smooth(.886,.699,Z)*smooth(.035,-.073,Y)
        roll*=smooth(-.104,-.013,d)*smooth(.253,.174,d)
        # The kicking leg passes through the centreline. Carry the
        # neighbouring pleat up with it, keeping the outer seam down.
        wrap=cloth*smooth(.921,.728,Z)*smooth(.023,-.067,Y)
        inner=wrap*smooth(-.134,-.059,d)*smooth(.059,-.012,d)
        # Leave space at the opposite side for the planted leg.
        brace=cloth*smooth(.078,-.024,Y)*smooth(.068,.134,-d)*smooth(.82,.716,Z)
        across-=sign*(.044*inner+.021*brace)
        forward+=.019*roll-.139*inner-.018*brace
        drop-=.105*roll+.245*inner
        key.data.foreach_set('co',np.column_stack((across,forward,Z-drop)).astype(np.float32).ravel())

if rain:
    navy=bpy.data.materials.new('Hosiery')
    navy.diffuse_color=(.061,.046,.081,1)
    body.data.materials.append(navy)
    for p in body.data.polygons:
        if p.center.z<.97:p.material_index=2
    for v in body.data.vertices:
        if .14<v.co.z<.38:
            w=float(smooth(.39,.27,v.co.z))
            v.co.x+=w*(math.copysign(.112,v.co.x)-v.co.x)*.32
            v.co.y+=w*(.017-v.co.y)*.27
    # Golden raincoat. Separate the sleeves along the actual gap at the cuffs,
    # then blend into the shoulder without moving the hood with the arm.
    o,(x,y,z)=load('Coat')
    a=abs(x)
    split=np.interp(z,[0,.245,.28,.33,.4,.5,.59,.68,.82,1],
                      [.54,.345,.323,.29,.257,.211,.179,.153,.134,.14])
    band=.009+.055*smooth(.50,.73,z)
    sleeve=smooth(split-band,split+band,a)*smooth(.85,.724,z)*smooth(.222,.255,z)
    sleeve*=smooth(.33,.135,y)
    armX=.119+(a-.147)*.91
    armY=.008+(y-np.interp(z,[.22,.30,.41,.56,.74,.82],[-.263,-.222,-.129,-.043,.004,0]))*.343-.021*smooth(.73,.27,z)
    armZ=1.248+(z-.82)*.71
    # Centre the empty cuffs on the wrist axis instead of the outer flare.
    cuff=smooth(.455,.585,.446*(a-.144)-.895*(z-.82))
    armX+=cuff*(.373+.52*(a-.441)-armX)
    armY+=cuff*(-.011+.211*(y+.187)-armY)
    armZ+=cuff*(.885+.51*(z-.294)-armZ)
    # The scanned cuff opening is oblique and offset toward the front.
    # Centre its oval on the forearm in bind space, fading into the puff.
    along=.65*(armX-.381)-.76*(armZ-.874)
    depth=armY+.010
    radial=.76*(armX-.381)+.65*(armZ-.874)
    rim=(along-.63*depth-.14*radial)/1.19
    across=(depth+.63*along)/1.18+.020
    height=radial+.10*along-.002
    fit=smooth(-.097,-.029,rim)*smooth(.128,.069,np.hypot(across,height))*cuff
    axis=rim-.003
    side=height*.97-.09*axis
    armX+=fit*(.381+.65*axis+.76*side-armX)
    armY+=fit*(-.010+1.16*across-.063*axis-armY)
    armZ+=fit*(.874-.76*axis+.65*side-armZ)
    X=x*(.675+.10*smooth(.35,.74,z))*(1-sleeve)+np.sign(x)*armX*sleeve
    Y=(.003+(y+.03)*.349)*(1-sleeve)+armY*sleeve
    Z=(.692+z*.68)*(1-sleeve)+armZ*sleeve
    hood=smooth(.246,.423,y)*smooth(.699,.798,z)
    Z+=hood*(.025*smooth(.035,.15,a)-.028*smooth(.165,.012,a))*smooth(.98,.735,z)
    Y+=hood*(.012*np.exp(-((a-.061)/.034)**2)-.004*np.exp(-(a/.009)**2))
    def walking(x,y,z):
        slide=smooth(.936,.795,z)*(.056+.222*smooth(.025,-.085,y))
        left=smooth(-.086,.086,x)
        return {'Thigh.L':slide*left,'Thigh.R':slide*(1-left)}
    # At steep hip flexion the thigh swings inward. Unfold the front
    # across the centre line, leaving the back and the resting side still.
    def flex(obj,X,Y,Z,cloth):
        obj.shape_key_add(name='Basis')
        for side,sign in [('L',1),('R',-1)]:
            key=obj.shape_key_add(name='Step'+side)
            d=sign*X
            front=smooth(.057,-.102,Y)*smooth(1.020,.765,Z)*cloth
            over=front*smooth(-.047,.032,d)*(1-.52*smooth(.140,.240,d))
            across=X+.028*sign*over*smooth(.025,.145,d)
            forward=Y-(.204-.130*smooth(.735,.959,Z))*over
            raised=Z+(.263+.046*smooth(.721,.637,Z)-.123*smooth(.745,.99,Z))*over
            key.data.foreach_set('co',np.column_stack((across,forward,raised)).astype(np.float32).ravel())
            # Ease the front of the skirt and the overlapping coat over a
            # travelling knee without lifting the entire hem for each step.
            key=obj.shape_key_add(name='Stride'+side)
            part=smooth(-.092,.021,d)
            rim=smooth(.891,.702,Z)*smooth(.015,-.093,Y)*part*cloth
            push=Y-.086*rim
            wide=X+sign*.015*rim*smooth(.07,.155,d)
            key.data.foreach_set('co',np.column_stack((wide,push,Z+.036*rim)).astype(np.float32).ravel())
    def lap(obj,X,Y,Z,cloth=1):
        # The front spans the lap, with a separate fold for each raised knee.
        # Keep the pouch rigid, easing both ends of its strap into the case.
        if not obj.data.shape_keys:
            obj.shape_key_add(name='Basis')
        def pose(name,u,v,w):
            key=obj.shape_key_add(name=name)
            key.data.foreach_set('co',np.column_stack((u,v,w)).astype(np.float32).ravel())
        hem=smooth(1.108,.920,Z)*cloth
        reach=np.clip((.980-Z)/.290,0,1.2)
        front=smooth(.078,-.071,Y)
        flank=smooth(.02,.105,abs(X))
        spread=hem*smooth(.131,.012,Y)
        across=X*(1+spread*(.204+.08*reach))
        # Turn the vertical front panel onto the thighs. Rotate the
        # placket relief upwards too, so the toggles stay on the outside.
        wrap=hem*front
        depth=Y+.097+.19*(.98-Z)-.020*flank
        forward=Y-wrap*(.059+.116*reach+.67*depth)
        raised=Z+wrap*(1.012-Z+.011*flank-.012*reach-.76*depth)
        if obj.name=='Pleats':
            raised-=.028*hem*front
            forward-=.020*hem*front
        support=wrap*(.88+.12*flank)*(.76+.34*reach)
        split=smooth(-.064,.064,X)
        if obj.name in ('CameraBag','Camera strap'):
            lug=np.ones_like(X)
            if obj.name=='Camera strap':
                lug=np.maximum(smooth(.056,.095,X)*smooth(1.012,.975,Z)*smooth(-.075,-.113,Y),
                               smooth(.153,.19,X)*smooth(-.025,-.100,Y))
            across+=lug*(X+.06-across)
            forward+=lug*(Y-.106-forward)
            raised+=lug*(Z+.108-raised)
            support+=lug*(.64-support)
            split+=lug*(1-split)
        # Counter-rotate the weighted hem before skinning so that it lies
        # across the lap without changing the original walk and kick weights.
        sway=0 if obj.name in ('CameraBag','Camera strap') else sum(walking(X,Y,Z).values())*wrap
        across+=sway*.075*(split*2-1)
        forward-=sway*.36
        raised-=sway*.20
        # Support the pocket seam as the knees tuck beneath the chest.
        bend=wrap*smooth(.955,.866,Z)*smooth(.696,.828,Z)
        raised+=.018*bend
        pose('Lap',across,forward,raised)
        for side,part in [('L',split),('R',1-split)]:
            lift=part*support
            pose('Knee'+side,X,Y+(.040-.38*sway)*lift,Z+(.191+.18*sway)*lift+.030*bend*part)
    steps={k:v*(1-sleeve) for k,v in walking(X,Y,Z).items()}
    distance=.566*(abs(X)-.119)+.824*(1.257-Z)
    weights=arms(X,sleeve,smooth(.143,.326,distance),Z)
    for k in weights:
        weights[k]*=1-sum(steps.values())
    weights.update(steps)
    # Recess the Rodin pull into the placket. Blend back into the navy tape
    # before the collar seam; no cut through the inner fabric.
    tape=smooth(.019,.013,abs(X-.002))*smooth(1.238,1.245,Z)*smooth(1.321,1.313,Z)*smooth(-.040,-.050,Y)
    Y+=tape*np.maximum(0,-.054-Y)
    # Rodin fused the toggles to the placket. Seat the old relief under
    # the leather, keeping the outer seam, drawcords and pocket flaps.
    # Height, cloth depth, tab offset, pitch and toggle depth (mm).
    fasteners=[(1188,67,43,.28,86),(1084,83,41,.18,104),
               (986,96,42,.22,118),(850,121,42,.27,143)]
    for height,depth,offset,pitch,bar in fasteners:
        dz=1000*Z-height
        dx=1000*abs(X)
        seat=np.hypot(dx-offset-2*(X<0),dz)
        mask=np.maximum(smooth(20,17,seat),smooth(42,35,dx)*smooth(19,13,abs(dz)))
        surface=(-depth+pitch*dz+.15*(dx-offset)-5*smooth(24,16,dx))*.001
        relief=mask*np.maximum(0,surface-Y)
        # Retain a small depth gradient so the folded scan cannot z-fight.
        Y+=.955*relief
        center=smooth(24,21,dx)*smooth(26,17,abs(dz))*smooth(-.04,-.06,Y)
        tape=np.maximum(tape,center*(1+smooth(18,10,dx)))
    uv=o.data.uv_layers.new(name='LockFlow',do_init=False)
    for loop in o.data.loops:
        uv.data[loop.index].uv=(tape[loop.vertex_index],1.8125)
    finish(o,(X,Y,Z),weights)
    flex(o,X,Y,Z,1-sleeve)
    gather(o,X,Y,Z,.701,1-sleeve)
    lap(o,X,Y,Z,1-sleeve)

    # The GLB has a second, dark shell inside the sleeves. It folds through
    # the yellow surface in deep flexion. Remove only the hidden lining
    # across the bend, keeping the cuff return and the reflective bands.
    coat_map=next(n.image for n in o.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE')
    width,height=coat_map.size
    pixels=np.empty(width*height*4,np.float32)
    coat_map.pixels.foreach_get(pixels)
    uv=np.array([d.uv[:] for d in o.data.uv_layers['UVMap'].data])
    red=pixels.reshape(height,width,4)[(uv[:,1]*height).astype(int)%height,
                                        (uv[:,0]*width).astype(int)%width,0]
    idx=np.array([loop.vertex_index for loop in o.data.loops])
    inner=(red<.22)&(sleeve[idx]>.75)&(distance[idx]>.085)&(distance[idx]<.382)
    lining=np.all(inner.reshape(-1,3),axis=1)
    keep(o,lambda p,f,u:not lining[f.index])

    # Follow the slope of the original raincoat zipper. Each ring runs
    # around the tab in the XZ plane. Roll the bevel through to the inside
    # of the finger hole, leaving the dark placket visible through it.
    points,faces,finish_uv=[],[],[]
    def zip_ring(w,h,rad,center,depth,brightness,tag):
        start=len(points)
        for i,(sx,sz) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            for a in np.linspace(i*math.pi/2,(i+1)*math.pi/2,7):
                x=sx*(w-rad)+rad*math.cos(a)
                z=center+sz*(h-rad)+rad*math.sin(a)
                if tag==1.875:
                    x*=1-.24*smooth(1261,1291,z)
                points.append(((2+x)*.001,(-61+.21*(z-1290)-depth)*.001,z*.001))
                finish_uv.append((brightness,tag))
        return list(range(start,len(points)))
    def zipper_part(profile,tag,through=False):
        rings=[zip_ring(*p,tag) for p in profile]
        if through:
            rings.append(rings[0])
        else:
            faces.extend((rings[0][::-1],rings[-1]))
        for outer,inner in zip(rings,rings[1:]):
            for j in range(len(outer)):
                faces.append((outer[j-1],outer[j],inner[j],inner[j-1]))
    # Half extents, bevel radius, height, depth and edge light (dimensions in mm).
    zipper_part([(8,10,3,1299,-6,.4),(9,10,3,1299,3,.65),
                 (8.4,9.5,3,1299,4.6,1.4),(7,8,2,1299,5,1.08),
                 (6,7,2,1299,4.8,.62),(5.4,6.4,2,1299,4.6,.82)],1.9375)
    zipper_part([(9,21,3,1269,3,.6),(11,22,3,1269,4,.85),
                 (11,22,3,1269,7,.87),(10.5,21.5,3,1269,8,1.32),
                 (9.5,20.5,2.6,1269,8.5,1.17),
                 (8.8,19.8,2.2,1269,8.5,.95),(8.2,19.2,2,1269,8,.70),
                 (7.7,18.7,2,1269,8,.96),(6.6,6.5,2,1258,8.5,.92),
                 (5.5,5.5,1.5,1258,8,.67),(5.5,5.5,1.5,1258,4,.49),
                 (6.5,6.5,2,1258,3,.6)],1.875,True)
    zipper_part([(3,7,2,1293,4,.55),(4,8,2,1293,9,.65),
                 (3.8,7.7,2,1293,10,1.42),(2.5,6.7,2,1293,10.6,1.32)],1.9375)
    # Three low grip ridges on the enamel, a recessed edge to the slide.
    for h in (1270,1274,1278):
        zipper_part([(4.6,.86,.76,h,7.6,.72),(4.6,.86,.76,h,8.6,.76),
                     (4.1,.57,.53,h,9,1.38)],1.875)
    trim=bpy.data.meshes.new('Zipper')
    trim.from_pydata(points,[],faces)
    trim.materials.append(o.data.materials[0])
    trim.uv_layers.new(name='UVMap')
    uv=trim.uv_layers.new(name='LockFlow',do_init=False)
    for loop in trim.loops:
        uv.data[loop.index].uv=finish_uv[loop.vertex_index]
    tab=bpy.data.objects.new('Coat zipper',trim)
    bpy.context.collection.objects.link(tab)
    tab.parent=rig
    finish(tab,np.array(points).T,{'Chest':np.ones(len(points))})

    # Turned wood, two bound loops and rolled leather edges. Build in
    # local millimetres; keep all four closures on the coat material.
    points,faces,finish_uv,pattern=[],[],[],[]
    rim_samples=36
    def turned(profile,tag,side=0):
        rings=[]
        count=rim_samples if side else 16
        for t,r,light in profile:
            ring=[]
            for j in range(count):
                a=math.tau*j/count
                u,v=r*math.cos(a),r*math.sin(a)
                if side:
                    anchor=offset+(2 if side<0 else 0)
                    # Draw the leather loop inward to grip the tapered tip.
                    x=side*(anchor-(anchor-31)*smooth(7,bar-depth-5,t))+u
                    y=-depth-t+pitch*v+.15*u*side
                    z=height+v
                else:
                    x=t
                    y=-bar+u+.004*t*t
                    z=height+v+.0014*t*t
                ring.append(len(points))
                points.append((x*.001,y*.001,z*.001))
                finish_uv.append((light,tag))
                pattern.append((j,r) if side else (t,v))
            rings.append(ring)
        faces.extend((rings[0][::-1],rings[-1]))
        for left,right in zip(rings,rings[1:]):
            for j in range(count):
                faces.append((left[j-1],left[j],right[j],right[j-1]))
    for height,depth,offset,pitch,bar in fasteners:
        for side in (-1,1):
            turned([(-4,16,.45),(3,17.3,.62),(5,17.3,.93),(6,16.4,1.16),
                    (6.4,15,.96),(6.2,14,.73),(6.6,13,.96),(7,9,1),
                    (7.6,6,.58),(9,5.6,.88),(bar-depth-5,4.2,1.12)],1.25,side)
        end=[(5,7.8,.76),(8,8.3,1),(19,8.45,1.09),(28,7.15,.97),
             (29,6.7,.60),(30,7.1,1),(33,6.8,1.12),(35,6,1),
             (36,4.8,.85),(36.5,2,.78)]
        turned([(-x,r,l) for x,r,l in reversed(end)]+end,1.125)
        for wrap in (-2.3,2.3):
            turned([(wrap+dx,r,l) for dx,r,l in
                    [(-2.4,7.4,.48),(-2,9,.92),(-1.2,9.6,1.18),
                     (1.2,9.6,1),(2,9,.77),(2.4,7.4,.48)]],1.375)
    trim=bpy.data.meshes.new('Toggles')
    trim.from_pydata(points,[],faces)
    trim.materials.append(o.data.materials[0])
    uv=trim.uv_layers.new(name='UVMap')
    flow=trim.uv_layers.new(name='LockFlow',do_init=False)
    for loop in trim.loops:
        uv.data[loop.index].uv=pattern[loop.vertex_index]
        flow.data[loop.index].uv=finish_uv[loop.vertex_index]
    for poly in trim.polygons:
        poly.use_smooth=True
        # Unwrap only the closing face of each leather ring.
        if poly.loop_total==4 and finish_uv[poly.vertices[0]][1]==1.25 and pattern[poly.vertices[0]][0]==rim_samples-1:
            for i in poly.loop_indices:
                if uv.data[i].uv.x==0:
                    uv.data[i].uv.x=rim_samples
    buttons=bpy.data.objects.new('Duffel toggles',trim)
    bpy.context.collection.objects.link(buttons)
    buttons.parent=rig
    U,V,W=np.array(points).T
    steps=walking(U,V,W)
    weights={k:w*(1-sum(steps.values())) for k,w in spine(W).items()}
    finish(buttons,(U,V,W),{**weights,**steps})
    flex(buttons,U,V,W,1)
    gather(buttons,U,V,W,.701)
    lap(buttons,U,V,W)

    # Use the same motion gradient as the overlapping hem.
    o,(x,y,z)=load('Pleats')
    # Remove disconnected slivers above the pleats before fitting
    # the garment and weld the seam without losing the pleat UVs.
    bm=bmesh.new()
    bm.from_mesh(o.data)
    for p in bm.verts:
        p.co=(x[p.index],y[p.index],z[p.index])
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
    pending=set(bm.faces)
    while pending:
        piece=set()
        queue=[pending.pop()]
        while queue:
            f=queue.pop()
            piece.add(f)
            for e in f.edges:
                for other in e.link_faces:
                    if other in pending:
                        pending.remove(other)
                        queue.append(other)
        if len(piece)<16:
            bmesh.ops.delete(bm,geom=list(piece),context='FACES')
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    v=np.array([p.co[:] for p in o.data.vertices])
    x,y,z=((v-v.min(0))/np.ptp(v,axis=0)-[.5,.5,0]).T
    X=x*.429*(1-.155*smooth(.31,1,z))
    Y=(y+.047*z)*.288*(1-.23*smooth(.33,1,z))
    Z=.637+.243*z
    v=np.column_stack((X,Y,Z))
    # Relax crossed facets locally, preserving the ridges at the hem.
    from mathutils.bvhtree import BVHTree
    faces=np.array([f.vertices[:] for f in o.data.polygons])
    edges=np.array([e.vertices[:] for e in o.data.edges])
    src,dst=np.concatenate([edges,edges[:,::-1]]).T
    count=np.bincount(src)
    best=v.copy()
    fewest=len(faces)
    for iteration in range(12):
        tree=BVHTree.FromPolygons(v,faces,all_triangles=True)
        crossing=[a for a,b in tree.overlap(tree) if not set(faces[a]) & set(faces[b])]
        if len(crossing)<fewest:
            best=v.copy()
            fewest=len(crossing)
        if not crossing:
            break
        patch=np.unique(faces[crossing])
        around=np.unique(dst[np.isin(src,patch)])
        weight=np.zeros(len(v))
        weight[around]=.15
        weight[patch]=.55
        for coord in v.T:
            coord+=weight*(np.bincount(src,weights=coord[dst])/count-coord)
    # Separate the two close returns of the right front box pleat.
    lip=np.linalg.norm(best-[.139,-.0647,.7112],axis=1)
    best[:,0]+=.00035*smooth(.0018,0,lip)
    X,Y,Z=best.T
    steps=walking(X,Y,Z)
    finish(o,(X,Y,Z),{'Hips':1-sum(steps.values()),**steps})
    flex(o,X,Y,Z,1)
    gather(o,X,Y,Z,.701)
    lap(o,X,Y,Z)

    o,(x,y,z)=load('Wellie')
    other=o.copy()
    other.data=o.data.copy()
    bpy.context.collection.objects.link(other)
    for sign,side,shoe in [(1,'L',o),(-1,'R',other)]:
        shoe.name='Boot.'+side
        X=sign*(.117+x*.116-.009*z)
        Y=y*.248-.025-(y-.2)*.048*smooth(.33,.54,z)
        Z=z*.317
        shin=smooth(.087,.158,Z)
        finish(shoe,(X,Y,Z),{'Foot.'+side:1-shin,'Shin.'+side:shin})

    o,(x,y,z)=load('CameraBag')
    # Keep the camera case rigid and turn it slightly out from the left hip.
    X=.143+.137*x-.026*y
    Y=-.126+.055*x+.061*y+.030*(z-.50)
    Z=.899+.124*z-.012*y
    finish(o,(X,Y,Z),{'Hips':np.ones_like(X)})

    lap(o,X,Y,Z)

    # Tailor a narrow webbing strip between the two lugs of the Rodin bag.
    # The strap crosses the placket and passes beneath the hood on the back.
    path=np.array([
        [.094,-.154,.977],[.077,-.123,.996],[.061,-.109,1.014],
        [.043,-.106,1.037],[.023,-.114,1.063],[.008,-.119,1.087],
        [-.012,-.109,1.112],[-.031,-.097,1.142],[-.062,-.092,1.184],
        [-.078,-.082,1.207],[-.087,-.071,1.224],[-.090,-.052,1.243],
        # Seat the strap on the shoulder between the shell and the lowered
        # hood. Enter beneath its rolled edge, well below the standing collar.
        [-.090,-.039,1.254],[-.091,-.032,1.262],[-.094,-.023,1.272],
        [-.097,.013,1.281],[-.096,.054,1.270],[-.081,.097,1.242],[-.040,.102,1.179],
        [.001,.110,1.115],[.055,.122,1.044],[.102,.123,.982],
        [.145,.096,.935],[.175,.061,.907],[.199,.017,.893],
        [.207,-.044,.891],[.201,-.087,.929],[.195,-.113,.965]])
    # Continuous tangents over the toggles and around the shoulder.
    pts=[]
    grad=np.gradient(path,axis=0)
    for a,b,da,db in zip(path,path[1:],grad,grad[1:]):
        for t in np.arange(0,1,.125):
            pts.append(a+(b-a)*(3-2*t)*t*t+t*(1-t)*((1-t)*da-t*db))
    pts=np.array(pts+[path[-1]])
    tangent=np.gradient(pts,axis=0)
    px,py,pz=pts.T
    out=np.column_stack((px*(smooth(.086,.174,px)+.38*smooth(1.224,1.296,pz)),py,.11*smooth(1.242,1.305,pz)))
    side=np.cross(tangent,out)
    side/=np.linalg.norm(side,axis=1)[:,None]
    # Broaden the ribbon over the back and side. Retain the original
    # clearance at the toggles, under the hood and at the bag lugs.
    width=.011+.0028*smooth(.035,.107,py+.32*px)*smooth(1.18,1.08,pz)
    edge=width[:,None]*side
    verts=np.stack([pts-edge,pts+edge],axis=1).reshape((-1,3))
    m=bpy.data.meshes.new("Webbing")
    m.from_pydata(verts,[],[(i,i+1,i+3,i+2) for i in range(0,len(verts)-2,2)])
    o=bpy.data.objects.new("Camera strap",m)
    bpy.context.collection.objects.link(o)
    o.parent=rig
    m.materials.append(navy)
    m.uv_layers.new(name="UVMap")
    X,Y,Z=verts.T
    finish(o,(X,Y,Z),spine(Z))
    lap(o,X,Y,Z)
    uv=m.uv_layers.new(name='LockFlow',do_init=False)
    for loop in m.loops:
        uv.data[loop.index].uv=(loop.vertex_index%2,2+loop.vertex_index//2/len(pts))
else:
    # Close the space below the chin with the blouse and cape together.
    # Fall off across the shoulders to keep sleeve and cuff anchors in place.
    def collar(X,Z):
        return smooth(1.157,1.316,Z)*(.021-.010*smooth(.045,.178,abs(X)))

    # Match the reference A pose, including the gentle forward bend of the forearm.
    o,(x,y,z)=load('Blouse')
    # Add resolution at the bend and share the normals across UV seams.
    bm=bmesh.new()
    bm.from_mesh(o.data)
    for v in bm.verts:
        v.co=(x[v.index],y[v.index],z[v.index])
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000002)
    patch=[e for e in bm.edges if all(abs(v.co.x)>.223 and .21<v.co.z<.67 for v in e.verts)]
    bmesh.ops.subdivide_edges(bm,edges=patch,cuts=1,use_grid_fill=True)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    x,y,z=np.array([v.co[:] for v in o.data.vertices]).T
    a=abs(x)
    sleeve=smooth(.158,.225,a)*smooth(.93,.71,z)
    t=np.clip((a-.182)*.67+(.82-z)*.97,0,1)
    waist=smooth(.23,.49,z)
    torsoX=x*(.542+.11*waist)
    torsoY=(y+.041)*(.155+.055*waist)-.003
    torsoZ=.958+(z-.19)*.455
    # Align the cut end of each cuff with the wrist rather than the palm.
    armX=.126+(a-.182)*.78
    armZ=1.253+(z-.82)*.48
    offset=smooth(.25,.89,t)
    armX+=offset*.025
    armZ+=offset*.008
    armY=(y-np.interp(z,[0,.09,.2,.37,.56,.71,.86],[-.278,-.248,-.119,-.024,.052,.096,.146]))*.18+.016-.026*t
    X=torsoX*(1-sleeve)+np.sign(x)*armX*sleeve
    Y=torsoY*(1-sleeve)+(armY+.008*smooth(.47,.71,t))*sleeve
    Z=torsoZ*(1-sleeve)+armZ*sleeve
    Z+=collar(X,Z)
    # Seat the scanned stand under a clean rolled neckline. The original
    # gathers and placket below the top button stay on the blouse.
    neck=smooth(1.272,1.312,Z)*smooth(.081,.052,abs(X))
    X*=1-.082*neck
    Y+=neck*(.017-Y)*.085
    Z-=neck*.012
    distance=.566*(abs(X)-.119)+.824*(1.257-Z)
    # Ease the sleeve into the armhole along the actual cloth surface.
    # Nearby points on opposite sides of the armpit must not share weights.
    along=.55*(abs(X)-.119)+.835*(1.257-Z)
    reach=smooth(.068,.179,abs(X))*smooth(.112,.210,a)
    reach=np.maximum(reach,smooth(.123,.182,a)*smooth(.067,.157,along))
    edge=np.array([e.vertices[:] for e in o.data.edges])
    src,dst=np.concatenate([edge,edge[:,::-1]]).T
    count=np.maximum(1,np.bincount(src,minlength=len(X)))
    def diffuse(values,iterations):
        for _ in range(iterations):
            mean=np.bincount(src,weights=values[dst],minlength=len(X))/count
            values=.31*values+.69*mean
        return values
    reach=diffuse(reach,28)
    # The GLB duplicates vertices at UV seams. Share the diffused influence
    # across those duplicates before exporting, without welding their UVs.
    _,seam=np.unique(np.round(np.column_stack((X,Y,Z)),5),axis=0,return_inverse=True)
    seam=seam.ravel()
    def shared(values):
        return (np.bincount(seam,weights=values)/np.bincount(seam))[seam]
    # Smooth the scanned ridges across the elbow before folding the
    # sleeve. Keep the cuff gathers and the shoulder seam untouched.
    joint=shared(smooth(.100,.196,distance)*smooth(.389,.301,distance)*smooth(.119,.158,abs(X)))
    for coord in [X,Y,Z]:
        coord+=joint*(shared(diffuse(coord,36))-coord)*.94
    # Align the sleeve centre with the actual elbow, without changing
    # the hand, grip or the outside edge of the puff.
    X+=np.sign(X)*joint*.009
    Z+=joint*.005
    elbow=smooth(.103,.375,.558*(abs(X)-.119)+.83*(1.257-Z))
    elbow=shared(diffuse(elbow,12))
    # End chest influence above the elbow. A few percent of torso weight
    # here pulls a point into the sleeve when the forearm is raised.
    reach+=smooth(.081,.176,distance)*smooth(.116,.155,abs(X))*(1-reach)
    # Draw the scanned bumps back under the turned cuff buttons. Keep
    # the cuff rim and the gathers where the sleeve meets the band.
    button_dist=np.minimum(np.hypot(abs(X)-.364,Z-.908),np.hypot(abs(X)-.353,Z-.926))
    patch=smooth(.016,.007,button_dist)*smooth(-.022,-.034,Y)
    Y+=patch*(-.034+.145*(Z-.918)-Y)
    # Tuck the shirt inside the waistband. Retain its fullness above it.
    tuck=smooth(1.047,.993,Z)*(1-sleeve)
    X*=1-.16*tuck
    Y*=1-.15*tuck
    weights=arms(X,shared(reach),shared(elbow),Z)
    # Keep the shirt tucked even when the chest twists away from the pelvis.
    hold=smooth(1.074,1.007,Z)*(1-sleeve)
    for bone in weights:
        weights[bone]*=1-hold
    weights['Hips']+=hold
    finish(o,(X,Y,Z),weights)
    # Mark the sleeve lining in UV2 to soften the dark baked occlusion when
    # the raised cape reveals it. Leave buttons and cuff trim untouched.
    uv=o.data.uv_layers.new(name='LockFlow',do_init=False)
    lining=smooth(.043,.107,abs(X))*smooth(.893,.975,Z)
    for loop in o.data.loops:
        uv.data[loop.index].uv=(lining[loop.vertex_index],1.75)

    # Refit the collar facing to the oval neck, with a turned upper edge
    # and a shallow centre notch. UV2 follows the seam independently of UV0.
    bm=bmesh.new()
    bm.from_mesh(o.data)
    lock=bm.loops.layers.uv['LockFlow']
    skin=bm.verts.layers.deform.verify()
    chest_id=o.vertex_groups['Chest'].index
    # Turn the metalwork on the blouse mesh, with a separate UV2 band
    # for brass. The clasp and cuffs stay rigid through arm motion.
    def turn(centre,axis,up,profile,bone,closed=False):
        tangent=np.cross(up,axis)
        rows=[]
        for i in range(48):
            theta=2*math.pi*i/48
            outward=up*math.cos(theta)+tangent*math.sin(theta)
            row=[]
            for radius,height,light in profile:
                v=bm.verts.new(centre+.001*(outward*radius+axis*height))
                v[skin][bone]=1
                row.append((v,light))
            rows.append(row)
        for left,right in zip(rows,rows[1:]+rows[:1]):
            for j in range(0 if closed else 1,len(profile)):
                strip=[left[j-1],right[j-1],right[j],left[j]]
                face=bm.faces.new([v for v,_ in strip])
                face.smooth=True
                for loop,(_,light) in zip(face.loops,strip):
                    loop[lock].uv=(light,1.5625)
    loop_axis=np.array([0.,-.866,.5])
    turn(np.array([0.,-.163,1.222]),loop_axis,np.array([1.,0.,0.]),
         [(10+1.75*math.cos(t),1.75*math.sin(t),.88+.21*math.sin(t))
          for t in np.arange(16)*math.tau/16],chest_id,True)
    for sign,side in [(1,'L'),(-1,'R')]:
        sleeve_id=o.vertex_groups['Forearm.'+side].index
        for x0,z0 in [(.364,.908),(.353,.926)]:
            turn(np.array([sign*x0,-.035+.145*(z0-.918),z0]),
                 np.array([0.,-.990,.141]),np.array([1.,0.,0.]),
                 [(5.6,-3,.33),(6.6,1,.48),(6.6,2.8,.65),(6.1,3.7,1.04),
                  (5.6,4.1,1.21),(5,4,.92),(4.6,3.7,.64),(4.1,3.9,.89),
                  (3.2,4.4,.98),(.06,4.7,1.04)],sleeve_id)
    sections=[]
    for i in range(128):
        theta=(i/128-.5)*2*math.pi
        sx,cy=math.sin(theta),math.cos(theta)
        front=(1+cy)*.5
        notch=.008*math.exp(-(theta/.16)**2)
        top=1.339-.016*cy-notch
        bottom=1.285-.018*cy
        section=[]
        for u,offset in [(0,-.004),(.08,.000),(.18,.001),(.84,0),(.969,.0001),(1,-.0006),(.98,-.002),(.1,-.0035)]:
            rad=.048+.001*(1-u)+offset-.005*(1-u)**5
            pt=bm.verts.new((sx*rad,.016-cy*(rad+.002*front),bottom+u*(top-bottom)))
            pt[skin][chest_id]=1
            section.append((pt,(theta*.049, -4-u)))
        sections.append(section)
    for ring,other in zip(sections,sections[1:]+sections[:1]):
        for j in range(len(ring)):
            pts=[ring[j-1],other[j-1],other[j],ring[j]]
            face=bm.faces.new([v for v,_ in pts])
            face.smooth=True
            for loop,(_,tex) in zip(face.loops,pts):
                loop[lock].uv=(abs(tex[0]) if abs(tex[0])>.13 else tex[0],tex[1])
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()

    # Correct the volume lost to linear skinning at the bend. Work in
    # longitudinal and radial sleeve coordinates, keeping the cuff still.
    o.shape_key_add(name='Basis')
    X,Y,Z=np.array([v.co[:] for v in o.data.vertices]).T
    edge=np.array([e.vertices[:] for e in o.data.edges])
    src,dst=np.concatenate([edge,edge[:,::-1]]).T
    count=np.maximum(1,np.bincount(src,minlength=len(X)))
    along=.558*(abs(X)-.119)+.83*(1.257-Z)
    radial=.83*(abs(X)-.119)+.558*(Z-1.257)
    radius=radial+.012*smooth(.328,.217,along)
    lateral=Y-.006
    length=np.maximum(.022,np.hypot(radius,lateral))
    u,v=radius/length,lateral/length
    patch=smooth(.135,.180,abs(X))*smooth(.119,.179,along)*smooth(.397,.347,along)
    def roll(centre,width):
        return np.exp(-((along-centre)/width)**2)
    # Fullness over the elbow point. The two shorter gathered folds
    # taper off toward the outside of the sleeve.
    # Tuck away the inside of the bend instead of inflating it into
    # the upper arm. Diagonal creases fan out on the visible side.
    inside=smooth(.22,.78,.96*u+.22*v)
    side_fold=smooth(-.52,.58,v-.18*u)
    line=.286+.032*v+.015*u
    folds=.007*roll(line-.022,.021)-.005*roll(line,.015)
    folds+=.007*roll(line+.026,.021)-.004*roll(.202-.02*v,.017)
    outer=.011*roll(.236,.063)+.006*roll(.316,.049)
    loft=(outer+side_fold*folds)*(1-inside)-.005*roll(.235,.09)*inside
    # Shade the valleys using the same fold coordinates on both UV islands.
    crease=patch*side_fold*(.35*roll(line,.009)+.19*roll(.202-.02*v,.012))
    flow=o.data.uv_layers['LockFlow']
    for loop in o.data.loops:
        datum=flow.data[loop.index].uv
        if abs(datum.y-1.75)<.001:
            datum.x+=float(crease[loop.vertex_index])
    for sign,side in [(1,'L'),(-1,'R')]:
        key=o.shape_key_add(name='Sleeve'+side)
        w=patch*(sign*X>0)
        dr=diffuse(u*loft*w,5)
        pos=(X+sign*.83*dr,Y+diffuse(v*loft*w,5),Z+.558*dr)
        key.data.foreach_set('co',np.column_stack(pos).astype(np.float32).ravel())

    # Fit the cape with the front clasp on the chest.
    o,(x,y,z)=load('Cape')
    a=abs(x)
    X=x*(.635-.19*smooth(.68,.99,z))
    Y=(y+.018)*(.405-.192*smooth(.68,.995,z))+.007
    Y-=.012*smooth(.07,.145,a)*smooth(.42,.25,a)*smooth(.92,.69,z)*smooth(.39,.62,z)*smooth(.03,-.24,y)
    # Rodin filled the space between the lapels. Recess that lining inside
    # the shirt, keeping the embroidered front edges and clasp in relief.
    Y+=.119*smooth(-.386,-.305,y)*smooth(.075,-.14,y)*smooth(.250,.118,a)*smooth(.594,.393,z)
    Z=1.014+.313*z
    Z-=.014*smooth(.06,.135,Y)*(1-smooth(.0,.22,abs(X)))*(1-smooth(.13,.58,z))
    # Keep the embroidery in chest space. A sleeve can exit to the front,
    # back or side, so gather the three sectors of each shoulder separately.
    X*=1-.136*smooth(.09,.30,abs(X))*smooth(1.29,1.06,Z)
    Y*=1+.145*smooth(1.295,1.11,Z)
    Z+=collar(X,Z)*(.23+.77*smooth(-.129,-.062,Y))
    # Round the shoulder and ease the fabric into two shallow fan folds.
    # Keep the clasp, collar and the spacing between the two sprigs intact.
    fall=smooth(1.29,1.055,Z)
    shoulder=smooth(.107,.205,abs(X))*smooth(1.304,1.236,Z)*smooth(1.027,1.21,Z)
    X*=1+.042*shoulder
    theta=np.arctan2(abs(X),Y)
    fold=np.exp(-((theta-.69)/.102)**2)+.69*np.exp(-((theta-1.13)/.112)**2)
    swell=np.exp(-((theta-.90)/.17)**2)
    depth=fall*(.004*swell-.005*fold)
    Y+=depth*np.cos(theta)
    X+=depth*np.sin(theta)*np.sign(X)
    Z+=.0017*fall**3*fold
    for poly in o.data.polygons:
        poly.use_smooth=True
    # Remove the extra interior shell and the bridge spanning the two
    # lapels. Keep the rolled edge and the exterior, rendered two-sided.
    extent=np.hypot(X,Y)
    phi=np.arctan2(abs(X),Y)
    side=smooth(.57,1.22,phi)*smooth(2.40,1.97,phi)
    limit=np.interp(Z,[1.01,1.06,1.15,1.22,1.265,1.30],[.171,.162,.147,.123,.078,0])
    limit+=side*.037*smooth(1.28,1.18,Z)
    limit-=.052*smooth(2.28,2.86,phi)
    bridge=(Y<0)&(abs(X)<.016)&(Z<1.193)&(Y>-.119)
    remove=(extent<limit)|bridge
    # Clear the lower edge of the collar and tuck in the underside.
    inside=smooth(.137,.060,extent)*smooth(1.316,1.35,Z)
    Z-=.011*inside
    # Recess the rough cast loop behind the polished clasp.
    ring=np.hypot(X,Z-1.222)
    Y+=smooth(.017,.010,ring)*smooth(-.117,-.148,Y)*.008
    o.data.vertices.foreach_set('co',np.column_stack((X,Y,Z)).astype(np.float32).ravel())
    bm=bmesh.new()
    bm.from_mesh(o.data)
    # The scan contains two cape walls and a web between the lapels.
    # Retain the visible side, including the clasp and rolled gold edge.
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    bm.normal_update()
    shell=BVHTree.FromBMesh(bm)
    hidden=[]
    for face in bm.faces:
        p=face.calc_center_median()
        if p.z>1.294 or (p.y<-.117 and abs(p.x)<.100 and p.z>1.195):
            continue
        if all(remove[v.index] for v in face.verts):
            hidden.append(face)
            continue
        r=Vector((p.x,p.y,0)).normalized()
        t=Vector((-r.y,r.x,0))
        # A fold can be occluded in one projection but visible obliquely.
        for direction in [r,r+t,r-t,r+Vector((0,0,.62)),r-Vector((0,0,.64))]:
            hit=shell.ray_cast(p+.45*direction,-direction)[0]
            if hit is None or (hit-p).length<.0012:
                break
        else:
            hidden.append(face)
    bmesh.ops.delete(bm,geom=hidden,context='FACES')
    # UV islands split vertices even on a single patch of cloth. Flood
    # through matching positions to discard only detached lining scraps.
    neighbours={}
    def key(v):
        return tuple(round(c,5) for c in v.co)
    for f in bm.faces:
        for v in f.verts:
            neighbours.setdefault(key(v),[]).append(f)
    queue=[max(bm.faces,key=lambda f:f.calc_center_median().z)]
    connected=set()
    while queue:
        face=queue.pop()
        if face in connected:
            continue
        connected.add(face)
        for v in face.verts:
            queue.extend(neighbours.pop(key(v),[]))
    assert len(connected)>.85*len(bm.faces)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if f not in connected],context='FACES')
    # Weld position duplicates (the UVs stay on loops), then round the
    # inside of the cut edge without moving the outside piping or clasp.
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000002)
    edge=[v for v in bm.verts if v.is_boundary and v.co.z>1.10 and
          (v.co.y>-.09 or v.co.length_squared-v.co.z**2<.014)]
    for _ in range(6):
        bmesh.ops.smooth_vert(bm,verts=edge,factor=.4,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    X,Y,Z=np.array([p.co[:] for p in o.data.vertices]).T
    # Open fan of hinges, from one front edge around the back to the other.
    # The chest owns the collar. The hem follows neighbouring hinges with
    # a quadratic B-spline, including across the centre back UV seam.
    count=17
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    for i in range(count):
        theta=math.radians((i-8)*20)
        hinge=rig.data.edit_bones.new('Cape_%02d'%i)
        hinge.parent=rig.data.edit_bones['Chest']
        hinge.head=(.146*math.sin(theta),.096*math.cos(theta),1.244)
        hinge.tail=(hinge.head.x,hinge.head.y,1.044)
        hem=rig.data.edit_bones.new('Hem_%02d'%i)
        hem.parent=hinge
        hem.head=(.202*math.sin(theta),.155*math.cos(theta),1.149)
        hem.tail=(hem.head.x,hem.head.y,1.044)
    bpy.ops.object.mode_set(mode='OBJECT')
    slot=np.clip(8+np.arctan2(X,Y)/math.radians(20),0,16)
    # Transfer from shoulder to hem over a broad band. In the crossover
    # use two neighbours per row to stay within four bone weights.
    lower=smooth(1.151,1.065,Z)
    linear=smooth(1.193,1.151,Z)
    loose=smooth(1.249,1.151,Z)
    loose*=1-smooth(-.072,-.14,Y)*smooth(.106,.035,abs(X))
    # Keep the area below the clasp on the upper tier. Only the
    # free fabric has room for a second pair of influences.
    lower*=1-smooth(-.045,-.072,Y)*smooth(.163,.106,abs(X))
    weights={'Chest':1-loose}
    for i in range(count):
        distance=abs(i-slot)
        share=np.where(distance<.5,.75-distance**2,.5*np.maximum(0,1.5-distance)**2)
        if i==0 or i==16:
            share+=.5*np.maximum(0,.5-distance)**2
        share+=linear*(np.maximum(0,1-distance)-share)
        weights['Cape_%02d'%i]=loose*share*(1-lower)
        weights['Hem_%02d'%i]=loose*share*lower
    finish(o,(X,Y,Z),weights)
    o.shape_key_add(name='Basis')
    for side,sign in [('L',1),('R',-1)]:
        d=sign*X
        front=smooth(-.012,-.132,Y)
        rear=smooth(.038,.155,Y)
        # Treat the embroidered front corner as a small panel. Share one
        # rotation and translation across the leaves and adjacent binding.
        # Fade into the sleeve folds outside the stitched area, so a strong
        # lift cannot flatten the sprig into the top of the shoulder.
        angle=np.arctan2(d,-Y)
        panel=smooth(.017,.101,d)*smooth(1.245,.995,angle)*smooth(1.205,1.106,Z)
        def drape_corner(across,forward,raised,tilt,turn,centre):
            u,v,h=d-.155,Y+.172,Z-1.066
            c,s=math.cos(tilt),math.sin(tilt)
            u,h=c*u-s*h,s*u+c*h
            c,s=math.cos(turn),math.sin(turn)
            dx,dy,dz=centre
            # Taper the inner binding toward the fixed brooch without
            # letting the gathered corner fold over the centre seam.
            edge=smooth(.101,.038,d)
            inner=d*(.43+.57*smooth(1.095,1.220,Z))
            depth=dy+s*u+c*v
            up=dz+h
            offset=across+panel*(sign*(dx+c*u-s*v)-across)
            edge*=smooth(.0,.025,d)*smooth(.04,-.12,Y)*smooth(1.206,1.136,Z)
            return (offset+edge*(sign*inner-offset),
                    forward+panel*(depth-forward),
                    raised+panel*(up-raised))
        for name,sector in [('Lift',front),('Trail',rear),('Flare',1-front-rear)]:
            # Slide the edge of the cloth over the shoulder. Keep the collar
            # still and leave room for the puffed sleeve underneath.
            key=o.shape_key_add(name=name+side)
            # Compress towards the shoulder monotonically. Reversing the
            # vertical order here used to turn the lining out at the shoulder.
            # Leave the clasp and facing against the chest even at full reach.
            lapel=smooth(.154,.074,d)*smooth(1.115,1.214,Z)*front
            w=sector*smooth(.006,.144,d)*(1-lapel)
            height=np.maximum(0,1.313-Z)
            raised=Z+w*height*(.76+.20*smooth(.0,.222,height))
            glide=w*smooth(.005,.18,height)
            forward=Y+glide*(.009-.185*Y-.045*front*smooth(.256,.168,d))
            across=X+sign*glide*(.045-.517*d)
            if name=='Lift':
                across,forward,raised=drape_corner(across,forward,raised,.42,.46,(.081,-.165,1.157))
            else:
                across+=panel*(X-across)
                forward+=panel*(Y-forward)
                raised+=panel*(Z-raised)
            key.data.foreach_set('co',np.column_stack((across,forward,raised)).astype(np.float32).ravel())
        # With a bent elbow the sleeve exits through an arch in the hem.
        # Keep the clasp and collar on the chest and drape the side down.
        key=o.shape_key_add(name='Arch'+side)
        side_mask=smooth(.012,.11,d)
        lower=smooth(1.284,1.045,Z)
        arch=np.exp(-((angle-1.16)/.50)**2)*side_mask
        shift=side_mask*lower*smooth(1.8,.78,angle)
        raised=Z+lower*.185*arch
        across=X+sign*(.017*lower*side_mask*smooth(1.02,1.58,angle)*smooth(2.37,1.68,angle)-.044*shift)
        # Leave a channel for the vertical forearm under the front edge.
        forward=Y+lower*arch*.079-.008*shift
        across-=sign*lower*arch*.009
        across,forward,raised=drape_corner(across,forward,raised,.45,.315,(.094,-.157,1.176))
        # Roll the binding clear of the bicep under the raised forearm.
        # The clasp and the back panel keep their original shape.
        roll=smooth(1.218,1.059,Z)*np.exp(-((angle-1.08)/.33)**2)
        across-=sign*.017*roll
        forward+=.009*roll
        raised+=.032*roll
        key.data.foreach_set('co',np.column_stack((across,forward,raised)).astype(np.float32).ravel())
    # UV2.y = 1.625 marks the front crease for the garment ink pass.
    shoulder_ink=smooth(.045,.135,abs(X))*smooth(1.01,1.088,Z)*smooth(.021,-.047,Y)
    # Blend the turned-in part of the binding into the lining. A per-face
    # cut here produces a visible zigzag when viewed from under the cape.
    nx,ny,nz=np.array([v.normal[:] for v in o.data.vertices]).T
    facing=(nx*X+ny*Y)/np.maximum(.001,np.hypot(X,Y))+.27*nz
    lining=smooth(.32,-.40,facing)*smooth(1.301,1.24,Z)
    lining*=1-smooth(-.108,-.129,Y)*smooth(.113,.090,abs(X))*smooth(1.18,1.199,Z)
    shoulder_ink+=2.1*lining
    # Reserve the back panel's second UV set for the pair of embroidered oak sprigs.
    uv=o.data.uv_layers.new(name='LockFlow',do_init=False)
    for face in o.data.polygons:
        if face.center.y<=.055 or face.normal.y<0:
            for i in face.loop_indices:
                j=o.data.loops[i].vertex_index
                uv.data[i].uv=(shoulder_ink[j],1.625)
        else:
            for i in face.loop_indices:
                j=o.data.loops[i].vertex_index
                uv.data[i].uv=(X[j]/.099,min(1.5,(Z[j]-1.033)/.085))

    # Tag this material's reverse side for the dark green facing.
    for datum in uv.data:
        datum.uv.y+=8

    # Belt and pouch follow the pelvis.
    o,(x,y,z)=load('Skirt')
    X=x*.551
    Y=(y+.052*smooth(.54,.95,z))*.444-.004
    Z=.527+.486*z
    # Subdivide the broad flat centre panel so its new pleat fans out with
    # the rest of the skirt. UV interpolation keeps the gold stitching continuous.
    bm=bmesh.new()
    o.data.vertices.foreach_set('co',np.column_stack((X,Y,Z)).astype(np.float32).ravel())
    o.data.update()
    bm.from_mesh(o.data)
    front=[e for e in bm.edges if all(abs(X[v.index])<.107 and abs(Y[v.index])>.071 and Z[v.index]<.992 for v in e.verts)]
    bmesh.ops.subdivide_edges(bm,edges=front,cuts=2,use_grid_fill=True)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3])
    bm.to_mesh(o.data)
    bm.free()
    X,Y,Z=np.array([p.co[:] for p in o.data.vertices]).T
    spread=.013+.013*smooth(.916,.537,Z)
    k=X/spread
    mask=smooth(.906,.809,Z)*smooth(-.077,-.133,Y)
    groove=np.exp(-k*k)*mask
    ridge=np.exp(-((abs(k)-1.42)**2)*1.42)*mask
    Y+=.015*groove-.006*ridge
    Z+=.004*groove
    # Shape the broad rear panel into a full-length pleat. Keep both
    # ridges continuous up to the belt, fading into the gathered waist.
    back=smooth(.058,.091,Y)*smooth(.970,.927,Z)
    width=.012+.016*smooth(.951,.527,Z)
    r=(X-.002)/width
    fold=np.exp(-r*r)
    roll=np.exp(-1.4*(abs(r)-1.42)**2)
    Y+=back*(.005*roll-.016*fold)
    Z+=back*.004*fold
    k=np.where(Y>0,r,k)
    mask+=back*.83
    # Even out the waist under the leather strip.
    leather=smooth(.004,.053,Y)*smooth(.940,.957,Z)*smooth(1.003,.989,Z)
    depth=np.hypot(X/1.28,Y)
    Y+=leather*smooth(.072,.092,depth)*(.094-depth)
    # Sink the distorted scan below the new continuous strap. Preserve the
    # fabric roll at the waist and keep the pouch flap at its original depth.
    face=smooth(.006,-.044,Y)*smooth(.950,.966,Z)
    upper=smooth(1.010,.999,Z)
    compression=face*upper*smooth(.079,.096,depth)
    squeeze=1-compression*np.maximum(0,1-.089/np.maximum(depth,.001))
    X*=squeeze
    Y*=squeeze
    # Recess the former cast buckle under the new hardware.
    Z-=smooth(.042,.017,abs(X))*smooth(-.082,-.098,Y)*smooth(.99,1.008,Z)*.008
    # Store the fold's texture coordinates in UV2, separate from the rear embroidery.
    uv=o.data.uv_layers.new(name='LockFlow',do_init=False)
    for face in o.data.polygons:
        for i in face.loop_indices:
            j=o.data.loops[i].vertex_index
            uv.data[i].uv=(k[j],-1-mask[j])
    # A ring of overlapping pleat supports swings in pelvis space. Thigh
    # twist is deliberately not inherited by the hem or the belt pouch.
    panels=24
    theta=np.arctan2(X/.263,-Y/.215)
    slot=theta*panels/(2*np.pi)
    pivot=.943
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    for i in range(panels):
        angle=i*2*math.pi/panels
        support=rig.data.edit_bones.new('Pleat_%02d'%i)
        support.parent=rig.data.edit_bones['Hips']
        support.head=(.133*math.sin(angle),-.107*math.cos(angle),pivot)
        support.tail=(support.head.x,support.head.y,pivot-.32)
    bpy.ops.object.mode_set(mode='OBJECT')
    moving=smooth(.958,.884,Z)
    weights={'Hips':1-moving}
    for i in range(panels):
        dist=abs((slot-i+panels/2)%panels-panels/2)
        weights['Pleat_%02d'%i]=moving*np.maximum(1-dist,0)
    finish(o,(X,Y,Z),weights)

    # A single leather strip goes all the way to the front fastening.
    # UV0 is in millimetres for edge stitching. UV2 identifies the finish.
    bm=bmesh.new()
    bm.from_mesh(o.data)
    uv=bm.loops.layers.uv['LockFlow']
    pattern=bm.loops.layers.uv['UVMap']
    leather=bm.verts.layers.deform.verify()
    hip=o.vertex_groups['Hips'].index
    brass=1.53125
    hide=1.6875
    waist_hide=1.71875
    trim_verts=[]
    pleats=[o.vertex_groups['Pleat_%02d'%i].index for i in range(panels)]
    def section(row,prev,tag=hide,sling=False):
        points=[]
        for xyz,tone,st in row:
            p=bm.verts.new(xyz)
            p[leather][hip]=1
            if sling and xyz[2]<.958:
                # Use the skirt's own pleat coordinates on the pouch end.
                px,py,pz=xyz
                slot=math.atan2(px/.263,-py/.215)*panels/math.tau
                left=math.floor(slot)
                blend=smooth(.958,.884,pz)
                p[leather][hip]=1-blend
                p[leather][pleats[left%panels]]=blend*(1-slot+left)
                p[leather][pleats[(left+1)%panels]]=blend*(slot-left)
            trim_verts.append(p)
            points.append((p,tone,st))
        if prev:
            for j in range(1,len(points)):
                verts=[prev[j-1],prev[j],points[j],points[j-1]]
                face=bm.faces.new([v for v,_,_ in verts])
                face.smooth=True
                for l,(_,tone,st) in zip(face.loops,verts):
                    l[pattern].uv=st
                    l[uv].uv=(tone,tag)
        return points

    def band(angles,profile,keeper=False):
        last=None
        for i,angle in enumerate(angles):
            sa,ca=math.sin(angle),math.cos(angle)
            front=max(0,-ca)
            wrap=max(0,1-min(i,len(angles)-1-i)/1.8)**2 if keeper else 0
            row=[]
            for z,edge,light in profile:
                radius=.098+edge-.009*wrap+.007*front**2
                pos=(radius*1.28*sa,radius*ca,z-.004*ca+.0015*front)
                row.append((pos,light*(1-.46*wrap),((angle-math.pi)*112,z*1000)))
            last=section(row,last,hide if keeper else waist_hide)
    band(np.linspace(0,math.tau,241),[
        (.961,-.018,.41),(.957,-.004,.54),(.957,0,.76),
        (.958,.001,1.08),(.960,.001,.82),(.963,0,.92),
        (.984,-.0003,.96),(.992,.0004,.89),(.994,.0007,1.17),
        (.996,-.001,.89),(.996,-.017,.58)])
    for sign in [-1,1]:
        for angle in [.60,1.315,2.51]:
            band(np.linspace(sign*angle-.067,sign*angle+.067,13),[
                (.961,-.014,.52),(.952,.001,.65),(.954,.006,1.09),
                (.959,.006,.94),(.990,.005,1.05),(.997,.005,1.16),
                (.999,.002,.97),(.996,-.016,.60)],True)

    # The narrow diagonal sling follows the flared front to the pouch.
    last=None
    for t in np.linspace(0,1,78):
        x0=-.089+.146*t
        z0=.984-.063*t
        row=[]
        for width,edge,tone in [(-1,-.009,.41),(-1,-.001,.72),(-.94,0,1.18),
                                (-.84,0,.89),(-.69,0,1),(.69,0,1.04),
                                (.84,0,.89),(.94,0,1.18),(1,-.001,.74),(1,-.01,.45)]:
            px=x0+width*.004
            pz=z0+width*.0135
            radius=.112+.29*(.956-pz)
            # Slip the sling underneath the belt before the keeper.
            radius-=.011*smooth(.954,.966,pz)
            py=-math.sqrt(max(.0001,radius**2-(px/1.29)**2))-edge
            py+=.014*smooth(.18,0,t)+.012*smooth(.82,1,t)
            row.append(((px,py,pz),tone*(.86-.33*smooth(.945,.965,pz)),(t*158,976.5+width*18)))
        last=section(row[::-1],last,sling=True)
    # The casting is laid out in mm in the front plane of the belt.
    # Pair inner and outer contours so the shoulders flare at the corners
    # while the opening follows the width of the leather.
    def metal(row,prev):
        return section([((x*.001,-depth*.001,.982+z*.001),light,(x,z))
                        for x,z,depth,light in row],prev,brass)

    crown=[(-23,0,-29,0),(-23,11,-29,11),(-23,14,-29.5,15),
           (-22.4,16,-29,18),(-21,17.8,-26,21),(-18,19,-22,24.8),
           (-15,19.4,-19,25.3),(-11,19.4,-13,24.1),(-4,19.4,-5,23.7),
           (4,19.4,5,23.7),(11,19.4,13,24.1),(15,19.3,18,25.1),
           (18,18.9,21,24.7),(21,17.5,25.6,21.1),(23,15.5,28.6,18.2),
           (24,13.5,29,15.4),(24,12,29,12),(24,0,29,0)]
    # Deep bronze return, burnished lip, chasing and a polished outer bevel.
    rim=[(0,-4,.29),(0,.1,.47),(.085,1.1,.94),(.17,1.45,1.21),
         (.25,1.25,.72),(.32,.96,.38),(.4,1.28,.78),(.58,1.75,1.06),
         (.76,1.68,1.16),(.93,.87,.83),(1,0,.63),(1,-3.1,.39),
         (.86,-4,.31),(0,-4,.29)]
    last=None
    for ix,iz,ox,oz in crown+[(a,-b,c,-d) for a,b,c,d in crown[-2::-1]]:
        row=[]
        for t,d,light in rim:
            px=ix+(ox-ix)*t
            pz=iz+(oz-iz)*t
            depth=110.6-.0036*px*px+.34*pz/24
            row.append((px,pz,depth+d,light))
        last=metal(row[::-1],last)

    # Turned roller with a narrow collar at each end.
    last=None
    ends=[(0,3.55,.91),(9,3.55,.97),(9.7,3.38,.52),(10,3.4,.3),
          (10.45,3.99,.87),(11,4.1,1.28),(12.65,4,1),(13.2,3.55,.6),
          (13.35,2.2,.36),(13.35,0,.36)]
    for pz,r,tone in [(-h,r,v) for h,r,v in ends[:0:-1]]+ends:
        row=[(26.35+r*math.cos(t),pz,108.85+r*math.sin(t),tone)
             for t in np.linspace(0,math.tau,25)]
        last=metal(row[::-1],last)

    # The tongue rises through the punched leather, then turns down over
    # the roller. Its top is filed flat and the nose is rounded over.
    last=None
    for px,depth,width,thick,tone in [
            (-3,102,1.1,1.1,.33),(-2,105,1.85,1.35,.44),(-.6,107.7,2.1,1.65,.75),
            (1.7,109.7,2.28,1.69,1),(5,110.8,2.07,1.63,1.06),
            (18,112.3,1.67,1.35,.96),(24,113.65,1.76,1.38,1),
            (26.6,113.72,1.89,1.5,1.08),(28.3,113.27,1.62,1.34,.94),
            (29.6,112.6,1.08,1.02,.83),(30.1,112.2,0,0,.62)]:
        row=[(px,width*y,depth+thick*d,tone*v)
             for y,d,v in [(0,-1,.36),(-.88,-.69,.52),(-1,0,.68),(-.88,.58,.85),
                           (-.61,.93,1.03),(.43,1,1.12),(.84,.78,1.23),
                           (1,.23,.81),(.92,-.63,.64),(0,-1,.36)]]
        last=metal(row[::-1],last)

    # The free end slips under the keeper. Roll its last few mm back
    # towards the belt so that it sits flush even in a grazing view.
    last=None
    for t in np.linspace(0,1,34):
        row=[]
        for h,edge,value in [(-17,-4,.37),(-17,-.7,.53),(-16.15,0,.99),
                             (-15,.1,.96),(-13,0,.86),(-9,.25,.94),
                             (6,.5,1.05),(13,0,.98),(15,.1,.91),
                             (16.2,0,1.2),(17,-.7,.75),(17,-4,.36)]:
            px=-18-48*t+8*t**5*(h/17)**2
            lift=2.95-4.6*smooth(.949,1,t)-4*smooth(.24,0,t)
            outer=105+lift+edge-.00345*px**2
            shade=value*(1-.6*smooth(10,4,abs(px+40))-.38*smooth(7,3,abs(px+26)))
            row.append(((px*.001,-outer*.001,.982+.001*h),shade,(px,976.5+h)))
        last=section(row,last)

    # Small peened brass rivet in the keeper.
    last=None
    for r,depth,light in [(3.1,103,.4),(3.1,105.7,.49),(2.8,106.25,.71),
                          (2.5,106.4,.47),(2.32,106.8,1.06),(1.6,107.27,1.08),
                          (.72,107.5,1),(0,107.58,1)]:
        row=[(-40.5+.96*r*math.cos(t),r*math.sin(t),depth+.27*r*math.cos(t),light)
             for t in np.linspace(0,math.tau,21)]
        last=metal(row,last)
    # The short leather keeper traps the loose end next to the frame.
    band(np.linspace(math.pi+.261,math.pi+.352,15),[
        (.958,-.006,.49),(.956,.002,.62),(.958,.006,1),(.962,.0065,.89),
        (.985,.006,.94),(.994,.006,.98),(.997,.004,1.17),(.996,-.006,.45)],True)
    # Close the seams on the brass rim, pin and the belt back.
    bmesh.ops.remove_doubles(bm,verts=trim_verts,dist=.000001)
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()

    o,(x,y,z)=load('Boot')
    other=o.copy()
    other.data=o.data.copy()
    bpy.context.collection.objects.link(other)
    for sign,side,shoe in [(1,'L',o),(-1,'R',other)]:
        shoe.name='Boot.'+side
        X=sign*(.117+x*(.099-.014*smooth(.57,.97,z))+.005*z)
        Y=y*.229-.025-(y-.233)*.049*smooth(.66,.95,z)
        Z=z*.181
        shin=smooth(.085,.167,Z)
        finish(shoe,(X,Y,Z),{'Foot.'+side:1-shin,'Shin.'+side:shin})

# Optional editable master, saved separately before reducing the skeleton for Unity.
if os.environ.get("FOREST_BLEND"):
    path=Path(os.environ["FOREST_BLEND"]).resolve()
    if path.exists():
        raise FileExistsError(path)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in bpy.context.scene.objects:
        if obj.type=='MESH' and obj not in pieces:
            obj.hide_set(True)
    for obj in pieces:
        obj.modifiers.new('Twins_Rig','ARMATURE').object=rig
    rig.data.pose_position='POSE'
    rig.hide_set(True)
    bpy.context.view_layer.objects.active=pieces[1]
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.overlay.show_overlays=False
            view.shading.color_type='TEXTURE'
            view.region_3d.view_distance=2.32
            view.region_3d.view_location=(0,0,.67)
            view.region_3d.view_rotation=(.707107,.707107,0,0)
            view.region_3d.view_perspective='ORTHO'
    bpy.ops.wm.save_as_mainfile(filepath=str(path),copy=True,compress=True)
    for obj in pieces:
        obj.modifiers.clear()
    for obj in [rig,body,hands]:
        obj.hide_set(False)
    rig.data.pose_position='REST'

# Keep the garment materials as independent submeshes. Unity uses the same
# two renderers for property blocks, portrait replacement and phone poses.
bpy.ops.object.select_all(action='DESELECT')
for o in pieces+[body]:
    o.select_set(True)
bpy.context.view_layer.objects.active=body
bpy.ops.object.join()
print("Materials", [m.name for m in body.data.materials])
print("Hand shapes", [k.name for k in hands.data.shape_keys.key_blocks])
for o in [body,hands,rig]:
    o.select_set(True)
# The original importer omits the 50 unweighted twin-tail helper bones
# from these two renderers. Exclude them only from this export copy.
bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
for bone in list(rig.data.edit_bones):
    if '_Flow' in bone.name or '_Follow' in bone.name:
        rig.data.edit_bones.remove(bone)
bpy.ops.object.mode_set(mode='OBJECT')
rig.data.pose_position='POSE'
bpy.ops.export_scene.fbx(filepath=str(dest/(outfit+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},
    add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False)
