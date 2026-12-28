"""Blender 5.3: refine the existing front and side profiles without rebinding Horora.

blender -b -P Tools/rodin_front_hair.py -- <source folder> <output folder>
Use Horora_Twins.fbx (d309315), Forest.fbx and Rain.fbx (b4eb7f8).
The FBX files share locks but have different vertex numbering after trimming.
"""
from pathlib import Path
import sys
import hashlib
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from rodin_refine import child, coords, polys, serialize, write, smooth_loops, parse_fbx, encode_bin

# Existing cross sections (first control point, points per ring, rings).
FRINGE = [(49765,72,55), (53725,36,49), (55489,32,37), (56673,36,49),
          (58437,32,37), (59623,20,66), (60943,20,52), (61983,20,65),
          (63283,16,14), (72456,28,79), (74668,16,46), (75404,16,47), (76156,16,47)]
SIDE = [(19092,36), (20244,22), (20948,71), (23220,64),
        (25268,50), (26868,50), (28468,36), (29620,36)]


def fade(x, start, end):
    u = np.clip((x-start)/(end-start), 0, 1)
    return u*u*(3-2*u)


def comb(rings, dx, dy, dz, width):
    center = rings.mean(axis=1, keepdims=True)
    rings[:,:,:2] += (rings[:,:,:2]-center[:,:,:2])*(width-1)[:,None,None]
    rings += np.stack(np.broadcast_arrays(dx,dy,dz), axis=-1)[:,None,:]


def fringe(p):
    # Stow the scalp under the moving bunches and soften the high part.
    x,y,z=p[43:10580].T.copy()
    root=fade(abs(x),98,139)*fade(y,-4,32)*fade(z,1541,1593)
    p[43:10580,0]-=np.sign(x)*root*18
    p[43:10580,2]-=root*14
    p[43:10580,2]+=fade(z,1570,1634)*.1
    for i, (start, size, count) in enumerate(FRINGE):
        r = p[start:start+size*count].reshape(count,size,3)
        z = r[:,:,2].mean(axis=1)
        tip = fade(z,1492,1441)
        bow = fade(z,1570,1490)*(1-tip)
        # Fan three overlapping ends out from the swept center lock.
        if i == 0:
            comb(r,-.4*tip-1.0*bow,.3*tip,2.25*tip,1-.17*tip-.065*bow)
        elif i == 9:
            comb(r,1.4*bow+1.0*tip,-1.45*bow-2.4*tip,-2.0*tip,1-.11*tip)
        elif i == 8:
            u = fade(z,1463,1440)
            comb(r,-6*u,-2.8*u,-.95*u,1-.1*u)
        elif i in (5,6,7,10):
            dx, dz = {5:(-3,1),6:(-1,4),7:(0,1),10:(4,0)}[i]
            comb(r,dx*tip + (1 if i == 7 else -1)*bow,-1.7*tip,dz*tip,1-.15*tip)
        else:
            sign = -1 if i in (1,2,11) else 1
            curl = fade(z,1505,1450)
            if i in (2,4):
                comb(r,sign*(2.2*bow-2*tip),-tip,-3*tip,1+.06*bow)
            elif i in (1,3):
                comb(r,sign*(2.4*bow-3.1*curl)+(-6.5 if i==1 else 1.8)*fade(z,1550,1470),-1.4*curl,-.5*curl,1-.27*curl)
            else:
                comb(r,sign*(2.7*bow+2*curl)+(-6.5 if i==11 else 1.8)*fade(z,1550,1470),-1.7*curl,2*curl,1-.21*curl)


    for a,k,l in FRINGE:
        r=p[a:a+k*l]
        frame(r)
        x,y,z=r.T.copy()
        if a in (53725,75404,56673,76156):
            taper = fade(z,1550,1490)*fade(z,1445,1480)
            r[:,0] -= np.where(x<0,4.7,1.5)*taper
        if a in (49765,60943,74668):
            r[:,0] += fade(-x,-4,25)*fade(z,1540,1480)*fade(z,1440,1454)*3.6
        # Round the openings at the outer corners of the eyes.
        r[:,0]+=np.sign(x)*fade(abs(x),67,91)*fade(z,1544,1469)*np.where(x<0,11.7,5.6)

        u,v=project(r).T
        if a in (53725,75404):
            r[:,0] += np.interp(v,[130,182,222,247,277,304,323,340], [0,-4.5,-2,2,4.5,4,2,0])
        if a in (55489,58437):
            r[:,0] -= np.sign(x)*2.6*fade(v,315,360)*fade(v,418,374)
        if a == 75404:
            r[:,0] += 3.0*fade(v,214,288)*fade(v,342,312)
        if a == 53725:
            r[:,0]+=fade(353,313,u)*np.interp(v,[223,253,270,292,313,329,344],[0,3.2,6.0,5.1,3.5,0,0])
        if a == 55489:
            r[:,0]-=fade(u,255,305)*fade(v,217,268)*fade(v,323,298)*2.15
        if a == 60943:
            r[:,0]-=fade(v,265,325)*fade(v,357,339)*2.3
        if a == 59623:
            r[:,0] += np.sign(x)*fade(v,156,262)*fade(v,325,287)*2.0

