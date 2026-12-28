"""Blender 5.x -b --factory-startup -P Tools/polish_surgeon.py
Read the original Tripo rest mesh and write a separate, rig-compatible tailoring pass.
Run the UpperWardRig source bake with UPPER_WARD_SOURCE set to the same directory.
"""
from pathlib import Path
from math import pi, sin, cos
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
import surgeon_hands
import json
import os
import bpy
import bmesh
import numpy as np
from mathutils import Vector

root = Path(__file__).resolve().parents[1]
src = Path(os.getenv("UPPER_WARD_SOURCE",root/"ArtSource/Tripo/UpperWard"))
bpy.ops.wm.read_factory_settings(use_empty=True)
raw = (src/"Surgeon.skin").read_bytes()
nv, ni, nj = np.frombuffer(raw,"<i4",3)
v = np.frombuffer(raw,"<f4",nv*3,12).reshape(-1,3)*1000
normal = np.frombuffer(raw,"<f4",nv*3,12+12*nv).reshape(-1,3)
uv = np.frombuffer(raw,"<f4",nv*2,12+24*nv).reshape(-1,2)
tri = np.frombuffer(raw,"<i4",ni,12+32*nv).reshape(-1,3)
bones = np.frombuffer(raw,"<i4",nv*4,12+32*nv+4*ni).reshape(-1,4)
weights = np.frombuffer(raw,"<f4",nv*4,12+48*nv+4*ni).reshape(-1,4)
bone_names = [b['name'] for b in json.loads((src/'Surgeon.json').read_text())['bones']]
out = []
faces = []
materials = {}
def material(name, rgb):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb,1)
    materials[name] = mat

material('Scan',(.19,.27,.22))
material('Hide',(.12,.051,.028))
material('Steel',(.38,.37,.31))
material('Welt',(.32,.23,.16))
material('Gauze',(.4,.34,.30))
material('Binding',(.27,.22,.17))
material('Oxide',(.07,.05,.04))
material('Lining',(.022,.008,.007))
for name,color in surgeon_hands.finishes.items():
    material(name,color)
m = materials['Scan']
m.use_nodes = True
node = m.node_tree.nodes.new("ShaderNodeTexImage")
node.image = bpy.data.images.load(str(src/'Surgeon.png'))
m.node_tree.links.new(node.outputs[0],m.node_tree.nodes.get("Principled BSDF").inputs['Base Color'])

def display(name, pts, polys, tex, influences, mat):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x*.001,z*.001,y*.001) for x,y,z in pts],[],[tuple(reversed(f)) for f in polys])
    mesh.update()
    mesh.materials.append(materials[mat])
    layer = mesh.uv_layers.new()
    for loop in mesh.loops:
        layer.data[loop.index].uv = tex[loop.vertex_index]
    mesh.polygons.foreach_set("use_smooth",np.ones(len(mesh.polygons),bool))
    obj = bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    groups = [obj.vertex_groups.new(name=n) for n in bone_names]
    for i, pairs in enumerate(influences):
        for b,w in pairs:
            if w>0: groups[int(b)].add([i],float(w),'REPLACE')
    return obj

def export(name, pts, polys, tex, influences, mat, normals=None):
    obj = display(name,pts,polys,tex,influences,mat)
    mesh = obj.data
    mesh.calc_loop_triangles()
    start = len(out)
    for t in mesh.loop_triangles:
        faces.append(tuple(start+i for i in reversed(t.vertices)))
    for i,p in enumerate(pts):
        n = mesh.vertices[i].normal.xzy if normals is None else normals[i]
        pairs = sorted(influences[i],key=lambda e:-e[1])[:4]
        total = sum(w for b,w in pairs)
        assert total>0
        pairs += [(0,0)]*(4-len(pairs))
        out.append((tuple(p),tuple(n),tex[i],[b for b,w in pairs],[w/total for b,w in pairs]))

