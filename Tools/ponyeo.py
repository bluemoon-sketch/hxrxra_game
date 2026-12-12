"""Run in a fresh background Blender: blender -b --factory-startup -P Tools/ponyeo.py -- --export
Build Ponyeo from the shaded Rodin GLB. Units in metres, +Z up, -Y forward.
"""
import os, math, sys
from pathlib import Path
import bpy, bmesh, numpy as np
from mathutils import Vector, Quaternion, Matrix

root = Path(__file__).resolve().parents[1]
src = root / 'ArtSource/Rodin'
work = root / 'Logs/Pon'
art = root / 'Assets/Game/Art/Rodin'
work.mkdir(exist_ok=True, parents=True)
if not bpy.app.background:
    raise RuntimeError("Use a new background process")
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = 'Ponyeo'
bpy.ops.import_scene.gltf(filepath=str(src/'Ponyeo.glb'))
model = next(o for o in scene.objects if o.type=='MESH')
mesh = model.data
bm = bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
bm.to_mesh(mesh)
bm.free()
mesh.update()

def array(el, prop, width, dtype=np.float32):
    result = np.empty(len(el)*width, dtype)
    el.foreach_get(prop, result)
    return result.reshape(-1,width)

v = array(mesh.vertices,'co',3)
v[:,2] -= v[:,2].min()
v *= 1.65 / v[:,2].max()
faces = array(mesh.loops,'vertex_index',1,np.int32).reshape(-1,3)
uv = array(mesh.uv_layers.active.data,'uv',2).reshape(-1,3,2)
tex = bpy.data.images['shaded']
front = bpy.data.images.load(str(src/'Ponyeo_Front.png'))
pixels = np.empty(2048*2048*4,np.float32)
tex.pixels.foreach_get(pixels)
pixels = pixels.reshape(2048,2048,4)
ij = np.clip((uv.mean(1)*2048).astype(int),0,2047)
r,g,b = pixels[ij[:,1],ij[:,0],:3].T
x,y,z = v[faces].mean(1).T
ax = abs(x)
# Track the blue-black locks across the contact patch behind the shoulders.
blue = (b>1.38*r)&(b>1.24*g)
hair = (z>.735)&(z<1.485)&(y>-.065)&(blue | (y>.104) |
    ((ax>.16)&(y>.016)&(z>1.08)) | ((y>.024)&(ax>.2)))
hair |= (z>1.44)&(y>-.072)
hair &= (y>-.044) | ((ax>.09)&(z>1.29))
hair &= ~((z<1.18)&(ax>.30))
# Faces across an edge share a region even for the tiny UV islands at fold seams.
adj = [[] for _ in faces]
edge = {}
for i,(a,c,d) in enumerate(faces.tolist()):
    for j,k in ((a,c),(c,d),(d,a)):
        key = (min(j,k),max(j,k))
        if key in edge:
            other = edge[key]
            adj[i].append(other)
            adj[other].append(i)
        else:
            edge[key] = i

def components(mask):
    left = set(np.flatnonzero(mask).tolist())
    while left:
        queue = [left.pop()]
        for i in queue:
            for j in adj[i]:
                if j in left:
                    left.remove(j)
                    queue.append(j)
        yield queue

# Cut only the flowing part. The crown stays on the head.
hair &= z<1.427
for ids in components(hair):
    if len(ids)<90 or np.ptp(z[ids])<.09:
        hair[ids]=False
for ids in components(~hair):
    if len(ids)<400 and np.mean(y[ids])>0:
        hair[ids]=True
for _ in range(3):
    hair = np.array([sum(hair[j] for j in row)>=2 for row in adj])
# Keep the two narrow front strands off the collar and arms.
fringe = blue & (z<1.454)&(z>1.14)&(ax>.048)&(ax<.108)&(y<-.082)
for ids in components(fringe):
    if np.ptp(z[ids])<.105:
        fringe[ids]=False
for ids in components(~fringe):
    if len(ids)<45 and np.mean(y[ids])<-.08:
        fringe[ids]=True
for _ in range(2):
    fringe = np.array([sum(fringe[j] for j in row)>=2 for row in adj])
for mask in (hair,fringe):
    for ids in components(mask):
        if len(ids)<60: mask[ids]=False
del edge,adj
bpy.data.objects.remove(model,do_unlink=True)

