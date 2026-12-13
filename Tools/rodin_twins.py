"""Rebuild a playable Horora from the shaded Rodin export. Run after rodin_review.py."""
import bpy,bmesh,math,os,numpy as np
from runpy import run_path
from mathutils import Vector,Matrix,Quaternion
ROOT='C:/Repos/hxrxra_game'
ART=ROOT+'/Assets/Game/Art/Rodin/'
os.makedirs(ART,exist_ok=True)
src=bpy.data.scenes['Rodin_Source'].objects['model']
scene=bpy.data.scenes.get('Rodin_Game')
if scene:
    bpy.context.window.scene=bpy.data.scenes['Rodin_Source']
    for o in list(scene.objects):bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.scenes.remove(scene)
scene=bpy.data.scenes.new('Rodin_Game');bpy.context.window.scene=scene
base=bpy.data.objects['Horora_V2_Rig']
rig=base.copy();rig.data=base.data.copy();rig.name='Twins_Rig';rig.animation_data_clear();scene.collection.objects.link(rig)
for p in rig.pose.bones:p.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
eb=rig.data.edit_bones
for b in list(eb):
    if b.name.startswith(('Hair_','Thumb','Index','Middle','Ring','Little')):eb.remove(b)
def joint(n,h,t,parent=None):
    b=eb.get(n) or eb.new(n);b.head=h;b.tail=t;b.roll=0
    if parent:b.parent=eb[parent]
joint('Hips',(0,0,.885),(0,0,1.01))
joint('Spine',(0,0,1.01),(0,0,1.13))
joint('Chest',(0,0,1.13),(0,.012,1.27))
joint('Neck',(0,.012,1.27),(0,0,1.353))
joint('Head',(0,0,1.353),(0,0,1.62))
for side,sg in [('L',1),('R',-1)]:
    joint('Thigh.'+side,(sg*.086,.009,.882),(sg*.097,.009,.522))
    joint('Shin.'+side,(sg*.097,.009,.522),(sg*.118,.03,.09))
    joint('Foot.'+side,(sg*.118,.03,.09),(sg*.118,-.107,.04))
    joint('UpperArm.'+side,(sg*.119,.015,1.257),(sg*.252,.004,1.056))
    joint('Forearm.'+side,(sg*.252,.004,1.056),(sg*.381,-.01,.874))
    joint('Hand.'+side,(sg*.381,-.01,.874),(sg*.428,-.008,.818))
    for j,(x,y,z) in enumerate([(.416,-.038,.814),(.426,-.014,.817),(.431,.008,.821),(.433,.028,.824),(.391,-.043,.842)]):
        name=['Index','Middle','Ring','Little','Thumb'][j]
        a=Vector((sg*x,y,z));d=Vector((sg*.028,-.002,-.025)) if j<4 else Vector((sg*.006,-.017,-.024))
        if side=='R':
            axis=Vector((-.65,0,-.76)).normalized()
            a=Vector((-.381,-.01,.874))+axis*(.067 if j<4 else .029)+Vector((0,(j-1.5)*.016 if j<4 else -.022,0))
            d=axis*.031 if j<4 else axis*.021+Vector((0,-.014,0))
        for k in range(2):joint(name+str(k+1)+'.'+side,a+k*d,a+(k+1)*d,'Hand.'+side if k==0 else name+'1.'+side)
    for j,z in enumerate([1.57,1.408,1.245,1.082,.919]):
        joint('Hair_'+side+str(j+1),(sg*.2,.075,z),(sg*.2,.075,z-.163),'Head' if j==0 else 'Hair_'+side+str(j))
# Hand basis: along the palm, across the palm towards the thumb, normal.
w=Vector((.381,-.01,.874));u=Vector((.65,0,-.76)).normalized();v=Vector((0,-1,0));n=v.cross(u)
grip=w+.060*u+.027*n+.012*v
joint('TorchGrip',grip,grip+v*.08)
joint('TorchLens',grip+v*.105,grip+v*.12)
joint('TorchAim',grip+v*.20,grip+v*.22)
bpy.ops.object.mode_set(mode='OBJECT')
m=src.data.copy();bm=bmesh.new();bm.from_mesh(m);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
low=min(q.co.z for q in bm.verts);factor=1.65/(max(q.co.z for q in bm.verts)-low)
for q in bm.verts:q.co.z-=low;q.co*=factor
bm.to_mesh(m);bm.free();m.update()
def array(seq,key,width,dtype=np.float32):
 a=np.empty(len(seq)*width,dtype);seq.foreach_get(key,a);return a.reshape(-1,width)