# In millimetres, traced down the two strap centres from the scanned garment.
tracks = [
 [(1880,104,361),(1910,98,365),(1954,84,378),(2000,70,381),(2040,57,383),
  (2070,48,380),(2105,38,374),(2150,26,375),(2190,12,370),(2220,-2,364),
  (2255,-26,365),(2283,-48,358),(2305,-75,346),(2321,-98,328),(2330,-112,306)],
 [(1836,-235,319),(1910,-242,334),(1960,-242,338),(2010,-243,341),(2050,-247,342),
  (2096,-264,349),(2135,-265,346),(2180,-274,349),(2215,-276,346),
  (2250,-270,344),(2280,-251,338),(2309,-228,309)]
]

def smooth(t):
    t = max(0,min(1,t))
    return t*t*(3-2*t)

def curve(points, t):
    # cubic Hermite interpolation on nonuniformly spaced samples
    i = next((i for i in range(len(points)-1) if t<=points[i+1][0]),len(points)-2)
    a,b,c,d = [points[j] for j in (max(0,i-1),i,i+1,min(len(points)-1,i+2))]
    length = c[0]-b[0]
    f = (t-b[0])/length
    return tuple((1-f)**2*((1+2*f)*b[k]+f*length*(c[k]-a[k])/(c[0]-a[0]))+
                 f*f*((3-2*f)*c[k]+(f-1)*length*(d[k]-b[k])/(d[0]-b[0])) for k in (1,2))

def strap_weight(s,y):
    # Preserve the mix at the original chest, neck and head attachment points.
    levels = [[(1880,0,0),(1950,.04,0),(2020,.23,0),(2090,.31,.01),
               (2160,.55,.012),(2220,.44,.018),(2307,.46,.05)],
              [(1859,0,0),(2020,.01,0),(2100,.04,.01),(2160,.16,.08),
               (2210,.17,.19),(2250,.06,.44),(2295,.05,.49)]]
    h,n = curve(levels[s],y)
    h,n = max(h,0),max(n,0)
    return [(1,1-h-n),(2,n),(3,h)]

# Subdivide only the visible torn cloth, collar, bib and shoulders. Linear midpoint
# interpolation preserves the two copies of each UV seam and interpolates bone weights.
bm = bmesh.new()
u_layer = bm.verts.layers.float_vector.new('uv')
n_layer = bm.verts.layers.float_vector.new('direction')
deform = bm.verts.layers.deform.new()
verts = []
for i,p in enumerate(v):
    vert = bm.verts.new(p)
    verts.append(vert)
    vert[u_layer] = (*uv[i],0)
    vert[n_layer] = normal[i]
    for b,w in zip(bones[i],weights[i]):
        if w>0: vert[deform][int(b)] = float(w)
# Retire only the fused hands, tapering the remaining glove sleeves under the cuffs.
joints = [Vector(tuple(b['position'].values()))*1000 for b in json.loads((src/'Surgeon.json').read_text())['bones']]
trim = set()
for tip in (12,15,18,21):
    wrist = joints[tip]
    axis = (wrist-joints[tip-1]).normalized()
    for i in np.flatnonzero((bones[:,0]==tip)|(bones[:,0]==tip-1)):
        p = verts[i].co
        distance = (p-wrist).dot(axis)
        if distance>-39: trim.add(i)
        elif distance>-115:
            w = smooth((distance+115)/64)
            verts[i].co = p.lerp(wrist+axis*distance,w*.61)
            verts[i][deform].clear()
            verts[i][deform][tip-1] = 1.0
for a,b,c in tri:
    if a not in trim and b not in trim and c not in trim:
        bm.faces.new((verts[a],verts[b],verts[c]))
for vert in verts:
    if not vert.link_faces: bm.verts.remove(vert)
def refine(edge):
    x,y,z = (edge.verts[0].co + edge.verts[1].co)*.5
    mask = -320<x<-25 and 1850<y<2140 and 465<z<700
    coat = -440<x<330 and 1810<y<2330 and 225<z<450
    return (mask and edge.calc_length()>7) or (coat and edge.calc_length()>21)