def material(name,image):
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    links=mat.node_tree.links
    sampler=nodes.new('ShaderNodeTexImage')
    sampler.image=image
    sampler.location=(-500,300)
    light=nodes.new('ShaderNodeEmission')
    light.location=(-170,300)
    links.new(sampler.outputs[0],light.inputs[0])
    links.new(light.outputs[0],next(n for n in nodes if n.type=='OUTPUT_MATERIAL').inputs[0])
    return mat
cloth=material("Ponyeo_Color",tex)
detail=material("Ponyeo_Face",front)

rig=bpy.data.objects.new('Ponyeo_Rig',bpy.data.armatures.new('Ponyeo'))
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig
rig.select_set(True)
rig.data.display_type='OCTAHEDRAL'
bpy.ops.object.mode_set(mode='EDIT')
bones=rig.data.edit_bones
def joint(name,h,t,parent=None):
    bone=bones.new(name)
    bone.head=h
    bone.tail=t
    bone.roll=0
    if parent:
        bone.parent=bones[parent]
        bone.use_connect=(bone.parent.tail-bone.head).length<.00001
    return bone

joint('Root',(0,0,0),(0,0,.12))
joint('Hips',(0,-.046,.897),(0,-.048,1.017),'Root')
joint('Hem',(0,-.051,.906),(0,-.181,.88),'Hips')
joint('Spine',(0,-.048,1.017),(0,-.055,1.16),'Hips')
joint('Chest',(0,-.055,1.16),(0,-.048,1.335),'Spine')
joint('Neck',(0,-.048,1.335),(0,-.05,1.41),'Chest')
joint('Head',(0,-.05,1.41),(0,-.05,1.612),'Neck')
sides=[('L',1),('R',-1)]
# Metacarpal and tip coordinates from the finger sections.
digits={
 'Thumb':((.439,-.137,.916),(.491,-.164,.884)),
 'Index':((.451,-.134,.875),(.494,-.162,.826)),
 'Middle':((.435,-.131,.869),(.469,-.16,.805)),
 'Ring':((.418,-.129,.866),(.436,-.156,.804)),
 'Little':((.405,-.128,.864),(.416,-.147,.808))}
for s,sign in sides:
    def p(x,y,z):return (sign*x,y,z)
    joint('Thigh.'+s,p(.086,-.045,.892),p(.084,-.054,.576),'Hips')
    joint('Shin.'+s,p(.084,-.054,.576),p(.124,-.014,.117),'Thigh.'+s)
    joint('Foot.'+s,p(.124,-.014,.117),p(.126,-.124,.047),'Shin.'+s)
    joint('Toe.'+s,p(.126,-.124,.047),p(.13,-.198,.04),'Foot.'+s)
    joint('Shoulder.'+s,p(.031,-.048,1.303),p(.119,-.05,1.30),'Chest')
    joint('UpperArm.'+s,p(.119,-.05,1.30),p(.244,-.051,1.102),'Shoulder.'+s)
    joint('Forearm.'+s,p(.244,-.051,1.102),p(.398,-.116,.928),'UpperArm.'+s)
    joint('Hand.'+s,p(.398,-.116,.928),p(.43,-.131,.869),'Forearm.'+s)
    for name,(h,t) in digits.items():
        h,t=Vector(p(*h)),Vector(p(*t))
        parent='Hand.'+s
        for j,(a,c) in enumerate(((0,.52),(.52,.8),(.8,1))):
            parent=joint(name+str(j+1)+'.'+s,h.lerp(t,a),h.lerp(t,c),parent).name
    path=[(.073,-.09,1.434),(.069,-.098,1.352),(.079,-.158,1.29),(.09,-.204,1.23),(.09,-.205,1.168)]
    for j in range(4):
        joint('Fringe_'+s+str(j+1),p(*path[j]),p(*path[j+1]),'Head' if not j else 'Fringe_'+s+str(j))
for s,sign in sides+[('C',0)]:
    path=[(.096,.034,1.426),(.132,.071,1.30),(.166,.11,1.17),(.187,.137,1.04),(.186,.152,.91),(.145,.12,.765)]
    def lock(j):
        xx,yy,zz=path[j]
        return (sign*xx,yy if sign else yy+.044,zz)
    for j in range(5):
        joint('Hair_'+s+str(j+1),lock(j),lock(j+1),'Head' if not j else 'Hair_'+s+str(j))