a=array(m.vertices,'co',3);f=array(m.loops,'vertex_index',1,np.int32).reshape(-1,3)
uv=array(m.uv_layers.active.data,'uv',2).reshape(-1,3,2)
img=bpy.data.images['shaded'];img.filepath_raw=ART+'Horora_Color.png';img.file_format='PNG';img.save()
pixels=np.empty(4*2048*2048,np.float32);img.pixels.foreach_get(pixels);pixels=pixels.reshape(2048,2048,4)
ij=np.clip((uv.mean(1)*2048).astype(int),0,2047)
r,g,b=pixels[ij[:,1],ij[:,0],:3].T
x,y,z=a[f].mean(1).T;ax=abs(x)
pink=(r>g*1.5)&(b>g*1.08)&(r>.075)
dist=np.sqrt((.824*(ax-.119)+.566*(z-1.257))**2+(y-(z-.98)*.065)**2)
outer=(ax>.151)&(ax<.402)&(z>.739)&(ax>np.maximum(.151,.212-(z-.735)*.38))
hair=outer&(pink|((dist>.057)&(z<1.119)&(ax<.37))|((y>.069)&(ax>.161)&(z>.86))|(z>1.306))
hair|=(ax>.151)&(ax<.39)&(z>.74)&pink
hair|=(ax>.32)&(ax<.401)&(y>.023)&(z>.953)
hair&=~((ax>.355)&(z<.935))
hair|=(ax>.235)&(z>1.113)&(z<1.31)&(y>.014)
hair|=(ax>.238)&(z>1.125)&(z<1.31)
hair&=~((z<.938)&(ax<.222)&(b>r*.8)&(r<.4))
hair&=~((z<.938)&(ax<.22)&~pink)
# Topological cleanup across UV seams. Keep the two main tails and fill the tiny holes inside each.
adj=[[] for _ in f];edges={}
for i,(aa,bb,cc) in enumerate(f.tolist()):
 for l,h in [(aa,bb),(bb,cc),(cc,aa)]:
    key=(min(l,h),max(l,h))
    if key in edges:
        other=edges[key];adj[i].append(other);adj[other].append(i)
    else:edges[key]=i
def islands(mask):
 left=set(np.flatnonzero(mask).tolist())
 while left:
    q=[left.pop()]
    for i in q:
        for j in adj[i]:
            if j in left:left.remove(j);q.append(j)
    yield q
for q in islands(hair):
 if len(q)<120 or np.ptp(z[q])<.15:hair[q]=False
for q in islands(~hair):
 if len(q)<1200:hair[q]=True
for i in range(3):hair=np.array([sum(hair[j] for j in row)>=2 for row in adj])
mat=bpy.data.materials.new('Twins_Colored');mat.use_nodes=True
nodes=mat.node_tree.nodes;links=mat.node_tree.links
tex=nodes.new('ShaderNodeTexImage');tex.image=img
em=nodes.new('ShaderNodeEmission');links.new(tex.outputs[0],em.inputs[0]);links.new(em.outputs[0],next(q for q in nodes if q.type=='OUTPUT_MATERIAL').inputs[0])
def skin(o):
 o.parent=rig;scene.collection.objects.link(o)
 mod=o.modifiers.new('Skin','ARMATURE');mod.object=rig
def assign(o,i,weights):
 for name,wt in weights.items():
    if wt>1e-6:(o.vertex_groups.get(name) or o.vertex_groups.new(name=name)).add([i],wt,'REPLACE')
def smooth(x):
 x=max(0.,min(1.,x));return x*x*(3-2*x)
