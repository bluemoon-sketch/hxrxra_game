"""Deciduous trees and understory in metres. Tapering stems with connected lobed leaves."""
exec(compile(open('C:/Repos/hxrxra_game/Tools/hospital.py',encoding='utf8').read().split("if __name__")[0].replace("workshop('Haewol')","workshop('RainGrove')"),'hospital','exec'))
random.seed(1238)
U=random.uniform
up=Vector((0,1,0))
def ray(a,h=0):return Vector((math.cos(a),h,math.sin(a)))
def twig(path,rad,end,steps=7):
 verts=[];faces=[]
 for i,p in enumerate(path):
  d=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
  u=d.orthogonal().normalized() if not i else (u-d*d.dot(u)).normalized()
  v=d.cross(u)
  for n in range(steps):
   t=math.tau*n/steps
   r=(rad+(end-rad)*i/(len(path)-1))*(1+.055*math.cos(5*t))
   verts.append(p+(math.cos(t)*u+math.sin(t)*v)*r)
   if i:
    j=(i-1)*steps+n;k=(i-1)*steps+(n+1)%steps
    faces.append((j,k,k+steps,j+steps))
 add("Bark",verts,faces)
def blade(p,d,w,color):
 side=d.cross(up).normalized()*w
 add(color,[p,p+d*.35-side,p+d*.64-side*.69,p+d-up*.011,p+d*.66+side*.79,p+d*.38+side,p+d*.51+up*(w*.43)],[(j,(j+1)%6,6) for j in range(6)])
def spray(p,a,size,h):
 d=ray(a,h)*size
 twig([p,p+.5*d+up*.04,p+d],size*.022,.002,4)
 shade=random.choice(['Fern','Teal','Sea','Fern'])
 for i in range(9):
  k=(i+1)/10
  length=size*U(.28,.49)
  blade(p+d*k+up*(.078*min(k,1-k)),length*ray(a+(1 if i%2 else -1)*U(.49,1.38),U(-.91,.32)),length*.214,shade)
def tree(name,n):
 start(name)
 origin=Vector((0,-.13,0));yaw=U(0,6.28)
 axis=ray(yaw)
 trunk=[origin+up*i*.72+axis*(.095*i+.08*math.sin(i*1.9))+ray(yaw+1.57)*(.145*math.sin(i)) for i in range(15)]
 twig(trunk,.243,.024,18)
 for i in range(8):
  a=ray(i*.785)*U(.78,1.34)
  twig([origin+up*U(.48,.88),origin+a*.29+up*.21,origin+a*.67+up*.138,origin+a],.142,.019,8)
 for i in range(n):
  k=4+int(i/n*10)
  center=trunk[k];a=i*2.4+yaw
  d=ray(a)
  length=U(2.29,3.92)*(1-.6*max(0,(k-9)/5))
  h=U(.22,1.69)
  b=[center]
  for j in range(1,6):
   b.append(b[-1]+ray(a+U(-.4,.4))*length*.2+up*(h*.21+U(-.16,.22)))
  twig(b,.085*(length/3),.008)
  for j in range(6):
   az=a+(1 if j%2 else -1)*U(.4,1.57)
   p=b[min(5,2+j//2)]
   q=p+ray(az,U(.15,.91))*U(.43,.79)
   r=q+ray(az+.3,U(-.52,.36))*U(.28,.58)
   twig([p,q,r],.027,.004,5)
   for t in range(5):
    spray(q.lerp(r,t/4),az+(1 if t%2 else -1)*U(.36,1.64),U(.31,.55),U(-.92,.79))
  spray(b[-1],a,.54,.43)
 save(False)
tree('Elm',19);tree('Ash',15)
start('Bracken')
for j in range(23):
 a=j*2.4;root=ray(a)*U(.04,.32);root.y=-.029
 length=U(.35,.73);height=U(.42,.98)
 def rachis(t):return root+ray(a)*(length*t*t)+up*(height*math.sin(t*2.03))
 twig([rachis(i/8) for i in range(9)],.006,.001,4)
 for i in range(5,19):
  t=i/19
  for sg in [-1,1]:
   span=(1.28-t)*U(.082,.174)
   blade(rachis(t),span*ray(a+sg*1.18,.92-t*1.09),.15*span,random.choice(['Sea','Fern','Teal']))
save(False)
start('Sedge')
for i in range(218):
 a=U(0,math.tau);p=ray(a)*U(.02,.66);p.y=-.04
 d=ray(a+U(-.5,.5));w=d.cross(up)*U(.004,.018);h=U(.16,.61)
 bend=p+up*h*.73+d*.10
 add(random.choice(['Sea','Fern','Loam','Oak' if i%17==0 else 'Teal']),[p-w,p+w,bend+w*.55,bend-w*.55,p+up*h+d*U(.15,.42)],[(0,1,2,3),(3,2,4)])
save(False)
# Continuous irregular verge with raised forest banks beyond the accessible path.
start('Banks')
for k in ['Mud','Pebble','Litter']:
 palette[k]='383729';M[k]=mat(k)
def smooth(q):
 q=max(0,min(1,q));return q*q*(3-2*q)
def floor(x,z):
 edge=max(abs(x)-3.06,-z-30.16)
 slope=smooth((edge-1.15)/10)
 return -.045+smooth(edge/.32)*(.068+.023*math.sin(4*x+z)*math.cos(z*3.6)+.017*math.sin(5*z+6*x))+slope*(2.65+.57*math.sin(z*.89+x*.23)+1.01*math.sin(x*.62-z*.39)+.31*math.sin(x*1.47-z*.85))
vs=[];fs=[]
for j in range(188):
 for i in range(177):
  x=(i-88)*.25;z=-j*.25
  vs.append((x,floor(x,z),z))
  if i*j:
   a=j*177+i
   fs.extend([(a-178,a-177,a),(a-178,a,a-1)])
add('Mud',vs,fs)
for i in range(3100):
 x=random.choice([-1,1])*U(3.15,6.7);z=U(-31,-.65)
 p=Vector((x,floor(x,z)+.011,z));d=ray(U(0,6.283))
 if i%11==0:
  w=U(.019,.096);oval(*p,w,w*.41,w*U(.59,1.52),'Pebble',n=6)
 elif i%9==0:
  q=p+d*U(.08,.48)
  tube(p,q,.011,'Bark',.004,5)
 else:
  w=U(.035,.122);blade(p,d*w,w*.32,random.choice(['Litter','Oak','Bark','Loam']))
save(False)
# Low, irregular broadleaf saplings in clumps overlapping the tall tree trunks.
start('Hazel')
for j in range(17):
 d=ray(j*2.4)
 p=d*U(.01,.31)-up*.18
 q=p+d*U(.27,.56)+up*U(.54,1.13)
 r=q+d*U(.15,.55)+up*U(.38,.84)
 twig([p,q,r],.022,.005,5)
 for t in range(6):
  spray(q.lerp(r,t/5),j*2.4+U(-1.49,1.49),U(.38,.65),U(-.16,.72))
save(False)
bpy.ops.wm.save_as_mainfile(filepath=SRC+'RainGrove.blend',copy=True,compress=True)
bpy.context.window.scene=bpy.data.scenes['Rodin_Game']