bpy.ops.object.mode_set(mode='OBJECT')
for label,prefix in [('Hair',('Hair_','Fringe_')),('Hands',tuple(digits)),('Body',())]:
    group=rig.data.collections.new(label)
    for bone in rig.data.bones:
        if bone.name.startswith(prefix) or (not prefix and not bone.collections):
            group.assign(bone)
def smooth(t):
    return 0 if t<=0 else 1 if t>=1 else t*t*(3-2*t)
def blend(a,b,t):
    w={n:val*(1-t) for n,val in a.items()}
    for n,val in b.items():
        w[n]=w.get(n,0)+val*t
    return w
def chain(z,levels,names):
    for i,h in enumerate(levels[1:]):
        if z>=h:
            return blend({names[i]:1},{names[i+1]:1},smooth((levels[i]-z)/(levels[i]-h)))
    return {names[-1]:1}
def weights(kind,x,y,z):
    s='L' if x>0 else 'R'
    x=abs(x)
    if kind=='Hair':
        def section(side):
            return chain(z,[1.40,1.354,1.236,1.104,.978,.847],['Head']+['Hair_'+side+str(j) for j in range(1,6)])
        return blend(section('C'),section(s),smooth((x-.028)/.13))
    if kind=='Fringe':
        return chain(z,[1.416,1.38,1.32,1.255,1.201],['Head']+['Fringe_'+s+str(j) for j in range(1,5)])
    if z<.96 and x>.36:
        hand={'Hand.'+s:1}
        if z<.922:
            pt=Vector((x,y,z))
            def distance(item):
                n,(a,c)=item
                d=Vector(c)-Vector(a)
                u=(pt-Vector(a)).dot(d)/d.length_squared
                return (pt-Vector(a)-d*max(0,min(1,u))).length,n,u
            dist,n,u=min(map(distance,digits.items()))
            if dist<.024:
                return chain(-u,[.045,-.23,-.65,-.94],['Hand.'+s]+[n+str(k)+'.'+s for k in (1,2,3)])
        return blend({'Forearm.'+s:1},hand,smooth((.958-z+(x-.398)*.65)/.063))
    if z<.081:
        return blend({'Foot.'+s:1},{'Toe.'+s:1},smooth((-y-.095)/.064))
    if z<1.025 and x<.218:
        leg=chain(z,[.9,.797,.64,.514,.171,.081],['Hips','Thigh.'+s,'Thigh.'+s,'Shin.'+s,'Shin.'+s,'Foot.'+s])
        cover=smooth((1.025-z)/.13)*smooth((.218-x)/.063)*smooth((-y-.046)/.074)*smooth((z-.782)/.07)
        return blend(leg,{'Hem':1},cover)
    trunk=chain(z,[1.395,1.36,1.30,1.235,1.09,.963],['Head','Neck','Chest','Chest','Spine','Hips'])
    if z<.9 or z>1.39:return trunk
    # The inside seam follows the armhole down to the hollow of the armpit.
    edge=max(.102,.127+(1.24-z)*.32)
    amount=smooth((x-edge+.026)/.052)*smooth((1.374-z)/.055)
    if not amount:return trunk
    u=(x-.119)*.556+(1.30-z)*.831
    arm=chain(-u,[.064,-.029,-.146,-.313,-.432,-.49],['Shoulder.'+s,'UpperArm.'+s,'UpperArm.'+s,'Forearm.'+s,'Forearm.'+s,'Hand.'+s])
    return blend(trunk,arm,amount)