bmesh.ops.subdivide_edges(bm,edges=[e for e in bm.edges if refine(e)],cuts=1,use_grid_fill=True)
# Split stretched quads along a non-collinear diagonal at the subdivision boundary.
bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='EAR_CLIP')
for face in list(bm.faces):
    if face.is_valid and face.calc_area()<.002:
        longest = max(face.edges,key=lambda e:e.calc_length())
        if len(longest.link_faces)==2:
            bmesh.utils.edge_rotate(longest,True)
bm.verts.index_update()
pts, tex, ns, inf = [],[],[],[]
for vert in bm.verts:
    x,y,z = vert.co
    pairs = list(vert[deform].items())
    if 1825<y<2340 and 280<z<429:
        s = int(x<-124)
        track = tracks[s]
        if track[0][0]-8<y<track[-1][0]+3:
            xx,zz = curve(track,y)
            fade = smooth((y-track[0][0]+8)/22)*smooth((track[-1][0]+3-y)/23)
            fit = smooth((35-abs(x-xx))/13)*smooth((z-zz+40)/18)*smooth((zz+41-z)/17)*fade
            if fit>0:
                # Seat the melted fittings inside the new rolled leather edge.
                x += (xx-x)*.32*fit
                z -= max(0,z-zz+5)*fit
                if fit>.62: pairs = strap_weight(s,y)
    if -190<x<-52 and 1850<y<2055 and z>475:
        # Blunt and curl the two tips independently; keep the original split.
        f = smooth((2014-y)/142)
        side = 1 if x>-106-.26*(y-1910) else -1
        z += f*(7*sin((y-1870)*.045)+side*11)
        x += f*(3.5*sin((y-1860)*.08)+side*3)
        y += f*(9+side*3)
    pts.append((round(x,3),round(y,3),round(z,3)))
    tex.append(tuple(vert[u_layer])[:2])
    ns.append(tuple(vert[n_layer].normalized()))
    inf.append(pairs)
export('Surgeon | fitted scan',pts,[[a.index for a in f.verts] for f in bm.faces],tex,inf,'Scan',ns)
bm.free()
print("Scan",len(out),len(faces))

# Sweep closed bevel profiles on the traced paths. UV.x stores the material region
# and width coordinate, UV.y the distance along the binding in metres.
def loft(name,mat,rings,loop=False):
    pts,tex,inf,polys = [],[],[],[]
    size = len(rings[0])
    for i,ring in enumerate(rings):
        for k,(p,u,t,w) in enumerate(ring):
            pts.append(p)
            tex.append((1.5+list(materials).index(mat)+.4*u,t*.001))
            inf.append(w)
            if i or loop:
                a = ((i-1)%len(rings))*size
                b = i*size
                l = (k+1)%size
                polys.append((a+k,b+k,b+l,a+l))
    if not loop:
        polys += [tuple(range(size)),tuple(range(len(pts)-size,len(pts)))]
    mesh = bmesh.new()
    vs = [mesh.verts.new(p) for p in pts]
    for poly in polys: mesh.faces.new([vs[i] for i in poly])
    bmesh.ops.recalc_face_normals(mesh,faces=list(mesh.faces))
    mesh.verts.index_update()
    export(name,pts,[[a.index for a in f.verts] for f in mesh.faces],tex,inf,mat)
    mesh.free()

def ellipse(width,height,count=8):
    return [(width*cos(2*pi*i/count),height*sin(2*pi*i/count)) for i in range(count)]

def tube(name,material,path,radius,cyclic=False,sides=8):
    rings = []
    for i,(pt,wt) in enumerate(path):
        t = (Vector(path[(i+1)%len(path) if cyclic else min(i+1,len(path)-1)][0])-
             Vector(path[i-1 if i or cyclic else 0][0])).normalized()
        a = t.cross(Vector((0,0,1))).normalized()
        b = t.cross(a)
        r = radius if not callable(radius) else radius(i)
        rings.append([(Vector(pt)+a*dx+b*dy,dx/r,i*4,wt) for dx,dy in ellipse(r,r,sides)])
    loft(name,material,rings,cyclic)

