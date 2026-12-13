"""Finishing pass for Horora's skinned face, fringe and twin tails."""
import bpy
import math
import numpy as np


def face_depth(x,y,z):
    """Smooth the transition from the eye sockets to the cheek in rest space."""
    if not (1.35<z<1.462 and -.121<y<-.060 and abs(x)<.078):return y
    def ramp(t):
        t=max(0.,min(1.,t))
        return t*t*(3-2*t)
    a,d,h=abs(x)*1000,-y*1000,z*1000-1400
    w=ramp((78-a)/20)*ramp((d-60)/19)*ramp((h+50)/16)*ramp((62-h)/16)
    w*=1-ramp((h-33)/14)*ramp((d-107)/9)
    eye=ramp((h+8)/26)
    curve=105.5-(.0046-.0033*eye)*a*a
    nose=10*math.exp(-((h-4)/12)**2-(a/9)**2)
    # Blend back to the existing lip, jaw and temples.
    low=ramp((-h-8)/20)
    w*=1-low*ramp((a-10)/30)
    target=curve+nose-.012*min(h+9,0)**2
    return y-.001*w*8.35*math.tanh((target-d)/11)


def fringe_uv(x,y,z):
    def ramp(t):
        t=max(0.,min(1.,t))
        return t*t*(3-2*t)
    s=abs(x)*1000
    h=z*1000
    px=s*.925
    py=214-(h-1433)*.973+15*ramp((h-1525)/90)
    # Project a continuous crown and taper the side locks into the cheeks.
    lock=ramp((s-72)/38)*ramp((h-1354)/46)*ramp((1586-h)/66)
    low=ramp((1480-h)/84)
    # Keep the painted tips off the cheek blush.
    cheek=ramp((s-46)/20)*ramp((90-s)/17)*ramp((1412-h)/25)*ramp((h-1355)/18)
    px+=lock*(6*low-.55*max(0,s-111))-6*cheek
    py-=lock*(26*low+4)+8*ramp((s-67)/18)*ramp((1432-h)/46)*ramp((h-1354)/26)
    px*=1-.09*ramp((h-1510)/70)*ramp((s-28)/55)
    py=max(py,35+.0056*px*px)
    return ((496+math.copysign(px,x))/992,1-py/1586)

def seam_uv(verts,slots,uv,atlas,repair,tail):
    # Diffuse the local hair shade across the isolated Rodin seam repairs.
    p=verts.reshape(-1,3)
    tint=np.zeros((int(p.max())+1,2))
    h,w=atlas.shape[:2]
    u,v=uv.reshape(-1,3,2).mean(1).T
    rgb=atlas[(v*h).astype(int)%h,(u*w).astype(int)%w]
    good=(slots==0)&~repair
    values=np.stack((rgb[good,1]*255,np.ones(good.sum())),axis=1)
    for col in p[good].T:np.add.at(tint,col,values)
    patch=p[repair]
    ids,inv=np.unique(patch,return_inverse=True)
    shade,count=tint[ids].T
    known=count>0
    mean=np.divide(shade,count,out=np.full(len(ids),132.),where=known)
    ix=inv.reshape(-1,3)
    start=ix.ravel()
    end=ix[:,[1,2,0]].ravel()
    for _ in range(24):
        avg=np.bincount(start,weights=mean[end])/np.bincount(start)
        mean=np.where(known,.88*mean+.12*avg,avg)
    # Sample dark-to-light strips of the existing Locks and Face maps.
    left,top,length=(269,596,9) if tail else (618,64,12)
    t=np.clip((mean[inv.ravel()]-74)/92,0,1)
    return np.stack(((left+.5+length*t)/992,np.full(inv.size,1-(top+.5)/1586)),axis=1)


def remap(points,verts,sizes,slots,uv,atlas,tail):
    starts=np.r_[0,np.cumsum(sizes)[:-1]]
    x,y,z=(np.add.reduceat(points[verts],starts)/sizes[:,None]).T
    # Filled caps on both sides of a tie originally share a single flat texel.
    size=np.maximum.reduceat(np.linalg.norm(uv-np.repeat(uv[starts],sizes,axis=0),axis=1),starts)
    repair=(slots==0)&(size<1e-7)&(z>1.32)&(abs(x)>.14)&(sizes==3)
    if tail:repair|=slots==1
    tri=sizes==3
    corners=np.repeat(tri,sizes)
    seam=np.repeat(repair,sizes)
    if repair.any():
        uv[seam]=seam_uv(verts[corners],slots[tri],uv[corners],atlas,repair[tri],tail)
    if not tail:
        fringe=((slots==1)&(abs(x)>.048)&(z>1.354))|((z>1.521)&(y<-.025)&(abs(x)<.124))
        section=np.repeat(fringe,sizes)
        uv[section]=[fringe_uv(*points[i]) for i in verts[section]]
        slots[fringe]=1
    slots[repair]=1