def build_skin(kind,mask):
    ids,tri=np.unique(faces[mask],return_inverse=True)
    data=bpy.data.meshes.new(kind)
    data.from_pydata(v[ids].tolist(),[],tri.reshape(-1,3).tolist())
    data.update()
    data.materials.append(cloth)
    layer=data.uv_layers.new(name='UVMap')
    layer.data.foreach_set('uv',uv[mask].ravel())
    # Close contact holes with lining sampled from the same texture.
    bm=bmesh.new()
    bm.from_mesh(data)
    edges=[e for e in bm.edges if e.is_boundary]
    # The two halves at the crown stay coincident and weighted to Head.
    # Triangulating a cap across the curved surface would show through it.
    caps=bmesh.ops.holes_fill(bm,edges=edges,sides=0)['faces']
    crown=[f for f in caps if min(q.co.z for q in f.verts)>1.39]
    caps=[f for f in caps if f not in crown]
    bmesh.ops.delete(bm,geom=crown,context='FACES_ONLY')
    grid=pixels[::8,::8,:3]
    layer=bm.loops.layers.uv.active
    for cap in caps:
        xx,yy,zz=cap.calc_center_median()
        col=(.008,.008,.025) if kind!='Body' or zz>1.383 else (.016,.013,.017)
        if kind=='Body' and 1.269<zz<1.366 and abs(xx)<.148:col=(.81,.5,.47)
        cy,cx=np.unravel_index(np.argmin(((grid-col)**2).sum(axis=-1)),grid.shape[:2])
        for loop in cap.loops:loop[layer].uv=((cx*8+.5)/2048,(cy*8+.5)/2048)
    for f in caps:f.material_index=2
    bmesh.ops.triangulate(bm,faces=caps)
    # Some shoulder and crown boundaries form one continuous loop.
    hidden=[f for f in bm.faces if f.material_index==2 and max(q.co.z for q in f.verts)>1.397]
    bmesh.ops.delete(bm,geom=hidden,context='FACES_ONLY')
    for f in bm.faces:
        if f.material_index==2:f.material_index=0
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(data)
    print(kind,len(ids),'vertices',sum(e.is_boundary for e in bm.edges),'open edges')
    bm.free()
    data.update()
    data.polygons.foreach_set('use_smooth',np.ones(len(data.polygons),bool))
    if kind=='Body':
        data.materials.append(detail)
        layer=data.uv_layers.active.data
        for poly in data.polygons:
            xx,yy,zz=poly.center
            if yy<-.098 and (xx/.075)**2+((zz-1.475)/.105)**2<1 and 1.399<zz<1.573:
                poly.material_index=1
                for i in poly.loop_indices:
                    px,py,pz=data.vertices[data.loops[i].vertex_index].co
                    layer[i].uv=((497+px*933)/994,1-(164-(pz-1.475)*917)/1582)
    obj=bpy.data.objects.new('Ponyeo_'+kind,data)
    scene.collection.objects.link(obj)
    obj.parent=rig
    obj.modifiers.new('Skin','ARMATURE').object=rig
    groups={}
    for vert in data.vertices:
        xx,yy,zz=vert.co
        w=weights(kind,xx,yy,zz)
        if kind=='Hair':
            # Sweep the loose ends behind the jacket to give the shoulders clearance.
            vert.co.y+=smooth((1.39-zz)/.25)*(.024+.054*smooth((abs(xx)-.10)/.10))
        if kind=='Fringe':
            vert.co.y-=.008*smooth((1.41-zz)/.135)
        w=sorted(((k,val) for k,val in w.items() if val>1e-5),key=lambda a:-a[1])[:4]
        total=sum(val for k,val in w)
        assert total>0
        for k,val in w:
            if k not in groups:groups[k]=obj.vertex_groups.new(name=k)
            groups[k].add([vert.index],val/total,'REPLACE')
    data.update()
    return obj
body=build_skin('Body',~hair&~fringe)
mane=build_skin('Hair',hair)
bangs=build_skin('Fringe',fringe)
del pixels,uv,faces,v
print('unused bones',[b.name for b in rig.data.bones if not any(b.name in o.vertex_groups for o in (body,mane,bangs))])
scene.render.engine='CYCLES'
scene.cycles.samples=3
scene.cycles.use_denoising=False
scene.world=bpy.data.worlds.new('Studio')
scene.world.color=(.125,.156,.21)
scene.view_settings.view_transform='Standard'
cam=bpy.data.objects.new('Portrait',bpy.data.cameras.new('Portrait'))
scene.collection.objects.link(cam)
scene.camera=cam
cam.data.type='ORTHO'
scene.render.resolution_percentage=100

def view(name,angle=0,target=(0,0,.825),size=1.79,width=576,height=900):
    scene.render.resolution_x=width
    scene.render.resolution_y=height
    a=math.radians(angle)
    direction=Vector((math.sin(a),-math.cos(a),.018))
    cam.location=Vector(target)+direction*4
    cam.rotation_euler=(-direction).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=size
    scene.render.filepath=str(work/(name+'.png'))
    bpy.ops.render.render(write_still=True)
if '--inspect' in sys.argv:
    view('face',0,(0,-.06,1.45),.45,520,520)
    view('profile',55,(0,-.06,1.40),.6,480,560)
    view('raw')
    view('rear',135)