def temple(p):
    # Keep roots inside the cap. Offset the layers at the cheek and jaw.
    for side, shift in [(-1,0),(1,13056)]:
        for (first,count), (swell, inset, drop, depth) in zip(SIDE, [
                (0,-1,1,3), (1,2,4,2), (1,1,4,4), (0,7,2,6),
                (2,1,2,0), (2,3,3,3), (1,3,4,3), (0,4,9,4)]):
            start = first+shift
            r = p[start:start+32*count].reshape(count,32,3)
            u = np.linspace(0,1,count)
            tip = fade(u,.52,1)
            arch = fade(u,.10,.48)*(1-tip)
            comb(r,side*(swell*arch-inset*tip),-depth*tip-arch,
                 -drop*tip,1+.065*arch-.09*tip)
        for first,count in SIDE[2:]:
            frame(p[first+shift:first+shift+count*32])
        if side<0:
            inner=p[26868:28468]
            inner[:,0]-=5*fade(inner[:,2],1550,1486)*fade(inner[:,2],1400,1460)
        cheek=p[23220+shift:25268+shift]
        cheek[:,0]+=side*7*fade(cheek[:,2],1470,1390)
        long=p[20948+shift:23220+shift]
        long[:,0]+=side*3.4*fade(long[:,2],1410,1382)
        # Extend the round edge of the cheek lock into the space between
        # the narrow temple wisps without moving the long pointed tips.
        for first,count in SIDE[2:6]:
            r=p[first+shift:first+shift+count*32]
            u,v=project(r).T
            edge=fade(np.abs(u-475),158,205)
            r[:,0]+=side*np.interp(v,[335,375,409,428,442,456,470],
                                  [0,1.5,6.8,7.4,5.2,3,1.5])*edge
        u,v=project(cheek).T
        cheek[:,0]-=side*fade(v,366,420)*fade(v,461,424)*fade(abs(u-475),284,239)*4.0
        fine=p[19092+shift:20948+shift]
        fine[:,0]-=side*3.0*fade(fine[:,2],1470,1380)*(1-fade(fine[:,2],1350,1300))
        u,v=project(fine).T
        fine[:,0]+=side*fade(v,382,433)*fade(v,510,443)*3.3
    for start, sign in [(43828,-1),(44420,1)]:
        r = p[start:start+592].reshape(37,16,3)
        u = np.linspace(0,1,37)
        center=project(r.reshape(-1,3)).reshape(37,16,2).mean(axis=1)
        angle=np.deg2rad(163-171*(.62*u+.38*fade(u,0,1)))
        xy=np.column_stack((475+sign*(270.5+81*np.cos(angle)),96-81.5*np.sin(angle)))
        xy[:,0]+=sign*(6.5*fade(u,.54,.25)-3*fade(u,.24,.1))
        delta=(xy-center)*fade(u,0,.27)[:,None]
        scale=(1.6064+.001*r[:,:,1].mean(axis=1)-.00001*r[:,:,2].mean(axis=1))*.94/2.666
        comb(r,delta[:,0]*scale,0,-delta[:,1]*scale,1+.22*np.sin(np.pi*u)+.6*fade(u,.48,.31)+.27*fade(u,.8,1))


def project(p):
 x,y,z=p.T
 depth=1.606409+.001*y-.00001*z
 u=(2.665501*x+.469979*y-.004663*z+762.07195)/depth
 v=(.443537*y-2.670032*z+4632.49894)/depth
 return np.column_stack(((u-474)/.94+475,(v-516)/.94+381))

def frame(p):
    # The arc at each ear and the two layers meeting the part.
    x,y,z=p.T.copy()
    u,v=project(p).T
    outer = fade(abs(x),58,107)
    p[:,2]+=fade(z,1530,1615)*(4.4+3.1*fade(abs(x),8,40)*fade(abs(x),105,60))
    p[:,0]+=np.sign(x)*outer*np.interp(v,[60,160,255,345,410,455],[0,0,-1,2,6,3])