def pair(b1,b2,t):return {b1:1-t,b2:t}
def forehead(x,y,z):
    # A smooth head-bound curve carries the eyebrows across the fringe.
    s=abs(x)
    line=1.489-6.2*(s-.046)**2
    amount=smooth((.055-abs(z-line))/.043)*smooth((.102-s)/.021)*smooth((s-.007)/.016)*smooth((-y-.055)/.025)
    return y+amount*((-.133+5.15*s*s-.33*(z-1.488))-y)
def side_uv(x,y,z):
    s=abs(x)
    if not (.063<s<.164 and -.20<y<-.015 and 1.354<z<1.586):return
    # Use the front strand from root to tip and wrap it around the temple.
    end=smooth((z-1.354)/.046)*smooth((1.586-z)/.066)
    hair=smooth((s-.072)/.039)*end
    top=smooth((1.48-z)/.084)
    px=925*s+hair*(6*top-420*max(0,s-.115))
    py=214-(z-1.433)*973+15*smooth((z-1.525)/.09)-hair*(26*top+4)
    tip=smooth((s-.067)/.018)*smooth((1.432-z)/.046)*smooth((z-1.354)/.026)
    py-=tip*8
    px+=tip*2
    return ((496+math.copysign(px,x))/992,1-py/1586)