# Bake parent-relative quaternions from character-space targets. Keep the foot
# targets fixed throughout weight shifts and during the seated transition.
scene.render.fps=30
rig.animation_data_create()
actions={}
pb=rig.pose.bones
rest={b.name:b.matrix_local.to_quaternion() for b in rig.data.bones}
offset={b.name:b.head_local.copy() for b in rig.data.bones}
vec={b.name:b.tail_local-b.head_local for b in rig.data.bones}
X,Y,Z=Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1))
sin,cos=math.sin,math.cos
def rotate(x=0,y=0,z=0):
    return Quaternion(Z,z)@Quaternion(Y,y)@Quaternion(X,x)
def aim(n,d):
    return vec[n].rotation_difference(Vector(d).normalized())
def pose(clip,t):
    phase=math.tau*t
    walk=float(clip=='Walk')
    talk=float(clip=='Talk')
    sit={'SitDown':smooth(t),'StandUp':1-smooth(t),'Seated':1}.get(clip,0)
    bend=sin(math.pi*sit)
    breath=sin(phase)
    gesture=talk*sin(phase*.5)**2
    lean=.026+.019*breath+.09*sit+.32*bend+.035*walk
    sway=.006*sin(phase)+.018*walk*sin(phase)
    twist=.04*sin(phase)+.15*gesture+.07*walk*cos(phase)
    drop=.002+.0016*breath+.355*sit+walk*(.008+.024*cos(phase)**2+.007*cos(phase))
    trans=Vector((sway,.319*sit,-drop))
    pb['Hips'].location=rest['Hips'].inverted()@trans
    Q={'Root':Quaternion(),'Hips':rotate(0,-.015*breath,-.055*walk*cos(phase)),
       'Spine':rotate(.55*lean,.015*breath,.52*twist),
       'Chest':rotate(lean,.024*breath,twist)}
    Q['Hem']=rotate(-1.04*sit-.24*bend-.14*walk*cos(phase)**2)
    yaw=.105*sin(phase)+.17*gesture
    pitch=.025+.027*cos(phase)+.13*talk*sin(2*phase)*sin(phase*.5)**2+.12*bend
    Q['Neck']=rotate((pitch+lean)*.5,.02*breath,(yaw+twist)*.5)
    Q['Head']=rotate(pitch,.048*breath,yaw)
    def point(n):
        parent=pb[n].parent
        if n=='Hips':return offset[n]+trans
        return point(parent.name)+Q[parent.name]@(offset[n]-offset[parent.name])
    for side,sign in sides:
        # Solve the knees in a forward-facing pole plane.
        th,sh,ft,to=['%s.%s'%(k,side) for k in ('Thigh','Shin','Foot','Toe')]
        start=point(th)
        step=phase+(0 if sign==1 else math.pi)
        stride=.166*walk*cos(step)
        lift=.072*walk*max(0,sin(step))**1.65
        end=offset[ft]+Vector((0,stride-.059*sit,lift))
        d=end-start
        a=vec[th].length
        c=vec[sh].length
        length=min(d.length,a+c-.0001)
        unit=d.normalized()
        pole=Vector((.024*sign,-1,0))
        across=(pole-unit*unit.dot(pole)).normalized()
        h=(a*a-c*c+length*length)/(2*length)
        knee=start+unit*h+across*math.sqrt(max(0,a*a-h*h))
        Q[th]=aim(th,knee-start)
        Q[sh]=aim(sh,start+unit*length-knee)
        Q[ft]=rotate(.13*walk*max(0,sin(step))*cos(step))
        Q[to]=Q[ft]
        shoulder,upper,lower,hand=['%s.%s'%(k,side) for k in ('Shoulder','UpperArm','Forearm','Hand')]
        Q[shoulder]=Q['Chest']@rotate(0,-sign*.025*breath,0)
        raise_arm=gesture if side=='R' else .13*gesture
        swing=-walk*sign*.39*cos(phase)
        Q[upper]=rotate(0,0,twist)@aim(upper,(sign*(.378+.05*breath),.075+swing-.34*raise_arm+.045*sit-.23*bend,-1))
        Q[lower]=rotate(0,0,twist)@aim(lower,(sign*(.064-.43*raise_arm-.32*sit),-.264+swing-.05*breath-.84*raise_arm-.87*sit,-1+1.86*raise_arm+.762*sit))
        axis=(Q[lower]@vec[lower]).normalized()
        Q[hand]=Quaternion(axis,sign*(1.26-.75*raise_arm+.96*sit))@Q[lower]@rotate(.105,sign*.055,0)
        for j,finger in enumerate(digits):
            for k in (1,2,3):
                n=finger+str(k)+'.'+side
                amount=(.078 if not j else .132+.028*j)*k*(1-.69*raise_arm)
                Q[n]=Q[hand]@rotate(-amount,sign*.018*j,0)
    # The roots follow the head. Lower lengths progressively lag the turn
    # and stay upright as gravity pulls the hair behind the jacket.
    for side,sg in sides+[('C',0)]:
        for j in range(1,6):
            u=j/5
            lag=phase-j*.42+sg*.32
            pitch_h=.075*u+.036*sin(lag*2)*u+walk*.11*u+.15*bend+.1*sit
            yaw_h=yaw*(1-u)+.09*sin(lag)*u
            Q['Hair_'+side+str(j)]=rotate(pitch_h,-.068*sin(lag)*u-.022*sg*u,yaw_h)
        if sg:
            for j in range(1,5):
                u=j/4
                Q['Fringe_'+side+str(j)]=rotate(-.026-.019*sin(phase-.3*j)+.14*bend,.028*sin(phase-.7*j),yaw*(1-u)+twist*u)
    for bone in pb:
        n=bone.name
        parent=Q[bone.parent.name] if bone.parent else Quaternion()
        bone.rotation_quaternion=rest[n].inverted()@parent.inverted()@Q[n]@rest[n]