def add_flow(obj, uv):
    from copy import deepcopy
    uv_sets=[l for l in obj.elems if l.id==b'LayerElementUV']
    basis=uv_sets[-1]
    layers=[l for l in obj.elems if l.id==b'Layer']
    ids=np.concatenate(polys(obj))
    # Use bind normals to feather the edges of the paint on rolled locks.
    layer=child(obj,'LayerElementNormal')
    def attr(tag):return np.asarray(child(layer,tag).props[0])
    normals=attr('Normals').reshape(-1,3)[attr('NormalsIndex')]
    facing=np.zeros(len(uv))
    if len(normals)==len(uv):facing[:]=-normals[:,1]
    else:facing[ids]=-normals[:,1]
    weight=np.column_stack((fade(facing,-.11,.38),np.zeros_like(facing)))
    for channel in range(len(uv_sets),4):
        entry=deepcopy(basis)
        entry.props[0]=channel
        child(entry,'Name').props[0]=[b'',b'LockFlow',b'RosePaint',b'RoseEdge'][channel]
        write(entry,'UV',weight if channel==3 else uv if channel==2 else np.zeros((1,2)))
        write(entry,'UVIndex',ids if channel>=2 else np.zeros_like(ids))
        obj.elems.insert(obj.elems.index(basis)+1,entry)
        layer=deepcopy(layers[-1])
        layer.props[0]=channel
        layer.elems[:]=[k for k in layer.elems if k.id!=b'LayerElement' or child(k,'Type').props[0]==b'LayerElementUV']
        child(child(layer,'LayerElement'),'TypedIndex').props[0]=channel
        obj.elems.append(layer)
        basis=entry


def paint(name,p):
    # Each tuft has its own fixed coordinates in bind pose, including
    # the moving tails. Keep the back of the head on the original atlas.
    u,v=project(p).T
    ix=np.arange(len(p))
    if name.startswith(b'Tail_'):
        a=np.abs(u-475)+475
        u=616+np.clip(a-620,0,378)
        v=18+np.clip(v,0,715)
    else:
        if name==b'Tailoring':
            selected=(ix>=19092)&(ix<45012)
        else:
            selected=((ix>=49765)&(ix<63507))|(ix>=72456)
        if name==b"Tailoring": selected[ix>=43828]=False
        u=np.where(selected,np.clip(u-174,2,602),0)
        v=np.where(selected,np.clip(v+18,1,705),0)
    return np.column_stack((u/1024,1-v/1024))


def pony(p):
    x,y,z = p.T.copy()
    weight = fade(z,1070,1250)
    outer = fade(abs(x),115,178)
    # Pull the mass closer behind the cheek, preserving the tie and lower curl.
    inset=np.interp(z,[1050,1180,1260,1380,1500,1618],[0,18,30,29,24,12])
    p[:,0] -= np.sign(x)*inset*weight*outer
    p[:,1] += 6*weight*outer
    wisps=fade(abs(x),280,302)*fade(z,1100,1260)
    p[:,0] += np.sign(x)*(1.7*fade(z,1440,1520)*outer-5*wisps)
    p[:,2] -= 17*wisps
    p[:,2] -= fade(z,1450,1618)*(16.7+1.6*outer)
    # Keep the outer fine strands close to the arc in the portrait.
    u,v=project(p).T
    span=abs(u-475)
    shift=np.interp(v,[40,90,145,190,245,330,420,465,520,575,640,795],
                        [0,4,3,1,2,1,1,3,6,10,15,0])
    p[:,0]+=np.sign(x)*shift*fade(span,341,423)
    p[:,0]-=np.sign(x)*(2.1*fade(v,415,505)+8*fade(v,555,634))*fade(span,380,205)*fade(v,790,666)


def soften(name, base, edited):
    # Fair the displacements along each lock, leaving tip size and UV seams intact.
    if name==b'Twins_Body':
        groups=FRINGE
    elif name==b'Tailoring':
        groups=[(s+offset,32,count) for s,count in SIDE for offset in (0,13056)]
    else:
        return
    for first,size,count in groups:
        part=slice(first,first+size*count)
        delta=(edited[part]-base[part]).reshape(count,-1)
        sigma=1.25 if name==b'Twins_Body' else 2.25
        u=np.arange(count)
        kernel=np.exp(-.5*((u[:,None]-u[None,:])/sigma)**2)
        kernel/=kernel.sum(axis=1,keepdims=True)
        edited[part]=base[part]+(kernel@delta).reshape(-1,3)


