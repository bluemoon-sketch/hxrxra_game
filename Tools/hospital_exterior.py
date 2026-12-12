exec(compile(open('C:/Repos/hxrxra_game/Tools/hospital.py',encoding='utf8').read().split("if __name__")[0].replace("workshop('Haewol')","workshop('NightYard')"),'hospital','exec'))
random.seed(859)
def source(n):
 source_scene=bpy.data.scenes.get('Source_'+n)
 if not source_scene:
  source_scene=workshop('Source_'+n)
  bpy.ops.import_scene.gltf(filepath=R+'/ArtSource/Rodin/'+n+'.glb')
 bpy.context.window.scene=s
 origin=next(o for o in source_scene.objects if o.type=='MESH')
 o=origin.copy();o.name='Rodin_'+n;o.data=origin.data.copy();s.collection.objects.link(o)
 m=o.data.materials[0].copy();o.data.materials[0]=m;m.name='HX_'+n
 tex=next(t for t in m.node_tree.nodes if t.type=='TEX_IMAGE')
 tex.image.filepath_raw=OUT+n+'.png';tex.image.file_format='PNG';tex.image.save()
 return o
o=source('Sanatorium')
# Slice out a walk-through portal and repeat a window storey before the rooftop.
bm=bmesh.new();bm.from_mesh(o.data)
for point,normal in [((0,-.704,0),(0,1,0)),((0,0,-.534),(0,0,1)),((0,0,-.136),(0,0,1)),((0,0,.209),(0,0,1))]:
 bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=point,plane_no=normal,dist=.000001)
def drop(p):
 x,y,z=p
 return z<-.886 or (z<-.534 and (y>-.704 or abs(x)<.16))
bmesh.ops.delete(bm,geom=[p for p in bm.faces if drop(p.calc_center_median())],context='FACES')
window=[f for f in bm.faces if -.136<f.calc_center_median().z<.209]
roof=[f for f in bm.faces if f.calc_center_median().z>=.209]
newroof=bmesh.ops.duplicate(bm,geom=roof)['geom']
for v in newroof:
 if isinstance(v,bmesh.types.BMVert):v.co.z+=.345
bmesh.ops.delete(bm,geom=roof,context='FACES')
new=bmesh.ops.duplicate(bm,geom=window)['geom']
for v in new:
 if isinstance(v,bmesh.types.BMVert):v.co.z+=.345;v.co.y-=.002
for v in bm.verts:
 x,y,z=v.co;v.co=(-x*20.7,-y*12.6-8.70,(z+.886)*10.55)
bm.to_mesh(o.data);bm.free();o.data.update();export('Sanatorium',[o]);o.hide_set(True)
for key,source_key in [('FaultA','Warm'),('FaultB','Moon')]:
 palette[key]=palette[source_key];M[key]=mat(key)
for key in ['Sign','Tile','Gasket','Oxide','Soffit','Tube','Dirty','Drip','Porcelain','Seal']:
 palette[key]='888888';M[key]=mat(key)