for clip,count in [('Idle',96),('Talk',72),('Walk',30),('SitDown',42),('Seated',96),('StandUp',42)]:
    action=bpy.data.actions.new('Ponyeo_'+clip)
    actions[clip]=action
    action.use_fake_user=True
    rig.animation_data.action=action
    for frame in range(count+1):
        pose(clip,frame/count)
        for bone in pb:
            bone.keyframe_insert('rotation_quaternion',frame=frame+1,group=bone.name)
        pb['Hips'].keyframe_insert('location',frame=frame+1,group='Hips')
    track=rig.animation_data.nla_tracks.new()
    track.name=clip
    track.strips.new(clip,1,action)
    track.mute=True
def sample(clip,frame):
    rig.animation_data.action=actions[clip]
    scene.frame_set(frame)
if '--review' in sys.argv:
    for clip,f,angle in [('Idle',1,0),('Idle',23,48),('Idle',72,178),('Talk',37,-25),('Walk',4,80),('Seated',1,72)]:
        sample(clip,f)
        view(clip+str(f),angle)
    view('sit',15)
    sample('SitDown',25)
    view('half',-56)
    sample('Walk',1)
    view('step',-59)
    sample('Idle',12)
    view('nape',180,(0,.09,1.42),.35,480,480)

if '--export' in sys.argv:
    out=art
    out.mkdir(exist_ok=True,parents=True)
    import shutil
    shutil.copyfile(src/'Ponyeo_Front.png',out/'Ponyeo_Face.png')
    tex.filepath_raw=str(out/'Ponyeo_Color.png')
    tex.file_format='PNG'
    tex.save()
    for img in [tex,front]:
        if not img.packed_file:img.pack()
    rig.animation_data.action=None
    for track in rig.animation_data.nla_tracks:track.mute=False
    bpy.ops.object.select_all(action='DESELECT')
    for obj in (body,mane,bangs,rig):obj.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=str(out/'Ponyeo.fbx'),use_selection=True,
        object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim=True,
        bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,
        bake_anim_simplify_factor=0,axis_forward='-Z',axis_up='Y',path_mode='STRIP')
    for track in rig.animation_data.nla_tracks:track.mute=True
    sample('Idle',1)
    scene.frame_start,scene.frame_end=1,97
    view('Ponyeo',-12,(0,0,.84),1.79,940,1440)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    cam.hide_set(True)
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.shading.color_type='TEXTURE'
            space.shading.light='FLAT'
            space.region_3d.view_rotation=Quaternion(X,math.pi/2)
            space.region_3d.view_location=(0,0,.82)
            space.region_3d.view_distance=2.55
            space.region_3d.view_perspective='ORTHO'
    sys.path.insert(0,str(root/'Tools'))
    from ponyeo_props import add_props
    add_props()
    scene.render.filepath='//Ponyeo_Render.png'
    bpy.ops.wm.save_as_mainfile(filepath=str(src/'Ponyeo.blend'),compress=True)
    print('Baked',len(pb),'bones',list(actions))
