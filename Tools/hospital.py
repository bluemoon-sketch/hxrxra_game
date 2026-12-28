"""Blender hospital kit. Coordinates are metres (east, height, north)."""
import bpy, math, os, sys, random, json, numpy as np, bmesh
from mathutils import Vector
from collections import defaultdict
R='C:/Repos/hxrxra_game'; OUT=R+'/Assets/Game/Art/Hospital/'; SRC=R+'/ArtSource/Hospital/'
os.makedirs(OUT,exist_ok=True);os.makedirs(SRC,exist_ok=True)
def workshop(name):
 old=bpy.data.scenes.get(name)
 if old:
  bpy.context.window.scene=bpy.data.scenes['Rodin_Game']
  for o in list(old.objects):bpy.data.objects.remove(o,do_unlink=True)
  bpy.data.scenes.remove(old)
 s=bpy.data.scenes.new(name);bpy.context.window.scene=s;return s
s=workshop('Haewol')
palette=dict(Ivory='b6b4a5',Sea='486869',Skirt='273f42',Nickel='77888a',Rusty='754a38',Terrazzo='8b908b',Plinth='38464c',Teal='15545a',Lamp='dfedcc',Curtain='769598',Linen='b6bbae',Mattress='708284',Enamel='ced3c6',Ink='1b242b',Blood='862c32',Coral='d36643',Oak='785440',Card='c3ad89',Bottle='af7950',Mirror='415964',Exit='56897e',Wet='26343c',Puddle='435565',Needles='17332d',Fern='30513a',Bark='3d352f',Loam='1c2925',Frost='537784',GlassDoor='699296',Letter='eef3df',Warm='ffb46c',Cross='ed3944',Moon='cedeef',Rain='93b9d3',Window='152832',Blue='3b6385',Mauve='785166',Gold='ad8751',Stain='545849')
palette.update(Backlit='26d182',ExitPrint='eefff2',Paper='e6dfc8',Print='242d30',WardStone='ffffff',Chalk='e2decd',Glaze='b8c7c1',Reflect='ffffff',Trim='61736e',Plate='285054',Jade='497268')
def mat(k):
 m=bpy.data.materials.get('HW_'+k) or bpy.data.materials.new('HW_'+k)
 m.diffuse_color=tuple((int(palette[k][i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
 return m
M={k:mat(k) for k in palette}
font=bpy.data.fonts.load('C:/Windows/Fonts/malgunbd.ttf',check_existing=True)
def start(name):
 global objs,parts,info,asset,wall_ends,wall_caps
 wall_ends=defaultdict(list);wall_caps=defaultdict(list)
 asset=name;objs=[];parts=defaultdict(lambda:[[],[],[]]);info=dict(boxes=[],rooms=[],doors=[],lights=[],panels=[],fixtures=[])
def prop(name,x,y,z,yaw=0,width=1,height=1,depth=1):
 item=dict(name=name,x=x,y=y,z=z,yaw=yaw,width=width,height=height)
 if depth!=1:item['depth']=depth
 info['fixtures'].append(item)
def vec(p):return (-p[0],-p[2],p[1])
def add(m,vs,fs):
 a,b,c=parts[m];n=len(a);a.extend(map(vec,vs));b.extend([tuple(n+i for i in f) for f in fs])
def block(x,y,z,w,h,l,k='Ivory',solid=False,angle=0):
 v=[];sn=math.sin(angle);cs=math.cos(angle)
 for iy in [-1,1]:
  for ix,iz in [(-1,-1),(1,-1),(1,1),(-1,1)]:
   v.append((x+(ix*w*cs+iz*l*sn)/2,y+iy*h/2,z+(iz*l*cs-ix*w*sn)/2))
 add(k,v,[(3,2,1,0),(4,5,6,7)]+[(i,(i+1)%4,(i+1)%4+4,i+4) for i in range(4)])
 if solid:bounds(x,y,z,w,h,l)
def bounds(x,y,z,w,h,l):info['boxes'].append(dict(center=[x,y,z],size=[w,h,l]))
def tube(a,b,r,k='Nickel',end=None,n=8):
 a=Vector(a);b=Vector(b);axis=(b-a).normalized();u=axis.orthogonal().normalized();v=axis.cross(u)
 vs=[p+rad*(math.cos(i*math.tau/n)*u+math.sin(i*math.tau/n)*v) for p,rad in [(a,r),(b,r if end is None else end)] for i in range(n)]
 add(k,vs,[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)])
def oval(x,y,z,rx,ry,rz,k,n=12):
 vs=[];fs=[]
 for j in range(7):
  a=-math.pi/2+math.pi*j/6
  for i in range(n):
   t=i*math.tau/n;vs.append((x+rx*math.cos(t)*math.cos(a),y+ry*math.sin(a),z+rz*math.sin(t)*math.cos(a)))
   if j:
    p=(j-1)*n+i;q=(j-1)*n+(i+1)%n;fs.append((p,q,q+n,p+n))
 add(k,vs,fs)
def letters(text,x,y,z,size,face=0,k='Letter'):
 # Default faces south. +/-1 faces east/west.
 cr=bpy.data.curves.new('Type','FONT');cr.body=text;cr.font=font;cr.align_x='CENTER';cr.align_y='CENTER';cr.size=size;cr.resolution_u=3
 ob=bpy.data.objects.new('Type',cr);s.collection.objects.link(ob)
 geo=ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
 vs=[]
 for p in geo.vertices:
  a,b,_=p.co;vs.append((x+(-a if face==2 else a if face==0 else 0),y+b,z+(a*face if abs(face)==1 else 0)))
 add(k,vs,[f.vertices[:] if face in [1,-1] else tuple(reversed(f.vertices[:])) for f in geo.polygons]);bpy.data.objects.remove(ob,do_unlink=True);bpy.data.curves.remove(cr)
def counter_signs():
 # Use a shared atlas and the existing Ward*_Plate renderer for all six signs.
 # Coordinates are measured from the embedded Rodin mesh bounds in Blender.
 global counter_models
 if 'counter_models' not in globals():
  counter_models=[]
  atlas=np.empty((1024,2048,4),dtype='f')
  for index,name in enumerate(('CashierStand','CashierNumber')):
   src=workshop('Counter_'+name)
   bpy.ops.import_scene.gltf(filepath=R+'/ArtSource/Rodin/'+name+'.glb')
   ob=next(o for o in src.objects if o.type=='MESH')
   mesh=ob.data
   image=next(t.image for t in mesh.materials[0].node_tree.nodes if t.type=='TEX_IMAGE')
   image.scale(1024,1024)
   pixels=np.empty(1024*1024*4,dtype='f');image.pixels.foreach_get(pixels)
   atlas[:,index*1024:(index+1)*1024]=pixels.reshape(1024,1024,4)
   points=np.array([ob.matrix_world@v.co for v in mesh.vertices])
   points=(points-points.min(0))/np.ptp(points,axis=0)
   uv=[((index+loop.uv.x)*.5,loop.uv.y) for loop in mesh.uv_layers.active.data]
   counter_models.append((points,[f.vertices[:] for f in mesh.polygons],uv))
   bpy.context.window.scene=s
  texture=bpy.data.images.new('CounterSigns',width=2048,height=1024)
  texture.pixels.foreach_set(atlas.ravel());texture.filepath_raw=OUT+'CounterSigns.png'
  texture.file_format='PNG';texture.save()
 vs,fs,coords=parts['Plate']
 for index,(points,faces,uv) in enumerate(counter_models):
  for number,x in enumerate((-3.029,0,3.029),1):
   # Lettering follows the enamel inset, including the backward rake of the stand.
   if index==0:
    size=(.342,.149,.214);origin=(x-.72,8.802,1.055)
   else:
    size=(.352,.018,.284);origin=(x,8.977,2.014)
   base=len(vs)
   if asset=='Ward1' and index==1:
    # The number signs have disconnected UV islands. Preserve Rodin's winding
    # across seams, reversing both face and UV corners after a reflection.
    mirror=number==2
    for a,b,c in points*size:
     vs.append((-x+(a-size[0]/2)*(-1 if mirror else 1),-origin[1]-b+size[1]/2,origin[2]+c))
    # The enamel repeats at unit scale. The detail map uses a 2x2 grid,
    # with the first tile neutral for the other floors and counter stands.
    order=(0,1,2) if mirror else (0,2,1)
    for j,face in enumerate(faces):
     fs.append(tuple(base+face[i] for i in order))
     for i in order:
      u,v=uv[3*j+i]
      coords.append((u+number%2,v+number//2))
    continue
   for a,b,c in points*size:
    vs.append((-origin[0]+a-size[0]/2,-origin[1]-b+size[1]/2,origin[2]+c))
   fs.extend(tuple(base+i for i in f) for f in faces)
   coords.extend(uv)

def counter_label(text,x):
 first=len(parts['Letter'][0])
 letters(text,x,1.189,8.781,.101)
 vs=parts['Letter'][0]
 for j in range(first,len(vs)):
  a,b,c=vs[j]
  vs[j]=(a,b-(c-1.189)*.108,c)

def save(meta=True):
 for k,(vs,fs,_) in parts.items():
  if not fs:continue
  d=bpy.data.meshes.new(k);d.from_pydata(vs,[],fs);d.update()
  bm=bmesh.new();bm.from_mesh(d)
  if k=='Plate' and asset=='Ward1':
   bmesh.ops.recalc_face_normals(bm,faces=[f for f in bm.faces if f.verts[0].co.z<2])
  elif k not in ['Letter','Print','ExitPrint']:bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
  # Compute outward normals on closed solids before removing the internal joins.
  if k in wall_caps:
   bm.faces.ensure_lookup_table()
   bmesh.ops.delete(bm,geom=[bm.faces[i] for i in wall_caps[k]],context='FACES_ONLY')
  if k in ['Mud','WardStone']:
   bmesh.ops.reverse_faces(bm,faces=[f for f in bm.faces if f.normal.z<0])
   bm.normal_update()
   if k=='WardStone':assert all(f.normal.z>.99 for f in bm.faces)
  if asset in ['Sedge','Bracken','Ash','Elm','Hazel','Banks'] and k not in ['Bark','Mud','Pebble']:
   # Thin leaves are open shells, so outward normal recalculation alone is ambiguous.
   bmesh.ops.reverse_faces(bm,faces=[f for f in bm.faces if f.normal.z<0])
  bm.to_mesh(d);bm.free();d.update()
  uv=d.uv_layers.new(name='UVMap')
  for f in d.polygons:
   ax=max(range(3),key=lambda i:abs(f.normal[i]))
   for j in f.loop_indices:
    v=d.vertices[d.loops[j].vertex_index].co
    uv.data[j].uv=(.5-v.x/6,1-v.y/30) if k=='Wet' else (.5-v.x/8.52,.5+(v.z-3.34)/3.28) if k=='Sign' else (v[1 if ax==0 else 0]/3,v[1 if ax==2 else 2]/(3.7 if k=="Chalk" else 3))
  if k=='Plate':
   assert len(uv.data)==len(parts[k][2])
   for loop,coord in zip(uv.data,parts[k][2]):loop.uv=coord
   for f in d.polygons:f.use_smooth=True
  if k=='Letter' and asset=='Ward1':
   # Give just the three raised counter numbers different patches of worn ink.
   for loop in d.loops:
    x,y,z=d.vertices[loop.vertex_index].co
    if abs(y+8.970)>.0005 or abs(z-2.13)>.12:continue
    for center,u,v in [(3.029,.08,.07),(0,.17,.15),(-3.029,.263,.244)]:
     if abs(x-center)<.17:uv.data[loop.index].uv=((x-center)*.66+u,(z-2.13)*.66+v)
  if k=='WardStone':
   for f in d.polygons:
    i,rot=patterns[f.index]
    for j in f.loop_indices:
     corner=(d.loops[j].vertex_index%4+rot)%4
     uv.data[j].uv=((i%5+(.998 if corner in (1,2) else .002))/5,(i//5+(.998 if corner>=2 else .002))/5)
  o=bpy.data.objects.new(asset+'_'+k,d);s.collection.objects.link(o);d.materials.append(M[k]);objs.append(o)
 export(asset,objs)
 if meta:
  with open(OUT+asset+'.json','w',encoding='utf8') as f:json.dump(info,f,ensure_ascii=False,indent=1)
 for o in objs:o.hide_set(True)
def export(name,objects):
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:o.select_set(True)
 bpy.ops.export_scene.fbx(filepath=OUT+name+'.fbx',use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='AUTO')
def join_wall_ends():
 # At an L junction both runs share the same 45-degree cut. Work in
 # Blender XY (negative east, negative north), leaving collision intact.
 for point,ends in wall_ends.items():
  if len(ends)!=2 or ends[0][0]==ends[1][0]:continue
  assert [m for m,_ in ends[0][2]]==[m for m,_ in ends[1][2]],point
  slope=ends[0][1]*ends[1][1]
  for along,_,caps in ends:
   across=1-along
   for material,index in caps:
    vs,fs,_=parts[material]
    for i in fs[index]:
     v=list(vs[i])
     v[along]=point[along]+slope*(v[across]-point[across])
     vs[i]=tuple(v)
    wall_caps[material].append(index)

def wall(axis,a,b,t,doors=(),*,jambs=(False,False),glazing=(),sealed=False,sashes=()):
 along=0 if axis=='x' else 1
 def endpoint(at,direction):
  caps=[]
  point=(-at,-t) if along==0 else (-t,-at)
  wall_ends[point].append((along,direction,caps))
  return caps
 start,end=endpoint(a,1),endpoint(b,-1)
 def slab(mid,y,w,h,l,m,solid=False):
  # block() orders side faces south, east, north, west after bottom/top.
  first=len(parts[m][1])
  if abs(mid-w/2-a)<1e-5:start.append((m,first+(5 if along==0 else 2)))
  if abs(mid+w/2-b)<1e-5:end.append((m,first+(3 if along==0 else 4)))
  if axis=='x':block(mid,y,t,w,h,l,m,solid)
  else:
   # Leave the plaster as the only exposed face inside a window opening.
   # Stop successive finish layers a few mm short under the sash flange.
   if any(jambs) and not solid:
    inset={'Sea':.004,'Skirt':.008,'Plinth':.008,'Nickel':.012,'Trim':.008,'Jade':.012}[m]
    lo,hi=(inset if jamb else 0 for jamb in jambs)
    mid+=(lo-hi)/2;w-=lo+hi
   # Return the plaster around the exposed end of each reception wall.
   if abs(t)==4.7 and abs(mid-w/2-9)<.00001:
    reveal={'Chalk':.032,'Sea':.024,'Skirt':.020,'Plinth':.016,'Nickel':.012,'Trim':.008,'Jade':.004}[m]
    mid-=reveal/2;w+=reveal
   block(t,y,mid,l,h,w,m,solid)
 pos=a
 for center,gap in sorted([*doors,*glazing])+[(b,0)]:
  width=center-gap/2-pos;mid=pos+width/2
  if sashes:
   # The south windows sit above the continuous crash rail. Keep the closed
   # wall collider across the glass, and cut only the plaster behind each sash.
   assert axis=='x' and not doors and not glazing
   bounds(mid,1.85,t,width,3.7,.18)
   left=a
   half=1.283
   for x,y in sorted(sashes):
    bottom,top=y+.048,y+1.412
    assert left<x-half<x+half<b and bottom>1.312
    slab((left+x-half)/2,1.85,x-half-left,3.7,.18,'Chalk')
    slab(x,bottom/2,2*half,bottom,.18,'Chalk')
    slab(x,(3.7+top)/2,2*half,3.7-top,.18,'Chalk')
    prop('Sash',x,y,t+.21,180)
    block(x,y+.741,t+.192,2.621,1.369,.011,'Window')
    for side in (-1,1):
     block(x+side*(half-.003),(bottom+top)/2+.002,t+.02,.04,top-bottom+.016,.30,'Chalk')
    block(x,bottom-.016,t+.02,2*half+.044,.04,.30,'Chalk')
    left=x+half
   slab((left+b)/2,1.85,b-left,3.7,.18,'Chalk')
  elif width>.02:
   slab(mid,1.85,width,3.7,.18,'Chalk',True)
  if (center,gap) in glazing:
   width+=gap
   mid+=gap/2
  if width>.02:
   slab(mid,.63,width,1.26,.199,'Sea');slab(mid,1.26,width,.057,.228,'Skirt');slab(mid,.075,width,.15,.215,'Plinth')
   slab(mid,.9,width,.128,.241,'Trim')
   slab(mid,.9,width,.083,.254,'Jade')
   for h in [.16,1.304]:slab(mid,h,width,.015,.23,'Nickel')
  if (center,gap) in glazing:
   # Keep crash rails and dado below the fixed interior observation panes.
   assert axis=='x'
   slab(center,.68,gap,1.36,.18,'Chalk')
   slab(center,3.09,gap,1.22,.18,'Chalk')
   slab(center,1.92,gap,1.12,.018,'GlassDoor')
   for y in (1.36,2.48):slab(center,y,gap,.065,.225,'Skirt')
   for offset in (-gap/2,0,gap/2):slab(center+offset,1.92,.052,1.12,.222,'Nickel')
   bounds(center,1.85,t,gap,3.7,.18)
  elif gap:
   # Continue the plaster and its world-aligned UVs across the door head.
   slab(center,3.08,gap,1.24,.18,'Chalk',True)
   for sg in [-1,1]:slab(center+sg*gap/2,1.23,.105,2.46,.27,'Skirt')
   slab(center,2.46,gap+.1,.12,.27,'Skirt')
   for sg in [-1,1]:
    slab(center+sg*(gap/2+.067),1.23,.034,2.46,.244,'Nickel')
    slab(center+sg*gap/2,.191,.117,.382,.284,'Trim')
   slab(center,.012,gap,.024,.23,'Nickel')
   if sealed:
    assert axis=='z'
    bounds(t,1.23,center,.18,2.46,gap)
   else:
    info['doors'].append(dict(x=center if axis=='x' else t,z=t if axis=='x' else center,axis=axis,width=gap))
  pos=center+gap/2
# The IntakeHeader inset face is 19 mm forward of its pivot. Allow 2 mm for depth precision.
header_ink=.019+.002
def sign(x,z,name,face=0):
 dx=face if abs(face)==1 else 0;dz=0 if dx else 1 if face==2 else -1
 yaw={-1:90,1:-90,2:180,0:0}[face]
 if '화장실' in name:
  prop('WomenPlate' if '여자' in name else 'MenPlate',x+.122,1.436,z+1.237,yaw)
  return
 prop('IntakeHeader',x+dx*.14,2.566,z+dz*.14,yaw)
 ink=.14+header_ink
 def mark(txt,u,h,size):
  letters(txt,x+dx*ink-dz*u,h,z+dz*ink+dx*u,size,face)
 mark(name,.135,2.851,.195 if len(name)<7 else .145)
 mark(str(deck+1)+'F',-.616,2.85,.143)
 mark('MYEONGSUK   /   GENERAL HOSPITAL',.135,2.704,.048)
 mark('│',-.43,2.825,.26)
def room(name,x,z,ex,ez,face,tx=None,tz=None):
 info['rooms'].append(dict(name=name,x=x,z=z,ex=ex,ez=ez,tx=x if tx is None else tx,tz=z if tz is None else tz))
 sign(ex,ez,name,face)
def lamp(x,z,col='cool',power=.7,height=3.16):
 prop('TwinLight',x,3.54,z)
 info['lights'].append(dict(x=x,z=z,y=height,color=col,power=power))
def chair(x,z,amount=1):
 if amount==4:
  a=x+.93;prop('LobbyBench',a,0,z)
  bounds(a,.219,z,2.41,.438,.556);bounds(a,.632,z+.232,2.41,.416,.108)
  return
 if amount==1:
  prop('OfficeSeat',x,0,z);bounds(x,.239,z,.497,.478,.47);bounds(x,.695,z+.189,.517,.442,.1)
  return
 for i in range(amount):prop('VisitorSeat',x+i*.62,.002,z)
 bounds(x+(amount-1)*.31,.427,z,amount*.62,.854,.53)
def desk(x,z,computer=True,*,phone=True):
 prop('DoctorDesk' if computer else 'BreakTable',x,.002,z,180)
 bounds(x,.4,z,1.74,.80,.847)
 if computer:
  prop('DoctorPC',x-.283,.792,z+.021,180)
  if phone:prop('Telephone',x+.331,.792,z,174)
def cabinet(x,z,num=1):
 for i in range(num):
  a=x+i*.926
  prop('HideLocker',a,.002,z);bounds(a,1.04,z,.912,2.08,.774)
def rack(x,z,med=False,*,reverse=False):
 prop('DrugShelf' if med else 'SupplyRack',x,0,z,180 if reverse else 0)
 bounds(x,1.12,z,2.075,2.24,.765)
def bed(x,z,screen=False):
 prop('WardBed',x,0,z);bounds(x,.55,z,1.085,1.1,2.17)
 prop('IVStand',x+.87,.002,z+.61)
 if screen:
  prop('Drape',x-1.1,.483,z,-90)
  # The 1F examination bay is refurnished at startup without a hanging curtain.
  if not (deck==0 and 8<x<16 and 18.5<z<24.45):
   for dz in [-1.12,1.12]:tube((x-1.1,2.615,z+dz),(x-1.1,3.66,z+dz),.012)
  bounds(x-1.1,1.48,z,.14,2.13,1.974)
# West washroom casements share a centreline. The men's sill clears the urinal screen.
wc_mid=1.51
wc_half=.804
def wc_frame(mid):
 return (1.50,1.16) if mid<5 else (1.198,1.48)

def window(side,mid):
 if side<0 and mid<10:
  y,h=wc_frame(mid)
  prop('Sash',-15.79,y,mid,-90,1.78/2.84,h/1.48)
  bottom,top,width=y+.045,y+h-.012,2*wc_half+.045
 else:
  prop('Sash',side*15.79,1.198,mid,90*side)
  # Preserve only the transom where the thoracic casements were removed.
  bottom=2.428 if deck==1 and side==1 and mid==38.38 else 1.2545
  top,width=2.6235,2.621
 block(side*15.808,(bottom+top)/2,mid,.011,top-bottom,width,'Window')

# The Rodin scan has three very narrow tile columns. Space the existing
# grout centres evenly in local X, preserving the worn glaze and the wall edges.
def align_washroom_grout(mesh):
 joints=(-1.619,-1.376,-.966,-.528,-.127,.015,.400,.832,1.262,1.411,1.662)
 half=1.7725
 step=2*half/len(joints)
 src=[-half]
 dst=[-half]
 for i,x in enumerate(joints):
  # Hold the grout width constant while redistributing the tile faces.
  mid=(i-5)*step
  for edge in (-.028,.028):
   src.append(x+edge)
   dst.append(mid+edge)
 src.append(half)
 dst.append(half)
 verts=np.empty(len(mesh.vertices)*3,dtype='f')
 mesh.vertices.foreach_get('co',verts)
 verts[::3]=np.interp(verts[::3],src,dst)
 mesh.vertices.foreach_set('co',verts)
 mesh.update()

# Cut the existing Rodin tile lining in place. Keep its continuous UVs across the head and sill.
def washroom_panels():
 import bmesh
 for name,mid in [('WashroomWall',None),('MensWindowWall',wc_mid),('WomensWindowWall',5+wc_mid)]:
  bpy.ops.import_scene.fbx(filepath=OUT+'Cladding.fbx')
  obj=next(o for o in bpy.context.selected_objects if o.type=='MESH')
  mesh=obj.data
  align_washroom_grout(mesh)
  if mid is None:
   export(name,[obj])
   bpy.data.objects.remove(obj,do_unlink=True)
   continue
  y,h=wc_frame(mid)
  bm=bmesh.new()
  bm.from_mesh(mesh)
  # Local X points towards decreasing ward Z after the -90 degree turn.
  for v in bm.verts:
   v.co.x*=.737
   v.co.z*=3.251
  for axis,edge in [(0,1.48-wc_mid-wc_half),(0,1.48-wc_mid+wc_half),(2,y+.031),(2,y+h-.016)]:
   normal=Vector((0,0,0))
   normal[axis]=1
   bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                         plane_co=normal*edge,plane_no=normal,dist=.000001)
  def cut(p):
   return abs(p.x-(1.48-wc_mid))<wc_half and y+.031<p.z<y+h-.016
  bmesh.ops.delete(bm,geom=[f for f in bm.faces if cut(f.calc_center_median())],context='FACES')
  bm.to_mesh(mesh)
  bm.free()
  mesh.update()
  export(name,[obj])
  bpy.data.objects.remove(obj,do_unlink=True)

def wc(z,male):
 # Continuous glazed lining hides the corridor crash rail on the wet side.
 for xx in (-14.64,-12.037,-9.434):
  prop('WashroomWall',xx,.002,z+.159,180,.737,3.251)
  prop('WashroomWall',xx,.002,z+4.841,0,.737,3.251)
 # One continuous Rodin tile panel cut around the frame, with the seam behind the stall.
 prop('MensWindowWall' if male else 'WomensWindowWall',-15.829,.002,z+1.48,-90)
 prop('WashroomWall',-15.829,.002,z+3.81,-90,2.08/3.545,3.251)
 for start,end in [(.19,.82),(2.48,4.81)]:prop('WashroomWall',-8.161,0,z+(start+end)/2,90,(end-start)/3.545,3.25)
 prop('WashroomWall',-8.161,2.524,z+1.65,90,.47,1.01)
 prop('ScreenPanel',-10.04,.001,z+1.676,-90,1.5,1.044)
 prop('ScreenPanel',-10.086,.001,z+1.676,90,1.5,1.044)
 bounds(-10.04,1.09,z+1.676,.075,2.18,3.091)
 prop('Waste',-12.42,0,z+.47)
 bounds(-12.42,.25,z+.47,.295,.5,.295)
 count=2 if male else 3
 # Keep the tank against the tiles and leave the full inward door sweep clear.
 front=z+2.643
 # Leave an open gap below the ceiling for both washrooms. Keep the
 # swinging leaves at their original height, with fixed panels above them.
 top=2.70
 lintel=1.996
 # Recess the infill so its short feet tuck inside the jambs.
 sill=lintel-.069
 bounds(-15.84+.675*count,(top+lintel)/2,front,1.35*count,top-lintel,.066)
 scale=1.5
 seat=z+4.397-.3685*(scale-1)
 for i in range(count+1):
  a=-15.84+1.35*i
  prop('ScreenPanel',a,.001,z+3.723,-90,1.04,(top-.001)/2.078)
  bounds(a,top/2,z+3.723,.064,top,2.146)
  if i==count:continue
  x=a+(.675 if male else .625)
  prop('Toilet',x,.004,seat,width=scale,height=scale,depth=scale)
  bounds(x,.217*scale,seat,.464*scale,.434*scale,.74*scale)
  bounds(x,.625*scale,seat+.254*scale,.451*scale,.391*scale,.219*scale)
  prop('WashPanel',a+.11,.001,front,0,.098,(top-.001)/2.078)
  prop('WashPanel',a+1.24,.001,front,0,.098,(top-.001)/2.078)
  prop('WashPanel',a+.675,sill,front,0,1.06/2.065,(top-sill)/2.078,.76)
  info['doors'].append(dict(x=a+.675,z=front,axis='stall',width=.923))
  if not male:prop('Waste',a+1.143,.001,z+4.299)
 for i in range(2):
  a=-14.95+i*1.34
  prop('Washbasin',a,.433,z+.499,180)
  bounds(a,.665,z+.399,.929,.366,.568)
  prop('Soap',a+.556,1.122,z+.281,180)
  block(a,1.681,z+.251,.998,1.064,.064,'Nickel')
  block(a,1.681,z+.285,.962,1.029,.006,'Reflect')
  block(a,2.268,z+.28,.897,.073,.148,'Trim')
  tube((a-.386,2.245,z+.338),(a+.386,2.245,z+.238),.028,'Lamp',n=16)
  if male:
   prop('TallUrinal',-15.554,.002,z+1.43+i*.84,-90)
   bounds(-15.554,.586,z+1.43+i*.84,.443,1.17,.417)
   if i==0:prop('Privacy',-15.509,.419,z+1.851)
def bay(x,z,kind,*,phone=True):
 if kind=='med':
  rack(x-1.98,z+1.74,True);rack(x+.19,z+1.74,True);desk(x+.22,z-.81,False)
 elif kind=='supplies' and z>34:
  rack(x-1.51,41.49);rack(x+.69,41.49)
  a=10.521 if x>0 else -7.681
  prop('SupplyRack',a,0,36.59,-90)
  bounds(a,1.12,36.59,.766,2.24,2.081)
 elif kind=='supplies':
  rack(x-1.7,z+1.65);rack(x+.57,z+1.65);rack(x-1.96,z-1.3)
 elif kind in ('ward','injection'):
  # Keep the injection room's west door clear of the first curtain and its supports.
  bed(x-1.55,z+.5,screen=kind!='injection')
  bed(x+1.35,z+.5,True)
 elif kind=='electric':
  for a in [x-2.12,x-1.14,x+2.205]:
   prop('Distribution',a,0,41.465);bounds(a,1.16,41.465,.945,2.32,.78)
  panel_x=x+(.03 if deck==0 else .31)
  prop('FusePanel',panel_x,1.083,41.788)
  for j in range(6):
   a=panel_x+(j-2.5)*.134
   prop('FuseBase',a,1.361,41.651)
   if j not in (1,4):prop('Cartridge',a,1.406,41.594)
   letters('F'+str(j+1),a,1.309,41.65,.049)
  letters('220V',panel_x,1.706,41.648,.061)
  prop('SupplyCrate',x-2.11,.001,36.18);bounds(x-2.11,.56,36.18,1.03,1.12,1.02)
 elif kind=='backup':
  for a in [x-1.98,x+1.98]:
   prop('Generator',a,0,z);bounds(a,.606,z,1.407,1.212,1.88)
  for a in [x-1.36,x-.35,x+.66]:prop('Distribution',a,0,41.46);bounds(a,1.16,41.46,.95,2.32,.78)
 elif kind=='lab':
  desk(x,z+.6);chair(x,z+1.34);rack(x+1.42,z-1.56,True)
  prop('LabUnit',x-2.5,0,z);bounds(x-2.5,.715,z,.94,1.43,.911)
 elif kind=='rest':
  chair(x-2,z+1.6,5);desk(x-.7,z+.62,False)
 else:
  desk(x+.31,z+.77,phone=phone);chair(x+.38,z+1.63)
  # The 1F management office has a second doorway in its north wall.
  if kind=='management':rack(x-2.2,z-2.45,reverse=True)
  elif kind=='office':rack(x-2.2,z+2.05)
  else:bed(x-1.84,z-.55,True)
def outpatient_floor(openings):
 # 2F outpatient shell. Shared partitions are drawn once, with the same
 # mitred corner profiles, UV scale and weathered finishes as the lobby.
 wall('x',-16,-2.5,35.5,[(-11.6,1.8),(-5.5,1.8)])
 wall('x',4.5,16,35.5,[(7,1.65),(12.7,1.8)])
 for x in (-9,-2.5,4.5,10.5):wall('z',35.5,42,x)
 wall('z',0,16.5,-8,[(1.65,1.64),(6.65,1.64),(11.55,1.8)])
 for z in (5,10,16.5):wall('x',-16,-8,z)
 wall('z',16.5,31.8,-8.5,[(17.9,1.8),(24,1.75),(28.5,2)])
 for z in (22,26,31.8):wall('x',-16,-8.5,z)
 wall('z',18.5,31.8,8.5,[(22.2,1.65),(27.7,1.8)])
 for z in (18.5,31.8):wall('x',8.5,16,z)

 # Two exam rooms share a recovery room with observation windows flanking the door.
 wall('x',-5,5,31.8)
 for x in (-5,5):wall('z',18.5,31.8,x,[(27.7,1.8)])
 wall('z',24.5,31.8,0)
 wall('x',-5,5,24.5,[(-2.5,1.9),(2.5,1.9)])
 wall('x',-5,5,18.5,[(0,2.1)],glazing=[(-2.95,2.75),(2.95,2.75)])
 wall('z',0,15,-4.5,[(2.95,1.8),(7.65,1.7),(12.02,1.8)])
 wall('z',0,15,2)
 for z in (5,10):wall('x',-4.5,2,z)
 wall('x',-4.5,16,15,[(-2.5,1.6),(10.5,2.4)])

 for side in (-1,1):
  for z in openings(side):window(side,z)
 for z in (0,5):wc(z,z==0)
 # Painted routes and ceiling services follow the two circulation aisles.
 for x,lo in [(-6.25,1.1),(6.75,16.75)]:
  for offset,width,k in [(0,.095,'Teal'),(.18,.055,'Gold')]:
   block(x+offset,.003,(lo+33.65)/2,width,.004,33.65-lo,k)
  for side in (-1,1):
   for j in range(15 if x<0 else 8):
    prop('ServicePipe',x+side*.42,3.216,32.58-j*2.092)
  for z in (4,12,18,24,29,33.65):
   if z>=lo:lamp(x,z,'cool',.43)
 for z in (16.75,33.65):
  block(.25,.008,z,13,.003,.094,'Teal')
  lamp(0,z,'cool',.36)
 for x,z in ((1,38.4),(-12,33.65),(12,33.65),(13.7,16.75),(5.7,4),(12.3,4),(5.7,11),(12.3,11)):
  lamp(x,z,'cool',.43)
 sign(1,42,'비상계단',0)
 letters('2F',1,3.26,41.89,.48,0,accent)
 sign(16,16.75,'승강기',-1)
 sign(-4.5,12.02,'탈의실',-1)
 for x in (-2.5,2.5):sign(x,24.5,'내시경 회복실',2)

 # Room extents, primary doorway and the outward-facing side of its header.
 for name,left,bottom,right,top,ex,ez,face in [
  ('소아청소년과',-16,35.5,-9,42,-11.6,35.5,0),
  ('내과',-9,35.5,-2.5,42,-5.5,35.5,0),
  ('신경과',4.5,35.5,10.5,42,7,35.5,0),
  ('흉부외과',10.5,35.5,16,42,12.7,35.5,0),
  ('CT실',-16,26,-8.5,31.8,-8.5,28.5,1),
  ('초음파실',-16,22,-8.5,26,-8.5,24,1),
  ('채혈실',-4.5,5,2,10,-4.5,7.65,-1),
  ('정형외과',8.5,18.5,16,31.8,8.5,22.2,-1),
  ('제1내시경실',-5,24.5,0,31.8,-5,27.7,-1),
  ('제2내시경실',0,24.5,5,31.8,5,27.7,1),
  ('중앙수술실',2,0,16,15,10.5,15,2),
  ('내시경 회복실',-5,18.5,5,24.5,0,18.5,0),
  ('탈의실',-4.5,10,2,15,-2.5,15,2),
  ('폐기능검사실',-16,10,-8,16.5,-8,11.55,1),
  ('여자 화장실',-16,5,-8,10,-8,6.65,1),
  ('남자 화장실',-16,0,-8,5,-8,1.65,1),
  ('처치실',-4.5,0,2,5,-4.5,2.95,-1),
  ('특수촬영실',-16,16.5,-8.5,22,-8.5,17.9,1),
 ]:
  x,z=(left+right)/2,(bottom+top)/2
  room(name,x,z,ex,ez,face)
  info['rooms'][-1].update(left=left,bottom=bottom,right=right,top=top)
  if name=='정형외과':
   # Both entrances serve one room. Keep fixtures aligned with the two bays.
   lamp(x,21.55)
   sign(8.5,27.7,'정형외과',-1)
   lamp(12.25,28.2)
  elif name not in ('중앙수술실','신경과','특수촬영실','폐기능검사실'):lamp(x,z)
 join_wall_ends()
 save()

def pillar(x,z):
 block(x,1.81,z,.58,3.62,.6,'Ivory',True);block(x,.67,z,.6,1.34,.64,'Sea')
 block(x,1.325,z,.64,.083,.69,'Skirt')
 letters(str(deck+1)+'F',x,1.87,z-.314,.265,0,accent)

def outpatient_ceiling():
 # Walk west to east, cutting each strip south to north. Pulmonary and
 # fluoroscopy share the western strip with intact plaster between them.
 def slab(a,b,c,e):
  block((a+b)/2,3.76,(c+e)/2,b-a,.2,e-c,'Ivory',True)
 edge=-16
 for x,openings in [(-12.25,(13.25,19.25)),(7.5,(38.75,)),(12.25,(25.15,))]:
  slab(edge,x-1.8,0,42)
  start=0
  for z in openings:
   slab(x-1.8,x+1.8,start,z-1.8)
   start=z+1.8
  slab(x-1.8,x+1.8,start,42)
  for z in openings:ceiling_breach(x,z)
  edge=x+1.8
 slab(edge,16,0,42)

def ceiling_breach(x,z):
 # Hand chipped plaster lip. Each edge follows a different break line.
 lip=[(-1.52,-1.19),(-.97,-1.31),(-.92,-1.48),(-.3,-1.53),(-.19,-1.38),(.41,-1.42),(.94,-1.66),(1.4,-1.44),
      (1.36,-.94),(1.55,-.71),(1.49,-.31),(1.63,-.25),(1.39,.4),(1.50,.84),(1.18,1.35),
      (.83,1.31),(.68,1.54),(.21,1.45),(-.36,1.63),(-.47,1.5),(-1.21,1.43),(-1.57,1.27),
      (-1.49,.79),(-1.36,.54),(-1.51,.12),(-1.44,-.19),(-1.68,-.36),(-1.6,-.76)]
 border=[(max(-1.8,min(1.8,a*1.8/max(abs(a),abs(b)))),max(-1.8,min(1.8,b*1.8/max(abs(a),abs(b))))) for a,b in lip]
 for i,a,b in [(0,-1,-1),(7,1,-1),(14,1,1),(21,-1,1)]:border[i]=(a*1.8,b*1.8)
 n=len(lip)
 def ring(coords,y,scale=1):return [(x+a*scale,y,z+b*scale) for a,b in coords]
 def band(a,b,m):
  # Closed ring using quads so each chip catches a slightly different light.
  faces=[]
  for i in range(n):
   j=(i+1)%n
   for k in range(4):
    l=(k+1)%4
    faces.append((k*n+i,k*n+j,l*n+j,l*n+i))
  add(m,a+b,faces)
 broken=[(x+a,3.69+.039*math.sin(i*7.45),z+b) for i,(a,b) in enumerate(lip)]
 band(ring(border,3.66)+ring(lip,3.66,1.059),broken+ring(border,3.73),'Ivory')
 band(broken+ring(lip,3.94,1.07),ring(border,3.94)+ring(border,3.74),'Plinth')
 # Recessed, dark plenum with exposed lengths of bent reinforcement.
 for s in (-1,1):
  block(x+s*1.87,5.36,z,.14,3.1,3.88,'Skirt')
  block(x,5.36,z+s*1.87,3.6,3.1,.14,'Skirt')
 block(x,6.92,z,3.9,.15,3.9,'Plinth',True)
 for a,b,c in [((-1.65,3.79,-.78),(-1.36,3.64,-.76),(-1.29,3.37,-.73)),
               ((-1.63,3.79,-.52),(-1.33,3.71,-.55),(-1.14,3.63,-.57)),
               ((.48,3.82,1.68),(.48,3.68,1.33),(.57,3.32,1.19)),
               ((.71,3.79,1.65),(.73,3.64,1.39),(.77,3.53,1.31)),
               ((1.64,3.78,-.46),(1.37,3.68,-.48),(1.26,3.36,-.34))]:
  for p,q in [(a,b),(b,c)]:tube((x+p[0],p[1],z+p[2]),(x+q[0],q[1],z+q[2]),.013,'Nickel')
 for j in range(3):tube((x-1.83,5.86+j*.23,z-.93+j*.24),(x+1.83,5.86+j*.23,z-.93+j*.24),.086,'Skirt')

def roomset(floor):
 global accent,patterns,deck
 deck=floor
 accent=['Teal','Blue','Mauve','Blood'][floor]
 start('Ward'+str(floor+1))
 bounds(0,-.16,21,32,.32,42)
 if floor==1:outpatient_ceiling()
 else:block(0,3.76,21,32,.2,42,'Ivory',True)
 def openings(side):
  if floor==1:return (wc_mid,5+wc_mid,13,37.8) if side<0 else (21.5,27.5,38.38)
  return (wc_mid,5+wc_mid,13,20.5,27.5,37.8) if side<0 else (3.42,11.65,21.5,27.5,38.38)
 for a in [-16,16]:
  pos=0
  for mid in openings(a):
   # The east elevator is a sealed landing, not a swing door.
   lift=floor==1 and a>0 and pos==0
   wash=a<0 and mid<10
   half=wc_half if wash else 1.283
   bottom,top=1.246,2.61
   if wash:
    y,h=wc_frame(mid)
    bottom,top=y+.048,y+h-.018
   span=2*half
   wall('z',pos,mid-half,a,[(16.75,2.175)] if lift else (),jambs=(pos>0,True),sealed=lift)
   # Meet the recessed green panels flush below the sill, keeping the wall collider.
   block(a,bottom/2,mid,.199,bottom,span+.008,'Sea')
   if floor==1:
    # Match each jamb inset exactly to carry the skirting and crash rail across the sill.
    for m,h,height,depth,width in [('Plinth',.075,.15,.215,span+.016),('Nickel',.16,.015,.23,span+.024),
                                  ('Trim',.9,.128,.241,span+.016),('Jade',.9,.083,.254,span+.024)]:
     block(a,h,mid,depth,height,width,m)
   bounds(a,bottom/2,mid,.18,bottom,span)
   block(a,(3.7+top)/2,mid,.18,3.7-top,span,'Chalk',True)
   # Return the jambs and sill behind the sash so the trim ends stay concealed.
   reveal=a-math.copysign(.02,a)
   for edge in (-1,1):
    block(reveal,(bottom+top)/2+.002,mid+edge*(half-.003),.30,top-bottom+.016,.04,'Chalk')
   block(reveal,bottom-.016,mid,.30,.04,span+.044,'Sea')
   bounds(a,(bottom+top)/2,mid,.18,top-bottom,span)
   pos=mid+half
  wall('z',pos,42,a,jambs=(True,False))
 # 2F south corridor and treatment room, with a higher sill behind the exam light.
 south=((-6.25,1.31),(-1.25,1.65)) if floor==1 else ()
 wall('x',-16,16,0,[(0,3.12)] if floor==0 else [],sashes=south)
 wall('x',-16,16,42,[(1,2.48)])
 # One row per X, one three-digit code per tile (atlas index + quarter turns).
 with open(SRC+'Tiles'+str(floor+1)+'.txt') as file:
  patterns=[(int(code[:2]),int(code[2])) for code in file.read().split()]
 assert len(patterns)==2120 and all(0<=t<25 and 0<=turn<4 for t,turn in patterns)
 for i in range(40):
  for j in range(53):
   x=i*.8-16;z=j*.8;z1=min(42,z+.8)
   add('WardStone',[(x,.001,z),(x+.8,.001,z),(x+.8,.001,z1),(x,.001,z1)],[(0,1,2,3)])
 if floor==1:return outpatient_floor(openings)
 for x in [-6.52,6.52]:
  block(x,.003,18,.095,.004,30,accent)
  block(x+.18,.003,18,.055,.004,30,'Gold')
 for z in [5.3,18,32.5]:
  block(0,.008,z,13,.003,.094,accent)
 for i in [-1,1]:
  for z in openings(i):window(i,z)
  for x in [5.93,6.757]:
   for j in range(20):prop('ServicePipe',x*i,3.216,1.124+j*2.092)
 for z in [4,12,18,26,32,38]:
  for x in [-6.42,6.42]:lamp(x,z,'cool',.43 if z!=32 else .15)
 for z in (4,18.25,32.39,38):lamp(0,z,'cool',.47)
 # Dual-route lobby, central island with a recessed check-in counter, staff entry on the east.
 wall('x',-4.7,4.7,15.75,[(-2.85,1.75)])
 wall('z',9,15.75,-4.7);wall('z',9,15.75,4.7,[(11.3,1.82)])
 bounds(0,.53,9,9.1,1.06,.79)
 block(0,2.99,9,9.4,1.34,.30,'Chalk',True)
 for y in [2.34,3.57]:block(0,y,9,9.46,.057,.366,'Nickel')
 for x in [-4.55,-1.515,1.515,4.55]:block(x,1.691,9,.068,1.302,.08,'Nickel')
 counter_signs()
 for j,x in enumerate([-3.029,0,3.029]):
  prop('Reception',x,.002,9)
  block(x,1.83,9,2.965,.976,.018,'GlassDoor')
  for y in [1.34,2.28]:block(x,y,9,2.98,.029,.054,'Nickel')
  letters('0'+str(j+1),x,2.13,8.970,.176)
  desk(x,10.027);chair(x+.19,10.81)
  if j==2:prop("Telephone",x+.67,1.057,8.836,-16)
  counter_label(['접수','수납','제증명'][j],x-.72)
  lamp(x,9.65,'cool',.45,2.22)
 names=['원무과   ·   접수실','간호 스테이션','검사 접수실','격리 관제실']
 prop('IntakeHeader',0,2.49,8.808,0,2.27,1.77)
 letters(names[floor],0,3.053,8.808-header_ink,.327)
 letters(['REGISTRATION   /   BILLING','NURSES  STATION','LABORATORY','ISOLATION'][floor],0,2.779,8.808-header_ink,.109)
 for a,txt in [(-3.18,str(floor+1)+'F'),(3.18,'01   —   03')]:
  prop('IntakeHeader',a,2.677,8.808,0,.958,1.064)
  letters(txt,a,2.965,8.808-header_ink,.174)
 cabinet(-1.32,15.233)
 for fx in [.06,1.788,3.516]:
  prop('Files',fx,0,15.34);bounds(fx,1.056,15.34,1.67,2.11,.542)
 prop('RecordsCart',-4.21,.001,12.851,-84)
 bounds(-4.21,.49,12.851,.55,.976,.88)
 prop('Waste',3.978,0,10.067)
 lamp(0,13)
 room(names[floor],0,13,4.7,11.3,1);sign(-2.85,15.75,'직원 출입구',2)
 for x in [-4.95,3.18]:
  chair(x,3.18,4);chair(x,6.4,4)
 # Toilets with individual bent entries on west side.
 wall('z',0,10,-8,[(1.65,1.64),(6.65,1.64)])
 wall('x',-16,-8,5);wall('x',-16,-8,10)
 for i in range(2):
  wc(i*5,i==0);room(['남자 화장실','여자 화장실'][i],-11.17,3.85+5*i,-8,1.65+5*i,1,-14,4+5*i)
  lamp(-12,2.5+5*i)
 # West clinical suite. Internal doors join exam, emergency and the central treatment suite.
 wall('z',10,30,-8,[(12.65,1.96),(22.1,2.3),(26.57,1.8)])
 wall('x',-16,-8,17,[(-10.2,1.88)])
 wall('x',-16,-8,24);wall('x',-16,-8,30,[(-13.31,1.74)])
 west=[[('제1진료실','exam'),('응급실','ward'),('관리실','management')],[('201호','ward'),('202호','ward'),('보호자실','rest')],[('채혈실','lab'),('영상검사실','lab'),('의무기록실','supplies')],[('401호','ward'),('402호','ward'),('보호실','ward')]][floor]
 for j,(name,kind) in enumerate(west):
  z=[13.5,20.5,27][j]
  # Reserve the right side of the first exam desk for the interactive safe.
  bay(-12,z,kind,phone=name!='제1진료실')
  room(name,-10.26,z-.88,-8,[12.65,22.1,26.57][j],1,-13,z)
  # Leave both leaves of the connecting door and the approach clear.
  cabinet(-14.75 if kind=='lab' else [-15.31,-9.95,-9.45][j],[16.483,23.483,29.483][j])
  lamp(-12,z)
 # East pharmacy suite. Dispensing can only be entered from the pharmacy or the service passage.
 wall('z',0,15,8,[(3.3,2.12)])
 wall('x',8,16,7.5,[(13.86,1.9)])
 wall('x',8,16,15,[(10.2,1.8)])
 wall('z',18.5,30,8,[(21.12,1.86),(27.75,2)])
 wall('x',8,16,18.5,[(13.64,1.74)])
 wall('x',8,16,24.45,[(10.43,1.7)])
 wall('x',8,16,30)
 east=[[('약국','med'),('조제실','med'),('제2진료실','exam'),('주사실','injection')],[('재활실','rest'),('물리치료실','ward'),('203호','ward'),('204호','ward')],[('검사실','lab'),('검체 보관실','med'),('내시경실','exam'),('회복실','ward')],[('전실','lab'),('오염물 보관실','med'),('403호','ward'),('404호','ward')]][floor]
 for j,(name,kind) in enumerate(east):
  z=[3.74,11.5,21.5,27.27][j]
  if floor==0 and j==0:
   prop('PharmacyCounter',11.307,0,2.674,90,1,1.42);bounds(11.307,.52,2.674,.657,1.46,2.417)
   prop('PharmaCase',9.482,0,.448,180);bounds(9.482,1.01,.448,1.18,2.02,.53)
   prop('OfficeSeat',12.483,0,2.812,90);bounds(12.483,.43,2.812,.52,.86,.53)
   prop('DrugShelf',9.856,0,6.82);bounds(9.856,1.135,6.82,2.018,2.27,.735)
   prop('DrugShelf',11.975,0,6.82);bounds(11.975,1.135,6.82,2.018,2.27,.735)
   prop('PharmaCase',14.394,0,.462,180);bounds(14.394,1.01,.462,1.18,2.02,.53)
   prop('RecordsCart',13.877,0,5.024,-13);bounds(13.877,.48,5.024,.823,.97,.426)
  elif floor==0 and j==1:
   prop('Compound',12.604,.001,14.416);bounds(12.604,.566,14.416,2.12,1.13,.73)
   prop('Compound',15.413,.001,9.185,90);bounds(15.413,.566,9.185,.73,1.13,2.12)
   prop('PharmaCase',8.456,0,12.312,-90);bounds(8.456,1.01,12.312,.524,2.02,1.18)
   prop('DrugShelf',10.087,0,8.057,180);bounds(10.087,1.135,8.057,2.021,2.27,.735)
   prop('PharmacyCounter',11.82,0,10.221,0,1,1.42);bounds(11.82,.52,10.221,2.421,1.46,.667)
   prop('Waste',14.203,0,14.55)
  else:bay(12,z,kind)
  room(name,10.72 if j<2 else 12,z-.16,10.2 if j==1 else 8,[3.3,15,21.12,27.75][j],2 if j==1 else -1,13.2,z+.8)
  cabinet([15.34,15.30,15.24,15.24][j],[6.983,14.483,23.933,29.483][j])
  lamp(12,z)
 sign(13.86,7.5,east[1][0],0)
 # Treatment island and connecting clinical passage over the west corridor.
 wall('x',-4.7,4.7,20.02,[(-2.45,2.16)])
 wall('z',20.02,30,-4.7,[(22.1,2.28),(27.55,1.7)])
 wall('z',20.02,30,4.7,[(23.1,1.92)])
 wall('x',-4.7,4.7,25.04,[(2.92,1.75)])
 wall('x',-4.7,4.7,30,[(2.6,1.8)])
 bed(.07,22.37,True);rack(2.2,20.69,True);lamp(0,22.55)
 room(['처치실','환자 관찰실','준비실','격리 치료실'][floor],-2.45,22.2,-4.7,22.1,-1,.2,22.35)
 sign(-2.45,20.02,['처치실','관찰실','준비실','격리 치료실'][floor])
 cabinet(-3.84,29.483,5);desk(-1,26.82,False);chair(-1.33,27.7,2);lamp(-.2,27.48)
 cabinet(-3.72,24.523)
 prop('Roster',.28,1.106,25.208,180)
 block(.28,1.696,25.284,1.884,.921,.018,'Paper')
 letters('명숙 종합병원    /    간호부  당직표',.28,2.044,25.298,.091,2,'Print')
 for j,txt in enumerate(['11월     월  14      화  15      수  16      목  17      금  18      토  19      일  20',
  '주간     김민정     이수진     윤하나     김민정     박현서     한지은     오정아',
  '저녁     오정아     한지은     박현서     이수진     김민정     윤하나     박현서',
  '야간     윤하나     박현서     한지은     오정아     이수진     김민정     이수진']):
  y=1.901-j*.146
  block(.28,y+.067,25.296,1.779,.004,.002,'Jade')
  letters(txt,.28,y,25.298,.061,2,'Print' if j!=3 else 'Blood')
 letters('D  07:00 – 15:00         E  15:00 – 23:00         N  23:00 – 07:00',.28,1.324,25.298,.047,2,'Print')
 room('간호사 대기실',1.35,28.05,2.6,30,2,-1.6,29.56);sign(2.92,25.04,'간호사 대기실')
 # Service spine: one dead end and two cross-connected stores, stairs at the rear.
 wall('x',-16,-1.52,34.35,[(-12.9,1.8),(-4.9,2.06)])
 wall('z',34.35,42,-8.2);wall('z',34.35,42,-1.52)
 wall('x',3.56,16,34.35,[(6.6,2.1),(13.61,1.9)])
 wall('z',34.35,42,3.56);wall('z',34.35,42,10,[(39.3,1.68)])
 rear=[[('비상발전기실','backup'),('린넨 창고','supplies'),('전기실','electric'),('창고','supplies')],[('배선실','electric'),('린넨 창고','supplies'),('면회실','rest'),('유실물실','office')],[('방송실','office'),('기록 창고','supplies'),('연구실','lab'),('표본실','med')],[('비상 전력실','electric'),('폐기물 창고','supplies'),('전기실','electric'),('창고','supplies')]][floor]
 for j,(name,kind) in enumerate(rear):
  x=[-12,-4.76,6.78,13][j]
  bay(x,38.1,kind)
  cabinet(x+(1.184 if kind=='electric' else 2.22),41.483)
  lamp(x,38)
  room(name,x,37.42,[-12.9,-4.9,6.6,13.61][j],34.35,0,x,39.6)
 if floor==0:
  prop('LinenCart',-6.97,0,35.43);bounds(-6.97,.86,35.43,.708,1.72,.697)
  prop('SupplyCrate',14.89,0,35.63);bounds(14.89,.56,35.63,1.036,1.114,1.016)
 sign(1,42,'비상계단   ▲' if floor==0 else '비상계단',0)
 letters(str(floor+1)+'F',1,3.26,41.89,.48,0,accent)
 for z in [9.1,19.3,30.6]:
  for x in [-7.49,7.49]:
   pillar(x,z)
 if floor==0:
  # Full-height continuous obstructions anchored inside both side walls. The
  # smaller boxes below cover equipment projecting beyond the blocked strip.
  # East of admissions: the bed has jammed sideways against a linen trolley.
  prop('WardBed',5.967,.002,14.42,86)
  prop('LinenCart',7.477,.002,14.37,-4)
  prop('SupplyRack',6.61,.002,15.53,178)
  prop('IVStand',5.115,.002,15.34,26)
  bounds(6.35,1.84,14.408,3.31,3.76,.974)
  bounds(6.61,1.113,15.53,2.112,2.23,.839)
  bounds(5.115,1.026,15.34,.448,2.054,.445)
  # West of admissions: a mobile privacy screen, wheelchair and instrument cart.
  prop('FoldingScreen',-6.35,.002,15.086,-6)
  prop('Wheelchair',-5.66,.002,13.846,119)
  prop('RecordsCart',-7.293,.002,14.036,-17)
  bounds(-6.35,1.84,15.086,3.31,3.76,1.018)
  bounds(-5.66,.54,13.846,1.301,1.084,1.241)
  bounds(-7.293,.491,14.036,.946,.985,.684)
  # Spilled medical records between the two sets of west ward doors.
  prop('FallenRecords',-6.73,.002,24.592,3)
  prop('Files',-5.193,.002,24.566,86)
  prop('Remnant08',-6.693,.003,23.872,44)
  prop('Remnant17',-6.94,.003,23.915,-17)
  bounds(-6.35,1.84,24.692,3.31,3.76,.943)
  bounds(-5.193,1.057,24.566,.635,2.115,1.708)
 # Fixed scatter, grouped where the materials came from.
 for j,x,z,turn in [
 (1,-1.83,4.27,22),(2,-2.06,4.48,-63),(4,-12.37,1.14,17),(5,-14.87,2.61,59),
 (7,-3.75,6.86,-35),(8,10.55,6.12,22),(9,2.82,8.16,46),(10,1.56,7.988,-41),
 (11,-2.63,8.1,77),(12,12.59,5.92,-10),(13,10,5.84,9),(14,11.08,11.65,42),
 (15,6.03,13.41,-56),(16,6.52,13.7,84),(17,5.95,13.76,21),(18,-5.55,17,-19),
 (19,7.77,40.89,27),(20,.13,26.31,10),(6,5.04,37.52,36),(3,15.12,38.83,-21),
 (10,-11.23,20.21,18),(11,-10.87,20.46,41),(14,-12.3,22.43,52),(3,6.35,26.32,12),
 (2,6.98,26.2,-31),(1,-6.21,30.79,72),(4,-6.34,30.56,31),(9,-10.9,26.47,12),
 (12,12.29,25.72,101),(7,1.34,10.98,43),(13,10.28,13.56,93),(18,12.81,39.32,21),
 (17,-5.53,33.72,47),(6,-7.81,32.95,-36),(15,-.82,35.08,55),(8,-5.14,39.19,81)]:
  prop('Remnant%02d'%j,x,.004,z,turn)
 join_wall_ends()
 save()

if __name__=='__main__' and '--ward2' in sys.argv:
 washroom_panels()
 roomset(1)
elif __name__=='__main__':
 washroom_panels()
 for index in range(4):roomset(index)
 with open(OUT+'Palette.json','w') as f:json.dump(dict(entries=[dict(key='HW_'+k,hex=v) for k,v in palette.items()]),f)
 bpy.ops.wm.save_as_mainfile(filepath=SRC+'Haewol.blend',copy=True,compress=True)
 print('Four wards exported')