# Rolled edge and real thickness at the free end of each leather strap.
profile = [(-1,-4),(-.98,1),(-.94,2.7),(-.87,3.4),(-.78,3.3),(-.70,2.7),
           (0,3.7),(.70,2.7),(.78,3.3),(.87,3.4),(.94,2.7),(.98,1),(1,-4),
           (.94,-8),(.84,-9),(-.84,-9),(-.94,-8)]
for s,track in enumerate(tracks):
    start,end = track[0][0],track[-1][0]
    side = ('R','L')[s]
    def on_strap(y,offset,depth):
        x,z = curve(track,y)
        return (x+offset,y,z+depth+(.09 if s else -.08)*offset),strap_weight(s,y)
    rings = []
    for y in [start-3,start-2,start,*np.arange(start+4,end-8,6),end-7,end]:
        size = 19+1.5*smooth((y-start)/16)+5*smooth((y-end+86)/49)
        fold = 1.3*sin(y*.094)+.55*sin(y*.194)
        ring = []
        for u,d in profile:
            yy = y+4.5*u*u*(1-smooth((y-start)/13))
            point,wt = on_strap(yy,u*size,2.1+d+fold-5*smooth((y-end+19)/19))
            ring.append((point,u,y-start,wt))
        rings.append(ring)
    loft('Apron / '+side+' rolled leather','Hide',rings)
    for center in ([2062,2150] if not s else [2096]):
        label = side+' adjuster '+str(center)
        slope = -.16 if s else .29
        border = []
        for corner,(cx,cy) in enumerate([(18,8),(-18,8),(-18,-8),(18,-8)]):
            for angle in np.linspace(corner*pi/2,(corner+1)*pi/2,6):
                u = cx+5*cos(angle)
                dy = cy+5*sin(angle)
                border.append(on_strap(center+dy+slope*u,u,10.7-.002*u*u))
        # Cover the straight spans with intermediate samples to follow the strap curvature.
        dense = []
        for i,(p,w) in enumerate(border):
            dense.append((p,w))
            if i%6==5:
                other = border[(i+1)%len(border)][0]
                for f in (.25,.5,.75):
                    y = p[1]+f*(other[1]-p[1])
                    u = p[0]+f*(other[0]-p[0])-curve(track,y)[0]
                    dense.append(on_strap(y,u,10.7-.002*u*u))
        border = dense
        tube(label+' / rim','Steel',border,3.05,True,10)
        tube(label+' / roller','Steel',[on_strap(center+slope*u,u,10.5) for u in (-22,-19,0,19,22)],3.15)
        for j in (-1,1):
            tube(label+' / hinge','Oxide',[on_strap(center+slope*u*j,u*j,10.5) for u in (15.2,18.6)],3.8)
    for y in (start+18,start+43):
        fold = 1.3*sin(y*.094)+.55*sin(y*.194)
        for mat,rad,base in [('Oxide',6.4,5.8+fold),('Steel',5.2,7.1+fold)]:
            rings = []
            for r,d in [(rad,-1.5),(rad,.3),(.84*rad,1.3),(.44*rad,2.1)]:
                ring = []
                for xx,yy in ellipse(r,r,14):
                    p,w = on_strap(y+yy,xx,base+d)
                    ring.append((p,r/rad,yy,w))
                rings.append(ring)
            loft(side+' stud '+str(y),mat,rings)

# Bias binding across the top of the bib, seated into the apron at the shoulders.
bib = [(-246,1928,326),(-210,1922,351),(-171,1915,385),(-126,1906,401),
       (-104,1905,406),(-82,1911,406),(-62,1926,407),(-30,1942,392),(19,1953,385),
       (56,1962,385),(85,1962,374)]