for name,mask in [('Twins_Body',~hair),('Tail_L',hair&(x>0)),('Tail_R',hair&(x<0))]:
 ids,tri=np.unique(f[mask],return_inverse=True)
 data=bpy.data.meshes.new(name);data.from_pydata(a[ids].tolist(),[],tri.reshape(-1,3).tolist());data.update()
 layer=data.uv_layers.new(name='UVMap');layer.data.foreach_set('uv',uv[mask].ravel())
 bm=bmesh.new();bm.from_mesh(data)
 holes=[e for e in bm.edges if e.is_boundary]
 print(name,len(ids),'boundary edges',len(holes))
 if holes:
    caps=bmesh.ops.holes_fill(bm,edges=holes,sides=0)['faces']
    uvl=bm.loops.layers.uv.active
    for cap in caps:
        col=(.90,.265,.32) if name.startswith('Tail') else ((.98,.78,.71) if cap.calc_center_median().z<1.12 else (.90,.86,.865))
        if name.startswith('Tail') or cap.calc_center_median().z>1.34:col=(.95,.305,.39)
        if name=='Twins_Body' and cap.calc_center_median().z<.94 and abs(cap.calc_center_median().x)<.225:col=(.032,.025,.066)
        grid=pixels[::16,::16,:3]
        cy,cx=np.unravel_index(np.argmin(((grid-col)**2).sum(axis=-1)),grid.shape[:2])
        for loop in cap.loops:loop[uvl].uv=((cx*16+.5)/2048,(cy*16+.5)/2048)
    bmesh.ops.triangulate(bm,faces=caps);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 bm.to_mesh(data);bm.free();data.update();data.polygons.foreach_set('use_smooth',np.ones(len(data.polygons),bool))
 obj=bpy.data.objects.new(name,data);skin(obj);data.materials.append(mat)
 if name=='Twins_Body':
    # An inset lining behind the deep gaps of the pleated outer shell.
    bm=bmesh.new();bm.from_mesh(data);uvl=bm.loops.layers.uv.active
    grid=pixels[::8,::8,:3]
    cy,cx=np.unravel_index(np.argmin(((grid-(.018,.016,.046))**2).sum(axis=-1)),grid.shape[:2])
    prev=None
    for zz,rx,ry in [(.701,.174,.129),(.732,.168,.122),(.772,.16,.111),(.81,.15,.101),(.865,.139,.09),(.925,.116,.079)]:
        row=[bm.verts.new((rx*math.cos(j*math.tau/80),ry*math.sin(j*math.tau/80),zz)) for j in range(80)]
        if prev:
            for j in range(80):
                panel=bm.faces.new([prev[j-1],prev[j],row[j],row[j-1]])
                for l in panel.loops:l[uvl].uv=((cx*8+.5)/2048,(cy*8+.5)/2048)
        prev=row
    bm.to_mesh(data);bm.free();data.update()
 # Preserve detail on the curved face with an orthographic UV patch from the approved front design.
 if name=='Twins_Body':
    face=mat.copy();face.name='Twins_Face'
    front=bpy.data.images.load(ROOT+'/ArtSource/Rodin/Horora_Twins_Front.png',check_existing=True)
    next(n for n in face.node_tree.nodes if n.type=='TEX_IMAGE').image=front
    data.materials.append(face)
    lay=data.uv_layers.active.data
    brow_surface=set()
    for poly in data.polygons:
        cx,cy,cz=poly.center
        front_patch=cy<-.042 and ((cx/.105)**2+((cz-1.469)/.148)**2<1) and cz>1.336
        temple=.078<abs(cx)<.140 and cy<-.041 and 1.382<cz<1.537 and all(side_uv(*data.vertices[i].co) for i in poly.vertices)
        if front_patch or temple:
            if front_patch:brow_surface.update(poly.vertices)
            poly.material_index=1
            for li in poly.loop_indices:
                vx,vy,vz=data.vertices[data.loops[li].vertex_index].co
                px=496+vx*925
                py=214-(vz-1.433)*973+15*smooth((vz-1.525)/.09)
                lay[li].uv=side_uv(vx,vy,vz) or (px/992,1-py/1586)
 else:
    lay=data.uv_layers.active.data
    for poly in data.polygons:
        if poly.center.z>1.43:continue
        u0,v0=lay[poly.loop_start].uv
        rr,gg,bb=pixels[int(v0*2048)%2048,int(u0*2048)%2048,:3]
        if gg>rr*.66 or bb<gg*.97 or rr<.09 or (abs(u0-(cx*16+.5)/2048)<.0001 and abs(v0-(cy*16+.5)/2048)<.0001):
            if len(data.materials)<2:
                highlight=mat.copy();highlight.name='Twins_Locks'
                next(n for n in highlight.node_tree.nodes if n.type=='TEX_IMAGE').image=bpy.data.images.load(ROOT+'/ArtSource/Rodin/Horora_Twins_Rear.png',check_existing=True)
                data.materials.append(highlight)
            poly.material_index=1
            for li in poly.loop_indices:
                vx,vy,vz=data.vertices[data.loops[li].vertex_index].co
                center=.19+.085*math.sin(max(0,min(1,(1.42-vz)/.7))*math.pi*.8)
                # Sample the central ribbons from the unobstructed rear view.
                py=max(200,min(635,1558-vz*940))
                strand=np.interp(py,[200,300,400,500,600,635],[190,198,224,257,266,266])
                px=496+(1 if vx>0 else -1)*(strand+max(-21,min(21,(abs(vx)-center)*360)))
                lay[li].uv=(px/992,1-py/1586)
 armverts=set()
 if name=='Twins_Body':
    neighbors=[[] for _ in data.vertices]
    for e in data.edges:
        i,j=e.vertices;neighbors[i].append(j);neighbors[j].append(i)
    def flood(seed,accept):
        ids={v.index for v in data.vertices if seed(v.co)}
        queue=list(ids)
        for i in queue:
            for j in neighbors[i]:
                if j not in ids and accept(data.vertices[j].co):queue.append(j);ids.add(j)
        return ids
    armverts=flood(lambda v:abs(v.x)>.415,lambda v:abs(v.x)>.108 and .735<v.z<1.32)
 for q in data.vertices:
    xx,yy,zz=q.co;side='L' if xx>0 else 'R';xx=abs(xx)
    if name=='Twins_Body' and yy<-.057 and 1.36<zz<1.468 and xx<.078:
        # Relax the deep generated eye sockets without flattening the nose.
        blend=smooth((.078-xx)/.022)*smooth((zz-1.37)/.035)*smooth((1.468-zz)/.024)*smooth((xx-.007)/.024)
        q.co.y+=.72*blend*(-.106+xx*xx*4.14-yy)
    if name.startswith('Tail'):
        t=min(4.999,max(0,(1.57-zz)/.163));j=int(t)
        names=['Head']+['Hair_'+side+str(k) for k in range(1,6)]
        weights=pair(names[j],names[j+1],smooth(t-j))
    elif q.index in armverts:
        d=(xx-.119)*.566+(1.257-zz)*.824
        if d<.16:weights=pair('Chest','UpperArm.'+side,smooth((xx-.108)/.069+(max(0,d-.085)/.075)**2))
        elif d<.35:weights=pair('UpperArm.'+side,'Forearm.'+side,smooth((d-.175)/.13))
        elif d<.505:weights=pair('Forearm.'+side,'Hand.'+side,smooth((d-.426)/.065))
        else:
            finger='Thumb' if yy<-.04 and xx<.416 else 'Index' if yy<-.024 else 'Middle' if yy<-.002 else 'Ring' if yy<.02 else 'Little'
            t=(d-.509)/.044
            if finger=='Thumb':t=(d-.488)/.04
            weights=pair('Hand.'+side,finger+'1.'+side,smooth(t)) if t<1 else pair(finger+'1.'+side,finger+'2.'+side,smooth(t-1))
    elif zz>1.275:weights=pair('Neck','Head',smooth((zz-1.275)/.048))
    elif zz<.615:
        # Align the generated calf with the actual kneecap, retaining the patella contour.
        blend=smooth((zz-.33)/.115)*smooth((.61-zz)/.075)
        old=np.interp(zz,[.43,.46,.49,.52,.55,.59],[.033,.030,.018,.003,0,0])
        q.co.y+=blend*(.025-.022*smooth((zz-.43)/.128)-old)
        q.co.x-=(1 if side=='L' else -1)*blend*.011*(1-smooth((zz-.46)/.08))
        # The back of the knee folds in a smaller area than the front.
        width=.069+.048*smooth((.06-yy)/.091)
        weights=pair('Foot.'+side,'Shin.'+side,smooth((zz-.067)/.087)) if zz<.26 else pair('Shin.'+side,'Thigh.'+side,smooth(.5+(zz-.522)/width))
    elif zz<.988:
        # The pleats follow the near leg as a panel, not individual points of bare skin.
        # The Rodin skirt and thighs share edges. Transition by radius to
        # avoid hard discontinuities along welded pleats and at the hem.
        radius=math.hypot(xx,yy*1.23)
        cloth=smooth((radius-.107)/.079)*smooth((zz-.641)/.041)
        # Leave room for the leading thigh under the front pleats.
        q.co.y-=.016*smooth((-yy-.082)/.043)*smooth((.918-zz)/.151)*smooth((zz-.65)/.032)
        wt=(1-.10*cloth)*smooth((.965-zz)/.187)
        spread=.035+.050*cloth
        left=smooth(.5+q.co.x/(2*spread))
        weights={'Hips':1-wt,'Thigh.L':wt*left,'Thigh.R':wt*(1-left)}
    elif zz<1.074:weights=pair('Hips','Spine',smooth((zz-.988)/.084))
    elif zz<1.23:weights=pair('Spine','Chest',smooth((zz-1.074)/.081))
    else:weights=pair('Chest','Neck',smooth((zz-1.23)/.045)*(1-smooth((xx-.052)/.06)))
    if name=='Twins_Body' and q.index in brow_surface:q.co.y=forehead(*q.co)
    assign(obj,q.index,weights)
 if name=='Twins_Body':
    # The generator welded hair to both elbows. Replace the damaged sections
    # with continuous tapered sleeves of skin, recessed into cuff and wrist.
    bm=bmesh.new();bm.from_mesh(data);bm.verts.ensure_lookup_table()
    remove=set()
    for i in armverts:
        q=bm.verts[i];xx,yy,zz=q.co;d=(abs(xx)-.119)*.566+(1.257-zz)*.824
        if abs(xx)>.124 and (d>.022 or abs(xx)>.134):remove.add(q)
    for q in bm.verts:
        x0,y0,z0=q.co
        if abs(x0)>.134 and 1.095<z0<1.337 and q not in remove:remove.add(q)
    bmesh.ops.delete(bm,geom=list(remove),context='VERTS');bm.to_mesh(data);bm.free();data.update()
