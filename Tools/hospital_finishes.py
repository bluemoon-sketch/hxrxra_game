"""Bake a 5 x 5 terrazzo library, painted wall and rain-washed enamel in Blender."""
exec(open('C:/Repos/hxrxra_game/Tools/hospital_surfaces.py',encoding='utf8').read().split('x=np.arange(W')[0])
def normal(name,z,amount):
    dy,dx=np.gradient(z)
    n=np.stack((-dx*amount,-dy*amount,np.ones_like(z)),axis=2)
    n/=np.linalg.norm(n,axis=2,keepdims=True)
    write(name,np.dstack((.5+.5*n,np.ones_like(z))),True)
W=H=410
y,x=np.indices((H,W),dtype='f')
atlas=np.ones((H*5,W*5,4),dtype='f')
relief=np.zeros(atlas.shape[:2],dtype='f')
for j in range(25):
    base=noise(4,4)*.59+noise(14,14)*.29+noise(47,47)*.12
    grit=rng.standard_normal((H,W),dtype='f')
    fleck=noise(142,142)+grit*.22
    stone=grit*.031+fleck*.04+smooth((abs(fleck)-1.01)*2)*np.sign(fleck)*.23
    scuff=noise(19,20)*.26+base+noise(4,95)*.06
    patina=smooth((scuff-.39)*1.64)
    d=np.minimum(np.minimum(x,y),409-np.maximum(x,y))
    edge=smooth((5-d+grit*.39+base*1.8)*.75)
    loss=smooth((3-d+noise(8,9)*4+fleck)*.34)
    # Small spalls localized to a corner, with a bright exposed lip and a dark core.
    gap=(random.uniform(.7,1.5)*x+y+noise(12,14)*6+fleck*2)
    chip=smooth((random.uniform(22,72)-gap)*.48) if j in [2,5,7,9,12,15,19,23] else x*0
    cut=x*0
    if 14<=j<21:
        path=(x-180)*random.uniform(-1.15,1.15)+random.uniform(50,300)+noise(6,1)*18+noise(24,2)*6+noise(101,4)*1.8
        cut=smooth(2.15-abs(y-path)+.22*grit)*smooth((380-x)*.014)
        fork=path+(x-164)*.94+noise(14,2)*4
        cut=np.maximum(cut,smooth(1.6-abs(y-fork)+.18*grit)*smooth((x-165)*.12)*smooth((294-x)*.02))
    water=smooth((base+.18*grit+.32)*1.4) if j>=21 else 0
    v=random.uniform(.59,.64)+stone+.039*base-.099*patina-.36*edge-.135*loss-.32*cut-.083*water-.22*chip+.09*np.roll(chip,-2,axis=1)
    h=slice((j//5)*H,(j//5+1)*H);w=slice((j%5)*W,(j%5+1)*W)
    atlas[h,w,:3]=v[:,:,None]*np.array([1.004,1,.929+random.random()*.047])
    atlas[h,w,2]-=.048*patina
    relief[h,w]=.022*stone-.44*edge-.24*loss-.19*cut-.42*chip
write('WardStone',atlas);normal('WardStoneN',relief,2.5)
W=H=1536
y,x=np.indices((H,W),dtype='f')
grain=rng.standard_normal((H,W),dtype='f')
blot=noise(7,6)*.52+noise(22,21)*.23+noise(59,71)*.16+noise(210,220)*.095+grain*.063
seep=smooth((noise(165,4)*.48+blot-.4)*1.9)*smooth((y-880)/588)
chips=smooth((blot-.71)*6)
v=.892+blot*.056+grain*.025-.28*seep-.173*chips
write('Chalk',np.stack((v-.018*seep,v-.042*chips,.968*v-.084*chips,np.ones_like(v)),axis=2))
normal('ChalkN',-.215*chips+.017*grain+.058*blot,1.4)
W,H=3072,1184
y,x=np.indices((H,W),dtype='f');x=x*8.52/W-4.26;y=(y/H-.5)*3.28
grain=rng.standard_normal((H,W),dtype='f')
rust=noise(110,19)*.04+noise(460,190)*.034+grain*.018
border=smooth((abs(y)-.601+rust*.42)*10)
run=np.zeros_like(x)
for a in [-4.14,-2.626,-.748,1.473,3.466,4.14]:
    for b in [.56,-.57]:
        drop=b-y
        run+=np.exp(-np.abs(x-a+rust*.036)*64)*smooth((drop+.025)*36)*np.exp(-np.maximum(drop,0)*8)
v=.92+rust+noise(19,6)*.035-border*.17-.27*run
write('AgedSign',np.stack((v+.32*run+.11*border,v-.122*run,v-.25*run-.089*border,np.ones_like(v)),axis=2))
print('25 surfaces ready')