def read_colors(path):
    im=bpy.data.images.load(path,check_existing=True)
    w,h=im.size
    pixels=np.empty(w*h*4,np.float32)
    im.pixels.foreach_get(pixels)
    return pixels.reshape(h,w,4)[:,:,:3]


def ease(t):
    t=max(0.,min(1.,t))
    return t*t*(3-2*t)

def sculpt(x,y,z):
    a,d,h=abs(x)*1000,-y*1000,z*1000-1400
    # Pull the projecting edge of the lock away from the eyeball.
    temple=ease((a-56)/24)*ease((117-a)/25)*ease((d-38)/28)*ease((h+29)/25)*ease((65-h)/34)
    d-=8.5*temple
    # Set the cheek back, and flare the outer curl away from it.
    tip=ease((a-71)/18)*ease((117-a)/22)*ease((d-34)/32)*ease((h+21)/16)*ease((39-h)/34)
    x+=math.copysign(.003*tip,x)
    z-=.002*tip
    d+=2.8*tip
    # Ease the sharp ridge on the little V at the bridge of the nose.
    bridge=ease((28-a)/21)*ease((d-104)/17)*ease((h-35)/17)*ease((107-h)/42)
    d-=4*bridge
    return x,-d*.001 if temple+bridge+tip else y,z


def hair_uv(x,y,z):
    a,h=abs(x)*1000,z*1000-1400
    px=a*.925
    py=214-(h-33)*.973+15*ease((h-125)/90)
    t=ease((a-72)/42)
    low=ease((80-h)/62)
    side=ease((a-71)/18)*ease((h+20)/21)*ease((100-h)/42)
    px+=side*(86+.62*(a-84)-px)
    py-=t*(21*low+4)+ease((a-69)/21)*ease((47-h)/57)*17
    px-=5*ease((a-48)/19)*ease((86-a)/16)*ease((14-h)/20)*ease((h+26)/16)
    px*=1-.09*ease((h-110)/70)*ease((a-28)/55)
    py=max(py,35+.0056*px*px)
    return ((496+math.copysign(px,x))/992,1-py/1586)

def wrap(points,verts,sizes,slots,uv):
    x,y,z=(np.add.reduceat(points[verts],np.r_[0,np.cumsum(sizes)[:-1]])/sizes[:,None]).T
    front=(slots==1)&(z>1.369)&(abs(x)<.14)&(y<-.03)
    section=np.repeat(front,sizes)
    uv[section]=[hair_uv(*points[i]) for i in verts[section]]



def finish(scene,atlas_path):
    atlas=read_colors(atlas_path)
    for name in ('Twins_Body','Tail_L','Tail_R'):
        data=scene.objects[name].data
        if data.get('portrait_contour'):continue
        tail=name.startswith('Tail_')
        if not tail:
            for v in data.vertices:
                v.co.y=face_depth(*v.co)
        points=np.array([v.co[:] for v in data.vertices])
        slots=np.empty(len(data.polygons),np.int32)
        sizes=np.empty_like(slots)
        data.polygons.foreach_get('material_index',slots)
        data.polygons.foreach_get('loop_total',sizes)
        verts=np.empty(len(data.loops),np.int32)
        data.loops.foreach_get('vertex_index',verts)
        uv=data.uv_layers.active.data
        values=np.empty((len(verts),2),np.float32)
        uv.foreach_get('uv',values.ravel())
        remap(points,verts,sizes,slots,values,atlas,tail)
        if not tail:
            for i,(x,y,z) in enumerate(points):
                if 1.34<z<1.66:points[i]=sculpt(x,y,z)
            data.vertices.foreach_set("co",points.astype(np.float32).ravel())
            wrap(points,verts,sizes,slots,values)
        uv.foreach_set('uv',values.ravel())
        data.polygons.foreach_set('material_index',slots)
        data['portrait_contour']=True
        data.update()