rings = []
for x in np.linspace(-231,86,64):
    y,z = curve(bib,x)
    dist = ((v[:,0]-x)**2+(v[:,1]-y+6)**2+(v[:,2]-z)**2)
    near = np.argpartition(dist,5)[:5]
    blend = np.average((weights[near]*(bones[near]==3)).sum(1),weights=1/(dist[near]+50))
    z -= 16*smooth((-201-x)/30)+18*smooth((x-50)/36)
    blend = blend*smooth((86-x)/40)*smooth((x+231)/32)
    wt = [(1,1-blend),(3,blend)]
    rings.append([((x,y-5+dy,z+d),dy/6,x,wt) for dy,d in ellipse(6,5)])
loft('Bib / rolled hem','Binding',rings)

# Folded lips of the torn gauze. Individual fibres break the long straight silhouette.
edges = [[(1890,-89,531),(1920,-94,532),(1950,-97,536),(1980,-104,548),
          (2010,-111,566),(2030,-122,590),(2060,-143,622),(2090,-164,649),(2111,-189,668)],
         [(1894,-122,520),(1920,-125,528),(1950,-134,538),(1980,-146,554),
          (2010,-162,580),(2030,-173,596),(2060,-187,625),(2090,-196,652),(2111,-195,671)]]
for s,edge in enumerate(edges):
    def lip(y):
        x,z = curve(edge,y)
        f = smooth((2014-y)/142)
        sign = 1-2*s
        return Vector((x+f*(3.5*sin((y-1860)*.08)+sign*3),
                       y+f*(9+sign*3),z+f*(7*sin((y-1870)*.045)+sign*11)))
    rings = []
    for y in np.linspace(edge[0][0],2111,61):
        pos = lip(y)
        width = 1.2+3.1*sin((y-edge[0][0])/(2111-edge[0][0])*pi)
        rings.append([(pos+Vector((u,0,d+.72*sin(y*.41))),u/width,y,[(3,1)])
                      for u,d in ellipse(width,2.2)])
    loft('Mask / torn bias '+str(s),'Gauze',rings)
    for j in range(5):
        y = 1940+30*j+14*sin(2*j+s)+7*s
        thread = [(lip(y)+Vector(((2*s-1)*(4+j%3)*sin(t*pi*.68),
                                    -(6+j%3*3)*t,1+2*sin(t*5+j))),[(3,1)]) for t in np.linspace(0,1,7)]
        tube('Mask / loose thread','Gauze',thread,lambda i:.53-.071*i,sides=5)

# Dark, pleated inner gauze recedes behind the torn edge instead of showing
# the back of the scan through the rectangular hole in the mouth.
rings = []
for height in np.linspace(1938,2115,38):
    row = []
    for k in range(24):
        f = (1-cos(pi*k/12))*.5
        y = height+smooth((2003-height)/65)*(15*sin(pi*f)+2.2*sin(17*f)+2.6*sin(31*f))
        a,az = curve(edges[0],y)
        b,bz = curve(edges[1],y)
        z = az+(bz-az)*f-3.8-4*sin(f*pi)+1.25*sin(y*.31+f*3)
        z += 4.2*sin(f*pi)*smooth((y-1980)/52)
        z -= 5*(k>12)+12*smooth((1978-height)/40)
        row.append(((a+(b-a)*f,y,z),2*f-1,height,[(3,1)]))
    rings.append(row)
loft('Mask / shadow lining','Lining',rings)

# Retain an editable Blender master. Export in the same compact format as ImportSkin.
surgeon_hands.build(joints,loft,export)
with (src/'SurgeonTailored.skin').open('wb') as f:
    np.array([len(out),len(faces)*3,nj],'<i4').tofile(f)
    for i,dtype in [(0,'<f4'),(1,'<f4'),(2,'<f4'),(None,'<i4'),(3,'<i4'),(4,'<f4')]:
        data = np.array(faces if i is None else [o[i] for o in out],dtype)
        assert np.isfinite(data).all()
        if i==0: data *= .001
        data.tofile(f)
print("Tailored",len(out),len(faces))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(src/'SurgeonTailored.blend'),compress=True)