def contour(v, knots):
    # Cubic guide through the hand-picked outline of the portrait.
    t, *values = np.asarray(knots, dtype=float).T
    i = np.clip(np.searchsorted(t, v)-1, 0, len(t)-2)
    h = t[i+1]-t[i]
    u = np.clip((v-t[i])/h, 0, 1)
    for y in values:
        d = np.gradient(y, t)
        yield (y[i]+u*u*(3-2*u)*(y[i+1]-y[i])
               + h*u*(1-u)*((1-u)*d[i]-u*d[i+1]))


def refine(name, p):
    # Reshape complete cross sections so the transition through the eyebrow
    # and the fine ends at the collar stay continuous in profile too.
    if name==b'Twins_Body':
        groups = [(*FRINGE[i],1) for i in (1,2,11)]
    elif name==b'Tailoring':
        groups = [(first+offset,32,count,sign) for first,count in (SIDE[0],SIDE[2],SIDE[3],SIDE[5])
                  for offset,sign in [(0,1),(13056,-1)]]
    else:
        return
    for first,size,count,sign in groups:
        r = p[first:first+size*count].reshape(count,size,3)
        scale = (1.606409 + .001*r[:,:,1] - .00001*r[:,:,2])*.94/2.665501
        v = project(r.reshape(-1,3))[:,1].reshape(count,size).mean(axis=1)
        if first==75404:
            r[:,:,1] += 4*fade(v,170,252)[:,None]
        if first in (23220,36276,26868,39924):
            r[:,:,0] -= sign*scale*fade(v,395,450)[:,None]*5.0
            continue
        if first in (20948,34004):
            r[:,:,2] += (v[-1]-467)*fade(v,404,472)[:,None]*scale
        if first in (19092,32148):
            r[:,:,2] -= (624-v[-1])*fade(v,525,620)[:,None]*scale
        uv = project(r.reshape(-1,3)).reshape(count,size,2)
        v = uv[:,:,1].mean(axis=1)
        u = 475+sign*(uv[:,:,0]-475)
        lo,hi = u.min(axis=1),u.max(axis=1)
        if first==53725:
            a,b = contour(v,[(130,352,418),(160,341,401),(184,331,384),
                            (205,324,369),(220,321,363),(240,319.7,357),
                            (255,320.5,354),(270,322,352),(282,324,352),
                            (295,328.6,351.5),(308,335,352.2),(319,342,354),
                            (329,349.5,357.4),(338,356.5,360.8),(345,364,364.45)])
            weight = fade(v,145,198)
        elif first==55489:
            a = lo
            b, = contour(v,[(200,343),(218,336),(238,328),(252,322),
                            (270,319),(282,315),(296,310),(315,305),
                            (335,302),(350,300)])
            weight = fade(v,170,213)*fade(v,365,342)
        elif first==75404:
            center, = contour(v,[(180,375),(211,357),(242,344),(268,340),
                                 (292,341),(310,345),(322,350),(334,356)])
            a,b = center-(hi-lo)*.36,center+(hi-lo)*.36
            weight = fade(v,160,210)
        elif first in (20948,34004):
            # The short rounded cheek lock overlaps the long lock behind it.
            a,b = contour(v,[(380,219,283),(400,225,293),(415,234,302),
                            (430,246,313),(440,259,319),(448,270,324),
                            (455,288,329),(461,307,333),(465,324,336),
                            (467,338,338.4)])
            weight = fade(v,376,435)
        else:
            a,b = contour(v,[(370,270,316),(405,266,324),(430,267,332),
                            (445,270,325),(460,275,326),(470,279,323),
                            (480,282,324),(500,288.5,328),(510,292.5,330),
                            (530,301,334.25),(550,311.5,339),(570,323.5,345.8),
                            (585,333.5,350.4),(600,346,357),(610,356,363),
                            (618,365,368),(624,372,372.3)])
            weight = fade(v,370,435)
        span = np.maximum(b-a,.2)/np.maximum(hi-lo,1e-6)
        target = a[:,None]+(u-lo[:,None])*span[:,None]
        r[:,:,0] += sign*scale*(target-u)*weight[:,None]