# Continuous elliptical lofts between arm, wrist and palm. Values in metres.
skinmat=mat.copy();skinmat.name='Tailored'
colors=[((.77,.385,.327),(1,.872,.824)),((.48,.36,.40),(1,.967,.973)),((.067,.059,.134),(.268,.254,.365)),((.61,.566,.62),(1,.98,.98)),((.65,.232,.245),(.99,.735,.722))]
atlas=bpy.data.images.new('ClothPalette',width=256,height=512,alpha=False)
row=np.linspace(0,1,256)[:,None]
stamp=np.ones((512,256,4),dtype=np.float32)
for j,(lo,hi) in enumerate(colors):
 stamp[j*100:(j+1)*100,:,:3]=np.array(lo)*(1-row)+np.array(hi)*row
atlas.pixels.foreach_set(stamp.ravel());atlas.filepath_raw=ART+'Horora_Tailor.png';atlas.file_format='PNG';atlas.save();atlas.pack()
next(node for node in skinmat.node_tree.nodes if node.type=='TEX_IMAGE').image=atlas
vv=[];ff=[];ww=[];coords=[]
def vert(point,weight,color=0,tone=.84):
 vv.append(point[:]);ww.append(weight);coords.append((max(.03,min(.97,tone)),(color*100+50)/512));return len(vv)-1
