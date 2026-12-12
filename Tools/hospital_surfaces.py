"""Bake unique 6 x 30m porous pavement, moisture, and normal detail in Blender."""
import bpy,numpy as np,math,random,os
OUT='C:/Repos/hxrxra_game/Assets/Game/Art/Hospital/'
rng=np.random.default_rng(604);random.seed(604)
W,H=1024,5120
def noise(w,h):
    a=rng.standard_normal((h+2,w+2),dtype=np.float32)
    def axis(n,d):
        z=np.arange(n,dtype='f')*d/n;i=z.astype('i');t=z-i.astype('f');return i,t*t*(3-2*t)
    i,u=axis(W,w);j,v=axis(H,h);b=a[:,i]*(1-u)+a[:,i+1]*u
    return b[j]*(1-v[:,None])+b[j+1]*v[:,None]
def fb(w):
    return noise(w,w*5)*.52+noise(w*2,w*10)*.31+noise(w*5,w*25)*.17
def write(n,rgb,linear=False):
    height,width=rgb.shape[:2];im=bpy.data.images.new(n,width=width,height=height,alpha=True)
    im.colorspace_settings.name='Non-Color' if linear else 'sRGB'
    im.alpha_mode='CHANNEL_PACKED'
    im.pixels.foreach_set(rgb.clip(0,1).astype('f').ravel())
    im.filepath_raw=OUT+n+'.png';im.file_format='PNG';im.save();bpy.data.images.remove(im)
def smooth(a):
    x=a.clip(0,1);return x*x*(3-2*x)
x=np.arange(W,dtype='f')[None,:]/W*6-3
y=np.arange(H,dtype='f')[:,None]/H*30
broad=fb(3);chip=fb(35);rough=fb(144);grain=rng.standard_normal((H,W),dtype='f')
edge=smooth((abs(x)-2.23+.22*broad)*1.85)
dirty=fb(14)
wet=smooth((.49*broad+.29*dirty+.147*chip+.05*rough+.36*edge-.16)*2.4)
# Subdivided, splitting fracture paths with broken and lightened edges.
crack=np.zeros((H,W),dtype='f')
def split(px,py,angle,count,thick,depth):
    a=angle
    for j in range(count):
        a+=random.uniform(-.57,.57)+.16*(angle-a);size=random.uniform(4,16)
        if depth and random.random()<.07:split(px,py,a+random.choice([-1,1])*1.07,random.randint(6,30),thick*.69,depth-1)
        dx,dy=size*math.sin(a),size*math.cos(a);q=thick*(1-.67*j/count)*random.uniform(.63,1.38)
        for k in range(int(size)+1):
            ix,iy=int(px+dx*k/size),int(py+dy*k/size)
            if not (5<=ix<W-5 and 5<=iy<H-5):continue
            crack[iy-4:iy+5,ix-4:ix+5]=np.maximum(crack[iy-4:iy+5,ix-4:ix+5],np.clip(q+.51-radius,0,1))
        px+=dx;py+=dy
        if not (0<px<W and 0<py<H):break
radius=np.hypot(*np.mgrid[-4:5,-4:5]).astype('f')
for _ in range(63):split(random.randrange(W),random.randrange(H),random.random()*6.28,random.randint(16,68),random.uniform(.87,2.6),1)
stone=smooth((rough+.53*grain-.88)*2)
base=.104+.022*broad+.016*dirty+.021*chip+.02*rough+.015*grain+.092*stone
base*=1-.36*wet-.65*crack-.21*edge
paint=smooth((.048-abs(x+.025*dirty)) * 170)*smooth((.6-abs((y+.83)%2.55-1.275))*38)*smooth((chip+.41*rough+.22*grain+.5)*2)*(y<26.6)
lichen=edge*smooth((dirty+.49*chip+.31*rough+.15)*1.7)
rgba=np.ones((H,W,4),dtype='f')
for i,(shade,dirt,mark) in enumerate([(1,.096,.36),(1.02,.069,.23),(1.04,.015,.066)]):rgba[:,:,i]=base*shade+lichen*dirt+paint*mark
write('BrokenRoad',rgba)
height=(.20*grain+.22*rough+.4*stone+.31*chip-.92*crack)*(1-.9*wet)+dirty*.66
gy,gx=np.gradient(height)
rgba[:,:,0]=.5-.39*gx;rgba[:,:,1]=.5-.39*gy;rgba[:,:,2]=np.sqrt(np.clip(1-(.78*gx)**2-(.78*gy)**2,0,1))*.5+.5
write('RoadNormal',rgba,True)
rgba[:,:,:3]=0;rgba[:,:,3]=(.18+.044*rough+.045*dirty+.36*wet-.10*edge-.14*crack).clip(.04,.56)
write('RoadMoisture',rgba,True)
# Tiled distressed plaster, grit and water streaks, for interior surfaces.
W=H=1024
a=fb(4);b=fb(25);grain=rng.standard_normal((H,W),dtype='f');chip=fb(145)
leak=smooth((noise(80,4)+.4*b+.19*grain-.64)*1.54)
mold=smooth((a+.46*b+.3*chip+.13*grain-.55)*2)
v=.85+.08*b+.047*grain+.044*chip-.2*leak-.43*mold
rgba=np.ones((H,W,4),dtype='f')
for i,k in enumerate([.98,1,.95]):rgba[:,:,i]=v*k
write('Peeling',rgba)
print('Pavement and wall maps saved')