def sweep(r, dy):
    """Slide along the locked front camera rays, in millimetres."""
    p = r.reshape(-1,3)
    u,v = project(p).T
    u = (u-475)*.94+474
    v = (v-381)*.94+516
    dy = np.broadcast_to(dy, r.shape[:-1]).ravel()
    dz = (.443537-.001*v)*dy/(2.670032-.00001*v)
    p[:,0] += ((u*.001-.469979)*dy+(.004663-u*.00001)*dz)/2.665501
    p[:,1] += dy
    p[:,2] += dz


def fit_bangs(p):
    # Follow the dark lock separations on RosePaint (1024px atlas).
    # The projected outer outline, thin ends and brow opening stay anchored.
    for i in (0,1,3,5,7,9):
        start,size,n=FRINGE[i]
        r=p[start:start+size*n].reshape(n,size,3)
        u,v=project(r.reshape(-1,3)).T.reshape(2,n,size)
        u-=174
        v+=18
        row=v.mean(axis=1)
        left,right=contour(row,[(36,268,326),(62,249,340),(90,236,354),
              (120,226,362),(150,218,369),(180,212,375),(193,210,378),
              (207,205,383),(230,193,396)])
        lo,hi=u.min(axis=1),u.max(axis=1)
        a,b=lo.copy(),hi.copy()
        w=fade(row,43,87)*fade(row,220,184)
        if i==0:
            a,b=contour(row,[(54,249,339),(95,229,358),(126,221,367),
                (145,221,368),(158,224,367),(180,232,362),(199,236,358),
                (225,240,357)])
            w=fade(row,43,87)*fade(row,230,203)
        elif i==1:
            b=left+1
        elif i==3:
            a=right-1
        elif i in (5,7):
            # Bring the two small under-lock roots up inside the overlap.
            if i==5:
                a=left-4
            else:
                b=right+4
            w=fade(row,136,158)*fade(row,203,178)
            sweep(r,(-1.5*fade(row,143,165)*fade(row,212,177))[:,None])
        elif i==9:
            b,=contour(row,[(90,322),(120,334),(160,337),(195,338),
                            (241,337),(280,335)])
            w=fade(row,90,150)*fade(row,314,242)
            # Roll the inner edge under the main fringe, below the
            # continuous highlight. Only the tapered end lifts clear.
            roll=fade(u,264,339)*fade(row,61,110)[:,None]*fade(row,323,205)[:,None]
            sweep(r,roll*11-2*fade(row,68,112)[:,None]*fade(row,212,142)[:,None])
        fraction=(u-lo[:,None])/np.maximum(hi-lo,.01)[:,None]
        du=(a-lo)[:,None]*(1-fraction)+(b-hi)[:,None]*fraction
        scale=(1.606409+.001*r[:,:,1]-.00001*r[:,:,2])*.94/2.665501
        r[:,:,0]+=scale*du*w[:,None]


def round_crown(p):
    # Close the gap between the outer arc of the bangs and the crown.
    # All strips share the same continuous falloff through the hairline.
    x,y,z=p.T
    dy,=contour(z,[(1500,0),(1518,1.5),(1540,6.5),(1575,13),
                   (1605,19),(1622,19),(1641,16)])
    # Leave room for the inner cap above the forehead.
    clearance=fade(abs(x),24,84)
    sweep(p,dy*fade(y,24,-53)*clearance)