def link(a,b,loop=True):
 for j in range(0 if loop else 1,len(a)):
    ff.append((a[j-1],a[j],b[j],b[j-1]))
def loft(rows,across,kind=0,count=20,finger=False,torch_palm=False):
 tangent=across.copy()
 for i,(p,rx,ry,weight,*rest) in enumerate(rows):
    axis=(rows[min(i+1,len(rows)-1)][0]-rows[max(0,i-1)][0]).normalized()
    tangent=(tangent-axis*axis.dot(tangent)).normalized()
    normal=axis.cross(tangent);ring=[]
    for j in range(count):
        a=j*math.tau/count;h=math.cos(a);k=math.sin(a)
        col=rest[0] if rest else kind
        value=rest[1] if len(rest)>1 else .8
        value+=.115*normal.dot(Vector((.35,-.7,.7)))*k+.08*h
        if finger:
            crease=.36*abs(h)**4+.047*(i%4==0)
            if finger=='thumb':
                value=.79+(.6*(value-.79)-.48*crease)*smooth(i/10)
            else:value-=crease
        if kind==1:value+=.066*math.sin(7*a+i*.25)
        point=p+rx*h*tangent+ry*k*normal
        if torch_palm:
            # Blend the base of the thumb into the thenar pad, behind the handle.
            dist=(point-w).dot(u)
            pad=math.exp(-((dist-.024)/.017)**2)*max(0,-.62*h-.785*k)**3
            point+=pad*(.013*n-.005*v)
            value-=.08*pad
        ring.append(vert(point,weight,col,value))
    if i:link(prev,ring)
    else:ff.append(tuple(reversed(ring)))
    prev=ring
 ff.append(tuple(prev))