start('Yard')
block(0,-.18,-16,78,.34,65,'Loam',True)
block(0,-.052,-15.1,5.9,.106,30.2,'Wet',True)
for side in [-1,1]:block(side*9.21,1.73,-.148,15.34,3.46,.135,'Plinth')
for a in [-1,1]:
 block(a*3,.094,-15,.17,.20,30,'Plinth',True)
 bounds(a*4.35,1.7,-15,.25,3.6,30)
 for z in [-4.2,-13.2,-23]:
  x=a*3.42
  # Bolted cast base, service panel and articulated swan neck.
  block(x,.062,z,.49,.14,.49,'Plinth',True)
  bounds(x,2.34,z,.23,4.61,.23)
  for dx in [-.155,.155]:
   for dz in [-.155,.155]:tube((x+dx,.128,z+dz),(x+dx,.19,z+dz),.023,'Rusty',n=6)
  def pole(h,k,r,q,mat='Skirt'):tube((x,h,z),(x,k,z),r,mat,q,24)
  pole(.13,.17,.214,.214);pole(.17,.26,.178,.127)
  pole(.26,.95,.127,.108);pole(.95,1.09,.116,.073);pole(1.09,4.18,.073,.051)
  for y,r in [(.26,.137),(.93,.121),(1.06,.092),(3.85,.063),(4.15,.061)]:pole(y,y+.026,r,r,'Nickel')
  block(x,.612,z-.117,.128,.308,.026,'Plinth')
  for y in [.48,.75]:tube((x,y,z-.122),(x,y,z-.135),.011,'Nickel')
  p=(x,4.18,z)
  for i in range(1,16):
   t=i/15*math.pi*.5;q=(x-a*.49*(1-math.cos(t)),4.18+.68*math.sin(t),z)
   tube(p,q,.051,'Skirt',n=16);p=q
  tube(p,(x-a*.93,4.86,z),.051,'Skirt',n=16)
  tube((x,3.88,z),(x-a*.78,4.86,z),.018,'Nickel',n=12)
  cx=x-a*.99
  oval(cx,4.856,z,.397,.117,.205,'Skirt',32)
  oval(cx,4.809,z,.416,.049,.22,'Nickel',32)
  oval(cx,4.783,z,.414,.046,.223,'Ink',32)
  broken=a<0 and z==-4.2
  lens='FaultA' if a<0 and z==-13.2 else 'FaultB' if a>0 and z==-4.2 else 'Warm' if a<0 else 'Moon'
  if not broken:oval(cx,4.754,z,.366,.092,.184,lens,32)
  else:
   # Rim unlatched at the curb side. The hinge and the retaining cable carry it.
   from mathutils import Quaternion
   pivot=Vector((cx-.361,4.75,z));rot=Quaternion(Vector((0,0,1)),-1.03)
   def hinge(p):return pivot+rot@(Vector(p)-pivot)
   def rim(t):return hinge((cx+.36*math.cos(t),4.744,z+.176*math.sin(t)))
   for j in range(40):
    tube(rim(j*math.tau/40),rim((j+1)*math.tau/40),.015,'Oxide',n=8)
   for j in [-3,-2,-1,0,1,2,3]:
    x0=j*.091;h=math.sqrt(1-(x0/.36)**2)
    def wire(t):return hinge((cx+x0,4.743-.071*h*math.sin(t),z+.174*h*math.cos(t)))
    for k in range(10):tube(wire(k*math.pi/10),wire((k+1)*math.pi/10),.006,'Nickel')
   tube((cx-.22,4.724,z),(cx+.212,4.724,z),.045,'Dirty',n=24)
   tube((cx+.205,4.726,z),(cx+.286,4.726,z),.06,'Oxide',n=24)
   tube((cx+.23,4.738,z-.103),rim(-.48),.004,'Gasket')
  for j in ([] if broken else range(-3,4)):
   dx=j*.088;h=math.sqrt(1-(dx/.368)**2)
   for k in range(10):
    def rib(i):return (cx+dx,4.754-.097*h*math.sin(i*.31416),z+.188*h*math.cos(i*.31416))
    tube(rib(k),rib(k+1),.005,'Skirt',n=6)
  for j in range(-3,4):block(cx+j*.059,4.957,z,.022,.048,.237,'Skirt')
 for j in range(30):
  z=-.5-j
  block(a*2.87,.009,z,.151,.011,.992,'Ink')
  for off in [-.075,.075]:block(a*2.87+off,.015,z,.01,.012,.98,'Rusty')
  for k in range(20):block(a*2.87,.018,z-.477+.05*k,.142,.014,.018,'Plinth')
 # Leaf litter beside the storm drains. Each leaf has an arched spine.
 for i in range(440):
  x=a*(2.77-random.random()**3*2.64);z=random.uniform(-29,-2);theta=random.uniform(0,6.28);size=random.uniform(.045,.129)
  axis=Vector((math.sin(theta),0,math.cos(theta)))*size
  span=Vector((math.cos(theta),0,-math.sin(theta)))*size*.32
  mid=Vector((x,.014,z));tip=mid+.66*axis;root=mid-.44*axis
  add(random.choice(['Bark','Oak','Fern','Rusty','Loam']),[root,mid+span,tip,mid-span,mid+Vector((0,.013,0))],[(0,1,4),(1,2,4),(2,3,4),(3,0,4)])
bounds(0,1.6,-29.65,10,3.2,.25)
# Trim and seal the Rodin facade at the architectural opening.
for x in [-3.34,3.34]:
 for z in [-2.875,-.61]:bounds(x,1.6,z,.79,3.23,.39)
# Real raised enamel letters, set individually to keep the six syllables evenly spaced.
for j,ch in enumerate('명숙종합병원'):
 cr=bpy.data.curves.new('EnamelType','FONT');cr.body=ch;cr.font=font;cr.align_x='CENTER';cr.align_y='CENTER';cr.size=.975
 cr.extrude=.031;cr.bevel_depth=.003;cr.bevel_resolution=1;cr.resolution_u=4
 obj=bpy.data.objects.new('Type',cr);s.collection.objects.link(obj)
 geo=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
 center=-2.16+j*.954+(.305 if j>1 else 0)
 add('Porcelain',[(center+p.co.x,3.34+p.co.y,-3.38-p.co.z) for p in geo.vertices],[f.vertices[:] for f in geo.polygons])
 bpy.data.objects.remove(obj,do_unlink=True);bpy.data.curves.remove(cr)