def profile(name, p):
    # Measured side-view centre lines from crown to tips. Keep each
    # cross section closed and preserve the front paint coordinates.
    if name==b'Tailoring':
        lines = [
            ([-18,-5,0,1,0,-6,-17,-32,-49],1.37),
            ([-20,-6,1,0,-1,-4,-10,-14,-26],1.04),
            ([-35,-48,-47,-30,-8,3,1,-15,-40],1.25),
            ([-27,-29,-16,4,21,33,32,15,-10],1.36),
            ([-34,-24,-10,5,18,29,35,35,25],1.15),
            ([-63,-83,-86,-77,-53,-33,-25,-31,-47],1.22),
            ([-16,0,12,23,33,40,44,41,29],1.08),
            ([-21,-5,11,25,37,44,45,37,18],1.08)]
        for offset in (0,13056):
            for (first,n),(guide,width) in zip(SIDE,lines):
                start=first+offset
                r=p[start:start+32*n].reshape(n,32,3)
                t=np.linspace(0,1,n)
                y,=contour(t,list(zip(np.linspace(0,1,len(guide)),guide)))
                center=r[:,:,1].mean(axis=1,keepdims=True)
                dy=y[:,None]-center+(width-1)*(r[:,:,1]-center)
                # Blend across entire rings so the roots keep a rounded arc.
                root=fade(r[:,:,2].mean(axis=1),1625,1530)[:,None]
                sweep(r,(1-root)*24+root*dy if first>=20948 else dy)
        round_crown(p[19092:43828])
        for offset in (0,13056):
            start=43828 if not offset else 44420
            r=p[start:start+592].reshape(37,16,3)
            t=np.linspace(0,1,37)
            y,=contour(t,[(0,66),(.18,58),(.34,67),(.5,91),
                          (.68,117),(.84,133),(1,139)])
            sweep(r,y[:,None]-r[:,:,1].mean(axis=1,keepdims=True))
    elif name==b'Twins_Body':
        # Tuck the remnants of the old sideburns inside the new locks.
        # The right lock also has a strip in the post-trim head patch.
        for r in (p[43:10580],p[43467:43617]):
            x,y,z=r.T.copy()
            w=fade(abs(x),61,78)*fade(y,9,-17)*fade(z,1460,1385)*fade(z,1328,1337)
            sweep(r,(-13-y)*w)
        for i,(first,size,n) in enumerate(FRINGE):
            r=p[first:first+n*size].reshape(n,size,3)
            t=np.linspace(0,1,n)
            z=r[:,:,2].mean(axis=1)
            # Shape the depth of complete cross sections. The narrow locks
            # at the brow must clear the unmodified forehead on both sides.
            center=r[:,:,1].mean(axis=1,keepdims=True)
            if i in (2,4):
                y,width=contour(t,[(0,-69,1),(.2,-97,1),(.38,-98,1.08),
                    (.54,-86,1.20),(.68,-72,1.33),(.81,-58,1.56),
                    (.91,-53,1.36),(1,-61,1)])
                dy=y[:,None]-center+(width[:,None]-1)*(r[:,:,1]-center)
                sweep(r,dy*fade(z,1625,1580)[:,None])
            elif i in (1,3,11,12):
                dy,=contour(z,[(1440,1),(1460,0),(1485,-1.5),(1520,-1.5),
                               (1550,1),(1590,6),(1638,9)])
                sweep(r,dy[:,None])
            else:
                dy,=contour(z,[(1435,2),(1450,2),(1470,2),(1500,1),
                               (1530,2),(1570,4),(1605,7),(1638,10)])
                if i==9:
                    dy+=fade(z,1590,1510)*3.2+fade(z,1470,1435)*6
                fullness=fade(z,1570,1490)*fade(z,1440,1464)
                sweep(r,dy[:,None]+fullness[:,None]*(r[:,:,1]-center)*(.12 if i==9 else .58))
            round_crown(r.reshape(-1,3))
        fit_bangs(p)
        # The final painted locks end just above the lashes, with the
        # fine companion strand nested inside each tip.
        for i in (1,3,11,12):
            first,size,n=FRINGE[i]
            r=p[first:first+n*size].reshape(n,size,3)
            v=project(r.reshape(-1,3))[:,1].reshape(n,size).mean(axis=1)+18
            tip=350 if i in (1,3) else 343
            r[:,:,2]+=((v[-1]-tip)*fade(v,288,v[-1]))[:,None]*(1.606409+.001*r[:,:,1]-.00001*r[:,:,2])*.94/2.6655
            if i==12:
                r[:,:,0]-=fade(v,260,350)[:,None]*3.65
            if i in (3,12):
                sweep(r,(-2.1*fade(v,274,326))[:,None])
    elif name.startswith(b'Tail_'):
        x,y,z=p.T.copy()
        dy,=contour(z,[(1030,0),(1170,0),(1260,46),(1340,21),(1420,7),
                       (1480,23),(1540,30),(1600,8)])
        dy+=fade(y,146,30)*fade(z,1340,1490)*fade(z,1595,1540)*7
        sweep(p,dy*fade(z,1080,1250)*fade(abs(x),132,191))
        # Ease the tail into a longer oval and carry the taper down to
        # the shoulder. The attachment remains under the original band.
        x,y,z=p.T.copy()
        front,back=contour(z,[(1080,0,0),(1190,16,2),(1265,16,-2),
                       (1340,7,-9),(1390,6,-3),(1450,4,-4),(1490,13,-8),
                       (1540,12,-4),(1570,7,6),(1605,3,9)])
        w=fade(y,35,184)
        sweep(p,(front*(1-w)+back*w)*fade(abs(x),138,196))