def spline(points):
 out=[]
 for j in range(len(points)-1):
    a,b,c,d=[points[min(len(points)-1,max(0,j+k))] for k in (-1,0,1,2)]
    for t in (0,.5):
        out.append(.5*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
 return out+[points[-1]]
def digit(points,radii,basis,bone,scale=1,thumb=False):
 path=spline(points);rad=spline(radii)
 loft([(pt,rad[i]*scale,rad[i]*scale*.977,bone(i/2),0,.798) for i,pt in enumerate(path)],basis,count=14,finger='thumb' if thumb else True)
for side,sg in [('L',1),('R',-1)]:
 arm=rig.data.bones['UpperArm.'+side];fore=rig.data.bones['Forearm.'+side]
 upper=arm.head_local;elbow=fore.head_local;wrist=fore.tail_local
 axis=(elbow-upper).normalized();across=Vector((0,-1,0))
 rows=[]
 for i,(t,r,c,light) in enumerate([(-.038,.018,1,.63),(-.026,.035,1,.73),(-.014,.044,1,.84),(.004,.051,1,.88),(.024,.055,1,.89),(.053,.055,1,.87),(.089,.056,1,.84),(.126,.062,1,.84),(.13,.063,1,.41),(.132,.064,1,.77),(.134,.064,1,.93),(.151,.067,1,.87),(.155,.068,1,.75),(.1555,.062,1,.39),(.15,.057,1,.26),(.139,.024,1,.31)]):
    blend=smooth((t+.039)/.11)
    rows.append((upper+axis*t,r*1.075,r,pair('Chest',arm.name,blend),c,light))
 loft(rows,across,1,40)
 rows=[]
 for t,r in [(.4,.022),(.55,.034),(.69,.034),(.79,.031),(.88,.030),(.95,.030),(1,.03)]:
    rows.append((upper.lerp(elbow,t),r,r,pair(arm.name,fore.name,smooth((t-.76)/.48))))
 for t,r in [(.06,.032),(.14,.033),(.21,.034),(.34,.032),(.5,.028),(.67,.024),(.79,.021),(.88,.019),(.934,.018),(.972,.018),(1,.018)]:
    weights=pair(arm.name,fore.name,smooth((t+.24)/.48)) if t<.32 else pair(fore.name,'Hand.'+side,smooth((t-.87)/.24))
    if side=='L':r+=.0028*smooth((t-.72)/.26)
    rows.append((elbow.lerp(wrist,t),r+.002,r-.002,weights))
 axis=Vector((sg*.65,0,-.76)).normalized();normal=v.cross(axis)
 hand={'Hand.'+side:1}
 if side=='L':phone_palm=len(vv)+28*len(rows)
 for t,width,depth,dz in [(.007,.025,.020,.0),(.016,.027,.019,.001),(.028,.031,.018,.002),(.039,.034,.016,.001),(.055,.034,.012,0),(.061,.032,.010,0),(.065,.028,.009,0),(.069,.018,.006,0)]:
    q=wrist+axis*t+normal*dz
    if side=='L':
        q+=v*(.010*smooth(t/.06))+normal*(.004*smooth(t/.054))
        width-=.002*smooth(t/.05)
    rows.append((q,width,depth,pair(fore.name,'Hand.'+side,smooth(.56+t/.05))))
 loft(rows,across,count=28,torch_palm=side=='L')
def held(i):return {'Hand.L':1.}
phone_starts=[]
for j,lab in enumerate(['Index','Middle','Ring','Little']):
 first=lab+'1.R';second=lab+'2.R';bone=rig.data.bones[first]
 direction=(bone.tail_local-bone.head_local).normalized()
 length=[.069,.075,.067,.053][j]
 def bend(t):
    return pair('Hand.R',first,smooth(t/2)) if t<=2 else pair(first,second,smooth((t-3)/2.3))
 pts=[bone.head_local+direction*(t*length)+v*((1.45-j)*.0065*t)+normal*(.006*t*t) for t in (-.23,-.08,.076,.26,.39,.54,.72,.87,.95,1.)]
 digit(pts,[.009,.0089,.0083,.0076,.0079,.0072,.0066,.0065,.0053,.002],v,bend,[1,1,.95,.83][j])
 # Outer knuckle, middle and distal joint wrap a 30mm handle. Stagger by finger length.
 # v points towards the lens. In this raised left grip the index is at the rear.
 offset=[-.024,-.0078,.008,.0225][j]
 pts=[grip+v*(offset*(.73+.27*smooth(t/3))+(j-1.5)*.0007*t/10)+u*(du+[0,.001,-.001,-.004][j])+n*dn for t,(du,dn) in enumerate([(-.023,-.024),(-.008,-.026),(.004,-.025),(.014,-.019),(.020,-.012),(.022,0),(.019,.011),(.013,.0175),(.003,.020),(-.006,.0195),(-.010,.018)])]
 phone_starts.append(len(vv))
 digit(pts,[.005,.0084,.0082,.008,.0079,.0078,.0074,.0072,.007,.0063,.0038],v,held,[1,1,.95,.845][j])
rw=rig.data.bones['Hand.R'].head_local
pts=[rw+axis*a+v*b+normal*c for a,b,c in [(.014,.011,.003),(.026,.019,.005),(.036,.028,.008),(.047,.036,.013),(.057,.042,.018),(.067,.045,.024),(.074,.045,.027),(.078,.044,.029)]]
digit(pts,[.012,.014,.012,.0098,.009,.0087,.007,.003],normal,lambda i:pair('Hand.R','Thumb1.R',smooth((i-2)/4)))
# Start inside the heel of the palm, pass beneath the barrel and oppose the index.
pts=[grip+u*a+v*b+n*c for a,b,c in [(-.047,-.013,-.025),(-.040,-.021,-.018),(-.033,-.026,-.009),(-.026,-.028,.002),(-.021,-.027,.013),(-.016,-.022,.022),(-.011,-.014,.027),(-.007,-.006,.028),(-.005,-.002,.028)]]
phone_thumb=len(vv)
digit(pts,[.008,.012,.012,.010,.009,.0083,.008,.007,.004],u,held,thumb=True)
# Faced sailor collar. Dedicated mesh loops carry the white piping through both corners.
def collar(x,z,lift=0):
    y=.1132-1.98*x*x-2.76*(z-1.192)**2
    if z>1.277:y-=.006*smooth((z-1.277)/.036)
    return Vector((x,y+lift,z))
def bib(z,pad,depth,col,val,prev=None):
 width=.117-pad+.114*(z-1.19)
 ring=[vert(collar(width*j/24,z,depth),{'Chest':1},col,val-.09*abs(j/24)) for j in range(-24,25)]
 if prev:link(prev,ring,False)
 return ring
zbase=1.168
zs=[zbase+j*.004 for j in range(35)]
last=None
for z0 in zs:last=bib(z0,0,0,2,.75,last)
for pad in [.010,.0185]:
 lo=zbase+pad;hi=lo+.0042
 last=bib(lo,pad,.00085,3,.91);bib(hi,pad,.00085,3,.91,last)
 for sg in [-1,1]:
    prev=None
    for j in range(33):
        z0=hi+(1.304-hi)*j/32
        width=.117-pad+.114*(z0-1.19)
        row=[vert(collar(sg*(width-a),z0,.00085),{'Chest':1},3,.91) for a in [0,.0042]]
        if prev:link(prev,row,False)
        prev=row
for sign in [-1,1]:
 last=None
 for j,z0 in enumerate(zs):
    edge=.117+.114*(z0-1.19)
    row=[vert(collar(sign*edge,z0,-a),{'Chest':1},2,.37) for a in [0,.016]]
    if last:link(last,row,False)
    last=row
last=bib(zbase,0,0,2,.43);bib(zbase,0,-.022,2,.21,last)
geo=bpy.data.meshes.new('Tailoring');geo.from_pydata(vv,[],ff);geo.update()
lay=geo.uv_layers.new(name='UVMap')
for l in geo.loops:lay.data[l.index].uv=coords[l.vertex_index]
bm=bmesh.new();bm.from_mesh(geo);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(geo);bm.free();geo.update()
piece=bpy.data.objects.new('Skin_L',geo);skin(piece);geo.materials.append(skinmat)
for i,wwt in enumerate(ww):assign(piece,i,wwt)
# The rigid left grip needs a separate pose for the smartphone cutscene.
mobile_coords=np.array(vv,dtype=np.float32)
run_path(ROOT+'/Tools/rodin_mobile_grip.py')['mobile_shape'](mobile_coords,phone_starts,phone_thumb,phone_palm)
piece.shape_key_add(name='Basis')
piece.shape_key_add(name='MobileGrip').data.foreach_set('co',mobile_coords.ravel())
for tag,offset,depth,radius in [('Grip',-.008,.122,.015),('Head',.073,.052,.025),('Lens',.101,.005,.022)]:
 bpy.ops.mesh.primitive_cylinder_add(vertices=32,radius=radius,depth=depth,location=grip+v*offset,rotation=(math.pi/2,0,0))
 o=bpy.context.object;o.name='Torch_'+tag;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 o.parent=rig;o.vertex_groups.new(name='TorchGrip').add(range(len(o.data.vertices)),1,'REPLACE')
 o.modifiers.new('Skin','ARMATURE').object=rig;o.data.materials.append(bpy.data.objects['Torch_'+tag].data.materials[0])
print('Rig complete')
