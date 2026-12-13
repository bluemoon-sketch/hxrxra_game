import bpy,numpy as np,os
ROOT='C:/Repos/hxrxra_game';out=ROOT+'/Assets/Game/Art/Textures';os.makedirs(out,exist_ok=True)
rng=np.random.default_rng(1047);n=512;y,x=np.mgrid[0:n,0:n]
for name in ['Plaster','Concrete','Wood','Steel']:
    noise=rng.random((n,n))*.1
    base=.78+noise+.06*np.sin(x*.07)*np.sin(y*.043)
    for i in range(40):
        cx,cy=rng.uniform(0,n,2);sx,sy=rng.uniform(5,70,2)
        base-=rng.uniform(.025,.18)*np.exp(-((x-cx)**2/sx**2+(y-cy)**2/sy**2))
    if name=='Wood':base-=.16*(np.sin(x*.4+.6*np.sin(y*.03))*.5+.5);base[:,::128]*=.45
    if name=='Concrete':base[np.mod(x,128)<2]*=.65;base[np.mod(y,128)<2]*=.65
    if name=='Steel':base-=.12*np.maximum(0,np.sin(x*.19+y*.005))
    rgb=np.stack([base,base*.97,base*.91,np.ones_like(base)],axis=-1).clip(0,1).astype(np.float32)
    img=bpy.data.images.new('Baked_'+name,width=n,height=n);img.pixels.foreach_set(rgb.ravel());img.filepath_raw=out+'/'+name+'.png';img.file_format='PNG';img.save()