def drape(r, guide, weight):
    # Specify the centre and full thickness of the lock along its arc.
    # Slide along camera rays to keep the front artwork registered.
    y=r[:,:,1]
    z=r[:,:,2].mean(axis=1)
    center, depth=contour(z,guide)
    # Retain the tiny, capped ends instead of opening out the last ring.
    width=np.ptp(y,axis=1)
    depth=np.minimum(depth,(1+.65*fade(width,.3,1.7))*width)
    local=(y-y.mean(axis=1,keepdims=True))/np.maximum(np.ptp(y,axis=1)[:,None],.01)
    sweep(r,(center[:,None]+local*depth[:,None]-y)*weight[:,None])


def comb_layers(name,p):
    if name==b'Twins_Body':
        for i,(start,size,n) in enumerate(FRINGE):
            r=p[start:start+size*n].reshape(n,size,3)
            z=r[:,:,2].mean(axis=1)
            # The portrait has one swept accent, crossing toward viewer right.
            # Tuck the short under-strand into it rather than mirroring the curl.
            if i==9:
                w=fade(z,1505,1438)
                r[:,:,0]+=w[:,None]*2.1
                sweep(r,(-w*5.2)[:,None])
            elif i==8:
                w=fade(z,1463,1439)
                r[:,:,0]+=w[:,None]*2
                r[:,:,2]+=w[:,None]*4
                sweep(r,(w*1.5)[:,None])
            elif i in (1,3):
                drape(r,[(1455,-109,0),(1470,-113,5),(1490,-119,12),
                        (1510,-121,18),(1540,-120,23),(1565,-114,24),
                        (1590,-102,25),(1610,-89,22)],fade(z,1610,1565)*fade(z,1460,1478))
                # Let the back edge extend behind the highlight and meet its neighbour.
                w=fade(z,1575,1545)*fade(z,1481,1520)
                x=r[:,:,0]
                x+=(x-x.mean(axis=1,keepdims=True))*(w*.45)[:,None]
            elif i in (5,7):
                drape(r,[(1444,-112,0),(1465,-120,3),(1490,-128,7),
                        (1510,-131,10),(1530,-130,12),(1550,-126,10),
                        (1568,-118,0)],fade(z,1565,1544)*fade(z,1455,1477))
                w=fade(z,1565,1534)*fade(z,1487,1517)
                x=r[:,:,0]
                x+=(x-x.mean(axis=1,keepdims=True))*(w*.39)[:,None]
            elif i in (2,4):
                drape(r,[(1428,-66,.16),(1448,-78,11),(1470,-91,20),
                        (1500,-100,24),(1530,-108,28),(1565,-105,30),
                        (1590,-92,30),(1617,-73,10)],fade(z,1617,1585))
                x=r[:,:,0]
                x-=np.sign(x)*(fade(z,1467,1427)*1.5+fade(z,1570,1530)*fade(z,1484,1520)*4.5)[:,None]
    elif name==b'Tailoring':
        for shift,sign in [(0,-1),(13056,1)]:
            for i,(first,n) in enumerate(SIDE):
                a=first+shift
                r=p[a:a+n*32].reshape(n,32,3)
                t=np.linspace(0,1,n)
                z=r[:,:,2].mean(axis=1)
                if i==5:
                    drape(r,[(1390,-66,.10),(1400,-56,9),(1420,-51,21),
                         (1450,-56,30),(1490,-68,39),(1525,-83,43),
                         (1560,-85,42),(1590,-79,35),(1620,-63,9)],fade(z,1620,1590))
                if i==2:
                    drape(r,[(1381,-41,.14),(1390,-25,19),(1405,-14,37),
                         (1430,-14,50),(1470,-26,55),(1515,-39,58),
                         (1550,-48,57),(1585,-60,48),(1620,-54,30)],fade(z,1620,1597))
                    # Ease the cheek section down into a tip above the long side lock.
                    w=fade(t,.59,.90)
                    dx,h,half=contour(t,[(.59,122,1440,18),(.70,117,1415,17),
                         (.78,110,1404,13),(.88,98,1396,7),(1,80,1386,.08)])
                    x=r[:,:,0]
                    f=(x-x.mean(axis=1,keepdims=True))/np.maximum(np.ptp(x,axis=1)[:,None],.01)
                    x+=(sign*dx[:,None]+f*2*half[:,None]-x)*w[:,None]
                    r[:,:,2]+=((h-z)*w)[:,None]
                elif i in (3,6,7):
                    # Stagger the outer tips, keeping the longest strand inside the silhouette.
                    w=fade(t,.54,1)
                    r[:,:,2]+=w[:,None]*{3:7,6:3,7:8}[i]
                    r[:,:,0]-=sign*w[:,None]*{3:6,6:3,7:8}[i]
                    sweep(r,(-w*{3:16,6:14,7:14}[i])[:,None])
                elif i==0:
                    # Follow the temple sweep down the side of the neck.
                    sweep(r,(-4*fade(z,1490,1415)*fade(z,1300,1385))[:,None])
                elif i==1:
                    sweep(r,(-fade(t,.2,.95)*8)[:,None])


