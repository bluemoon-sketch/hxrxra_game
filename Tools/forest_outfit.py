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
        hip=float(smooth(.835,.933,v.co.z))
        if z>.563:
            for group in [g.group for g in v.groups]:
                body.vertex_groups[group].remove([v.index])
            body.vertex_groups['Thigh.L' if x>0 else 'Thigh.R'].add([v.index],1-hip,'REPLACE')
            body.vertex_groups['Hips'].add([v.index],hip,'REPLACE')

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
        key.data.foreach_set('co',np.column_stack((across,forward,Z-drop)).astype(np.float32).ravel())

if rain:
    navy=bpy.data.materials.new('Hosiery')
    navy.diffuse_color=(.061,.046,.081,1)
    body.data.materials.append(navy)
    for p in body.data.polygons:
        if p.center.z<.97:p.material_index=2
    for v in body.data.vertices:
        # Widen the capped tops inside the coat to form an overlapping lining.
        if .73<v.co.z<.97:
            w=float(smooth(.755,.90,v.co.z))
            v.co.x+=w*(.56*v.co.x-math.copysign(.067,v.co.x))
            v.co.y*=1+.54*w
            v.co.z+=w*.027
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
    steps={k:v*(1-sleeve) for k,v in walking(X,Y,Z).items()}
    distance=.566*(abs(X)-.119)+.824*(1.257-Z)
    weights=arms(X,sleeve,smooth(.168,.306,distance),Z)
    for k in weights:
        weights[k]*=1-sum(steps.values())
    weights.update(steps)
    # Recess the Rodin pull into the placket. Blend back into the navy tape
    # before the collar seam; no cut through the inner fabric.
    tape=smooth(.019,.013,abs(X-.002))*smooth(1.238,1.245,Z)*smooth(1.321,1.313,Z)*smooth(-.040,-.050,Y)
    Y+=tape*np.maximum(0,-.054-Y)
    uv=o.data.uv_layers.new(name='LockFlow',do_init=False)
    for loop in o.data.loops:
        uv.data[loop.index].uv=(tape[loop.vertex_index],1.8125)
    finish(o,(X,Y,Z),weights)
    flex(o,X,Y,Z,1-sleeve)
    gather(o,X,Y,Z,.701,1-sleeve)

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

    # Use the same motion gradient as the overlapping hem.
    o,(x,y,z)=load('Pleats')
    X=x*.429*(1-.155*smooth(.31,1,z))
    Y=(y+.047*z)*.288*(1-.23*smooth(.33,1,z))
    Z=.637+.243*z
    steps=walking(X,Y,Z)
    finish(o,(X,Y,Z),{'Hips':1-sum(steps.values()),**steps})
    flex(o,X,Y,Z,1)
    gather(o,X,Y,Z,.701)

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
        [.001,.110,1.115],[.055,.118,1.044],[.102,.113,.982],
        [.145,.096,.935],[.171,.061,.907],[.184,.017,.893],
        [.193,-.044,.891],[.201,-.087,.929],[.195,-.113,.965]])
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
    verts=np.stack([pts-.011*side,pts+.011*side],axis=1).reshape((-1,3))
    m=bpy.data.meshes.new("Webbing")
    m.from_pydata(verts,[],[(i,i+1,i+3,i+2) for i in range(0,len(verts)-2,2)])
    o=bpy.data.objects.new("Camera strap",m)
    bpy.context.collection.objects.link(o)
    o.parent=rig
    m.materials.append(navy)
    m.uv_layers.new(name="UVMap")
    X,Y,Z=verts.T
    finish(o,(X,Y,Z),spine(Z))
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
    elbow=diffuse(smooth(.165,.315,distance),8)
    # The GLB duplicates vertices at UV seams. Share the diffused influence
    # across those duplicates before exporting, without welding their UVs.
    _,seam=np.unique(np.round(np.column_stack((X,Y,Z)),5),axis=0,return_inverse=True)
    seam=seam.ravel()
    def shared(values):
        return (np.bincount(seam,weights=values)/np.bincount(seam))[seam]
    finish(o,(X,Y,Z),arms(X,shared(reach),shared(elbow),Z))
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
    sections=[]
    for i in range(128):
        theta=(i/128-.5)*2*math.pi
        sx,cy=math.sin(theta),math.cos(theta)
        front=(1+cy)*.5
        notch=.008*math.exp(-(theta/.16)**2)
        top=1.339-.016*cy-notch
        bottom=1.302-.019*cy
        section=[]
        for u,offset in [(0,-.004),(.08,.000),(.18,.001),(.84,0),(.969,.0001),(1,-.0006),(.98,-.002),(.1,-.0035)]:
            rad=.049+.002*(1-u)+offset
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
    finish(o,(X,Y,Z),{'Chest':np.ones_like(X)})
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
        arch=np.exp(-((angle-1.16)/.475)**2)*side_mask
        shift=side_mask*lower*smooth(1.8,.78,angle)
        raised=Z+lower*.173*arch
        across=X+sign*(.017*lower*side_mask*smooth(1.02,1.58,angle)*smooth(2.37,1.68,angle)-.044*shift)
        forward=Y+lower*arch*.055-.008*shift
        across,forward,raised=drape_corner(across,forward,raised,.45,.315,(.094,-.157,1.176))
        key.data.foreach_set('co',np.column_stack((across,forward,raised)).astype(np.float32).ravel())
    # UV2.y = 1.625 marks the front crease for the garment ink pass.
    shoulder_ink=smooth(.045,.135,abs(X))*smooth(1.01,1.088,Z)*smooth(.021,-.047,Y)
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
    front=[e for e in bm.edges if all(abs(X[v.index])<.107 and Y[v.index]<-.085 and Z[v.index]<.937 for v in e.verts)]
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