for w,h in [(.808,.266),(.266,.808)]:block(-3.30,3.34,-3.377,w,h,.082,'Seal')
for a in [-1,1]:
 bounds(a*2.487,1.43,-.46,1.8,2.93,.362)
 block(a*1.582,1.277,-.307,.126,2.554,.862,'Oxide',True)
 block(a*1.61,1.285,.088,.214,2.57,.112,'Nickel')
 block(a*1.542,1.285,.14,.034,2.57,.014,'Gasket')

block(0,2.99,-.49,6.94,.81,.42,'Oxide')
block(0,2.56,-.29,3.32,.087,.891,'Nickel')
block(0,2.72,-.28,3.15,.249,.589,'Gasket')
block(0,2.81,.204,.646,.235,.009,'Backlit')
letters('EXIT',0,2.81,.212,.219,2,'ExitPrint')
block(0,.008,-.336,3.04,.016,.84,'Nickel')
block(0,.011,1.10,2.43,.021,1.351,'Ink')
# Directional lettering kept independent of the weathered plate.
letters('응급실',-2.18,1.86,-.723,.224);letters('24 H',-2.18,1.54,-.723,.21)

save()
start('GlassLeaf')
block(.700,1.1925,0,1.132,2.09,.009,'GlassDoor')
for x in [.141,1.259]:block(x,1.1925,.021,.024,2.105,.119,'Gasket')
for y in [.152,2.233]:block(.70,y,.021,1.118,.024,.119,'Gasket')
# Scale the same enamel Rodin plate as the ward signs. Keep its UVs and
# rim, rotating the inside plate so its raised face points into the lobby.
bpy.ops.import_scene.fbx(filepath=OUT+'IntakeHeader.fbx')
header=next(o for o in bpy.context.selected_objects if o.type=='MESH')
panel=bmesh.new()
for side in (-1,1):
 old=set(panel.verts)
 panel.from_mesh(header.data)
 for v in set(panel.verts)-old:
  x,y,z=header.matrix_world@v.co
  v.co=(-.713+side*x*.368/1.77,side*(.0125+y*.015/.076),1.435+(z-.2655)*.127/.531)
bpy.data.objects.remove(header,do_unlink=True)
panel.normal_update()
data=bpy.data.meshes.new('Plate')
panel.to_mesh(data);panel.free()
plate=bpy.data.objects.new('GlassLeaf_Plate',data);s.collection.objects.link(plate)
data.materials.append(M['Plate']);objs.append(plate)
for y in [1.426,1.444]:block(.709,y,0,1.115,.003,.010,'Frost')
save(False)
start('DoorText')
for k in [-1,1]:
 letters('미세요' if k<0 else '당기세요',0,1.437,k*.0208,.0725,0 if k<0 else 2)
save(False)
start('Rain')
for j in range(4100):
 x=random.uniform(-12,12);z=random.uniform(-29,-3.46);y=random.uniform(0,11);h=random.uniform(.062,.239)
 add('Rain',[(x,y,z),(x+.0045,y,z),(x+.026,y+h,z),(x+.0215,y+h,z)],[(0,1,2,3)])
save(False)
def monsters():
 for n,h in [('WardPatient',2.17),('Crawler',1.04),('Matron',2.03),('Warden',3.24)]:
  o=source(n)
  low=min(v.co.z for v in o.data.vertices);scale=h/o.dimensions.z
  for v in o.data.vertices:v.co.z-=low;v.co*=scale
  o.data.update();export(n,[o]);o.hide_set(True)
monsters()
for n,extent in [('Pine',1),('Oak',1),('FernBank',1),('Thicket',1),('Wheelchair',1.08),('Surgical',2.11),('TheatreLight',1.57),('Monitor',1.49)]:
 o=source(n)
 low=min(v.co.z for v in o.data.vertices)
 scale=extent/(max(o.dimensions) if n=='Surgical' else o.dimensions.z)
 for v in o.data.vertices:v.co.z-=low;v.co*=scale
 o.data.update()
 print(n,tuple(round(i,2) for i in o.dimensions[:]),len(o.data.polygons))
 export(n,[o]);o.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=SRC+'NightYard.blend',copy=True,compress=True)
bpy.context.window.scene=bpy.data.scenes['Rodin_Game']