def bake(obj, original, moved, shading=None):
    changed = np.any(moved != original, axis=1)
    assert changed.any() and np.isfinite(moved).all() and original[changed,2].min() > 1069
    data = np.array(child(obj,'Vertices').props[0]).reshape(-1,3)
    data[changed] = moved[changed]*.001
    write(obj,'Vertices',data)
    layer = child(obj,'LayerElementNormal')
    by_point = child(layer,'MappingInformationType').props[0] == b'ByVertice'
    indices = np.arange(len(moved)) if by_point else np.concatenate(polys(obj))
    refresh=changed.copy()
    if obj.props[1].startswith(b'Twins_Body'):
        # Retain authored portrait normals for the front lighting.
        refresh[:10580]=False
    smooth_loops(obj,moved if shading is None else shading,indices,refresh[indices])
    print(obj.props[1],int(changed.sum()),'points, max mm',
          round(float(np.linalg.norm(moved-original,axis=1).max()),2))


def sculpt(source, output):
    output.mkdir(exist_ok=True,parents=True)
    assert source.resolve() != output.resolve()
    guide = {}
    for filename, prefix in [('Horora_Twins.fbx','31171c83527b1226'),
                             ('Forest.fbx','7094e7ed58387716'),('Rain.fbx','1154a5de8d1cfc43')]:
        path = source/filename
        if not hashlib.sha256(path.read_bytes()).hexdigest().startswith(prefix):
            raise ValueError(f'Expected original mesh layout for {path}')
        root, version = parse_fbx.parse(str(path))
        meshes = {e.props[1].split(b'.')[0]:e for e in child(root,'Objects').elems
                  if e.id == b'Geometry' and e.props[2] == b'Mesh'}
        if filename == 'Horora_Twins.fbx':
            for name, shape in [(b'Twins_Body',fringe),(b'Tailoring',temple),
                                (b'Tail_L',pony),(b'Tail_R',pony)]:
                mesh = meshes[name]
                before = coords(mesh)
                after = before.copy()
                shape(after)
                soften(name,before,after)
                refine(name,after)
                if name==b'Twins_Body':
                    layer=[e for e in mesh.elems if e.id==b'LayerElementUV'][1]
                    atlas=np.array(child(layer,'UV').props[0]).reshape(-1,2)[np.array(child(layer,'UVIndex').props[0])]
                    keep=np.unique(np.concatenate(polys(mesh))[(atlas[:,0]>=.75)&(atlas[:,1]>.5)])
                    fixed=np.setdiff1d(np.arange(10580),keep)
                    after[fixed]=before[fixed]
                # The tail bend follows the whole length. Keep the local strand
                # normals so the painted highlight stays put in front view.
                shading=after.copy() if name.startswith(b'Tail_') else None
                profile(name,after)
                comb_layers(name,after)
                bake(mesh,before,after,shading)
                flow=paint(name,after)
                add_flow(mesh,flow)
                guide[name] = (before,after,flow)
        else:
            for name, ranges in [(b'Twins_Body',[(43467,43617,27646),(49765,59621,28126),(59623,63507,28128),
                                                  (72456,76908,36745)]),
                                 (b'Tailoring',[(19092,45012,14244)])]:
                mesh = meshes[name]
                before = coords(mesh)
                after = before.copy()
                base, edited, uv = guide[name]
                flow=np.zeros((len(before),2))
                if name==b'Twins_Body':
                    cap=np.flatnonzero(np.any(edited[:10580]!=base[:10580],axis=1))
                    assert np.max(abs(before[cap-43]-base[cap]))<.001
                    after[cap-43]+=edited[cap]-base[cap]
                for a,b,offset in ranges:
                    dest = slice(a-offset,b-offset)
                    assert np.max(abs(before[dest]-base[a:b])) < .001
                    after[dest] += edited[a:b]-base[a:b]
                    if a!=43467:
                        flow[dest]=uv[a:b]
                bake(mesh,before,after)
                add_flow(mesh,flow)
        encode_bin.write(str(output/filename),serialize(root),version)


if __name__ == '__main__':
    sculpt(*map(Path,sys.argv[sys.argv.index('--')+1:]))
