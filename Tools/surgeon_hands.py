"""Blender sculpt and tool profiles for the four existing surgeon wrist bones."""
from math import sin, cos, pi
import bmesh
import bpy
from mathutils import Vector as V

finishes = {
    'Surgical rubber':(.018,.016,.019), 'Rolled cuff':(.025,.021,.023),
    'Steel satin':(.3,.32,.34), 'Honed edge':(.6,.65,.68),
    'Black oxide':(.055,.046,.042), 'Bakelite':(.067,.024,.014),
}

def basis(x,y):
    x = V(x).normalized()
    y = (V(y)-x*x.dot(V(y))).normalized()
    return x,y,x.cross(y)

def frame(origin,x,y,z):
    return lambda u,d,h:origin+x*u+y*d+z*h

def circle(n):
    for i in range(n):
        yield cos(2*pi*i/n),sin(2*pi*i/n)

class Glove:
    """Sculpt the palm, thenar, and tapered phalanges as a single voxel skin."""
    def __init__(self,tip,joints):
        self.bone = tip
        self.name = {12:'Scalpel',15:'Forceps',18:'Bone saw',21:'Reaching'}[tip]
        self.origin = joints[tip]
        self.axis = (self.origin-joints[tip-1]).normalized()
        self.bm = bmesh.new()
        self.joints = []
        self.sweep([(self.origin+self.axis*t,r,r*.94) for t,r in
                    [(-109,34),(-91,46),(-68,52),(-53,50),(-38,47),(-32,50),
                     (-25,46),(-17,45),(-9,48),(0,48),(21,43),(38,29)]])

    def sweep(self,sections,across=None):
        bm = self.bm
        row = None
        for i,(p,width,depth) in enumerate(sections):
            t = (sections[min(i+1,len(sections)-1)][0]-sections[max(i-1,0)][0]).normalized()
            if across is None: across = t.orthogonal()
            across = (across-t*t.dot(across)).normalized()
            up = t.cross(across)
            ring = [bm.verts.new(p+across*(a*width)+up*(b*depth)) for a,b in circle(16)]
            if row is None: bm.faces.new(ring[::-1])
            else:
                for j in range(len(ring)):
                    bm.faces.new((row[j-1],row[j],ring[j],ring[j-1]))
            row = ring
        bm.faces.new(row)

    def palm(self,point,sections):
        self.sweep([(point(x,y,z),w,h) for x,y,z,w,h in sections],point(1,0,0)-point(0,0,0))

    def digit(self,point,path,r):
        # knuckle, proximal joint, distal joint, pad. The gloved pad rounds over the tip.
        pts = [point(*p) for p in path]
        radii = [1.22,1.02,.91,.77,.67]
        if self.bone == 21:
            radii = [1.31,1.05,.96,.86,.78]
        rings = []
        for i,p in enumerate(pts):
            size = r*radii[i]
            if i:
                q = pts[i-1]
                rings.append((q.lerp(p,.52),size*.94,size*.96))
                if i in (2,3):
                    rings.append((q.lerp(p,.77),size*.86,size*.89))
                    self.joints.append((p,size))
            rings.append((p,size,size*.97))
        tangent = (pts[-1]-pts[-2]).normalized()
        rings.extend([(pts[-1]+tangent*size*.55,size*.82,size*.84),
                      (pts[-1]+tangent*size*.88,size*.39,size*.44)])
        self.sweep(rings)

    def finish(self,export,loft):
        mesh = bpy.data.meshes.new('Glove sculpt')
        self.bm.to_mesh(mesh)
        self.bm.free()
        obj = bpy.data.objects.new('Sculpt',mesh)
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        mesh.remesh_voxel_size = 2.25
        bpy.ops.object.voxel_remesh()
        for kind in ('SMOOTH','DECIMATE'):
            mod = obj.modifiers.new(kind,kind)
            if kind=='SMOOTH':
                mod.factor = .67
                mod.iterations = 5
            else:
                mod.ratio = min(1,3200/len(obj.data.vertices))
            bpy.ops.object.modifier_apply(modifier=mod.name)
        # Remove isolated slivers inside finger creases left by the voxel pass.
        mesh = obj.data
        bm = bmesh.new()
        bm.from_mesh(mesh)
        seed = min(bm.verts,key=lambda v:(v.co-self.origin).length_squared)
        connected = {seed}
        todo = [seed]
        while todo:
            v = todo.pop()
            for edge in v.link_edges:
                other = edge.other_vert(v)
                if other not in connected:
                    connected.add(other)
                    todo.append(other)
        loose = [v for v in bm.verts if v not in connected]
        assert len(loose)<32, self.name+' has detached fingers'
        if loose:
            bmesh.ops.delete(bm,geom=loose,context='VERTS')
            bm.to_mesh(mesh)
        bm.free()
        coords, tex, weights = [],[],[]
        for vert in mesh.vertices:
            p = vert.co.copy()
            axial = (p-self.origin).dot(self.axis)
            weight = min(1,max(0,(axial+71)/108))
            weight = weight*weight*(3-2*weight)
            bend = max(0,1-min((p-c).length/r for c,r in self.joints)*.67)
            coords.append(p)
            tex.append((9.5+.38*bend,axial*.001))
            weights.append([(self.bone,weight),(self.bone-1,1-weight)])
        export(self.name+' / glove',coords,[list(f.vertices) for f in mesh.polygons],
               tex,weights,'Surgical rubber')
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)
        axis = self.axis
        a = axis.orthogonal().normalized()
        b = axis.cross(a)
        rings = []
        for d,r in [(-107,43),(-101,56),(-98,61),(-94,64),(-89,64),(-84,60),(-83,55),
                    (-78,56),(-68,54),(-63,49),(-66,39)]:
            row = []
            for u,h in circle(48):
                p = self.origin+axis*(d+4*u+2*u*h)+(u*a+h*b)*(r+1.9*sin(u*7+d*.11))
                row.append((p,(r-54)/16,d,[(self.bone-1,1)]))
            rings.append(row)
        loft(self.name+' / rolled gauntlet','Rolled cuff',rings)

def build(joints,loft,export):
    glove = Glove(18,joints)
    X,Y,N = basis((.73,.36,-.58),(.42,-.91,.18))
    # Unity points forward along +Z. Thumb side crossed with finger direction
    # points away from the palm for a right hand and into it for a left hand.
    hand = frame(joints[18],-X,Y,N)
    glove.palm(hand,[(0,-14,0,39,32),(0,32,-3,61,35),(1,72,-7,73,32),
                     (2,103,-5,74,26),(0,120,0,58,16)])
    for u,r,l in [(53,18,0),(17,18.5,4),(-19,17,1),(-52,15,-7)]:
        glove.digit(hand,[(u,78,-5),(u,114,-1),(u+1,143+l,22),(u+1,132+l,61),
                          (u-3,96+l,71)],r)
    glove.digit(hand,[(37,23,8),(63,44,36),(73,75,66),(53,94,91),(23,111,86)],23)
    glove.finish(export,loft)
    saw = frame(hand(0,104,36),X,Y,N)

    glove = Glove(12,joints)
    Y,X,N = basis((-.79,.55,.28),(.57,.82,0))
    hand = frame(joints[12],X,Y,N)
    glove.palm(hand,[(1,-18,-3,43,30),(4,31,-3,57,35),
                     (2,81,-2,72,30),(0,115,1,64,23)])
    glove.digit(hand,[(46,64,0),(53,116,13),(56,164,34),(48,194,52),(37,224,52)],17)
    for u,d,r in [(19,150,18),(-18,119,17),(-51,89,15)]:
        glove.digit(hand,[(u,66,0),(u-2,d-25,6),(-12,d+15,36),(-2,d+11,68),(24,d,79)],r)
    glove.digit(hand,[(36,19,13),(62,44,31),(65,92,58),(53,128,72),(27,159,77)],22)
    glove.finish(export,loft)
    knife = frame(hand(21,0,52),X,Y,N)

    glove = Glove(15,joints)
    X,Y,N = basis((.86,0,-.51),(-.02,1,-.07))
    forceps = frame(V((-655,2089,831)),-X,Y,N)
    glove.palm(forceps,[(-42,-187,-124,40,35),(-21,-138,-85,59,37),
                        (1,-99,-65,74,34),(13,-66,-51,79,30),(19,-46,-48,64,24)])
    glove.digit(forceps,[(-14,-117,-69),(-49,-80,-48),(-71,-28,-25),(-74,2,14),(-50,4,48)],23)
    glove.digit(forceps,[(-24,-78,-61),(-32,-25,-47),(-22,22,-27),(1,59,6),(24,74,23)],17)
    glove.digit(forceps,[(11,-78,-55),(12,-30,-44),(8,2,-10),(8,5,29),(-10,-14,50)],18)
    glove.digit(forceps,[(48,-77,-51),(54,-32,-42),(76,-2,-10),(75,1,27),(48,-13,44)],16)
    glove.digit(forceps,[(81,-83,-52),(100,-61,-30),(114,-55,0),(103,-54,27),(81,-63,39)],14)
    glove.finish(export,loft)

    glove = Glove(21,joints)
    # Resting left hand. The thumb leads along +Z and the palm cups toward the thigh.
    X,Y,N = basis((-.26,.275,.93),(-.123,-.946,.304))
    hand = frame(joints[21],X,Y,N)
    glove.palm(hand,[(0,-20,0,44,39),(0,14,0,49,37),(2,54,1,65,39),
                     (1,92,-2,76,36),(0,125,-2,80,32),(3,146,1,76,24),(8,157,1,56,16)])
    # Thenar and hypothenar pads blend the thumb web and little finger into the glove.
    glove.palm(hand,[(18,6,12,16,13),(32,38,21,33,22),(43,64,24,37,24),
                     (47,88,22,33,21),(40,115,13,19,13)])
    glove.palm(hand,[(-22,24,9,19,13),(-41,71,13,30,22),(-52,113,10,23,19),(-52,134,6,18,13)])
    glove.digit(hand,[(40,94,0),(59,141,0),(65,205,14),(66,244,34),(63,268,57)],21)
    glove.digit(hand,[(13,100,-3),(19,147,-3),(20,215,17),(20,254,44),(19,278,74)],21)
    glove.digit(hand,[(-16,98,-3),(-21,141,0),(-23,204,24),(-25,238,56),(-24,255,88)],20)
    glove.digit(hand,[(-43,84,2),(-58,128,6),(-63,177,32),(-66,202,62),(-62,214,90)],17)
    glove.digit(hand,[(34,39,15),(64,73,27),(89,108,46),(106,146,59),(104,176,80)],25)
    glove.finish(export,loft)

    def section(name,mat,bone,point,sections):
        # Width, depth and taper are in millimetres. Bevels catch the torch at grazing angles.
        rings = []
        for y,x,z,w,h in sections:
            row = []
            for u,d in [(-1,-.6),(-.91,-1),(.91,-1),(1,-.6),(1,.6),(.91,1),(-.91,1),(-1,.6)]:
                row.append((point(x+w*u,y,z+h*d),u,y,[(bone,1)]))
            rings.append(row)
        loft(name,mat,rings)

    def pin(name,bone,point,x,y,z,r):
        for mat,depth,scale in [('Black oxide',0,1.26),('Honed edge',1.5,1)]:
            rings = []
            for d,s in [(-2,.85),(0,1),(1,.93),(1.9,.67)]:
                rings.append([(point(x+u*r*scale*s,y+v*r*scale*s,z+depth+d),
                               u,d,[(bone,1)]) for u,v in circle(14)])
            loft(name,mat,rings)
        section(name+' slot','Black oxide',bone,point,
                [(y-r*.62,x,z+3.45,.69,.25),(y+r*.62,x,z+3.45,.69,.25)])

    # Grip and tensioned bow. Keep the distal extent and reach of the scanned saw.
    grip = lambda u,d,n:saw(d,u,n)
    def handle(name,mat,start,end,r):
        rings = []
        for d,k in [(start,.83),(start+2,1),(end-2,1),(end,.83)]:
            rings.append([(grip(r*k*u,d,r*k*v),u,d,[(18,1)]) for u,v in circle(14)])
        loft(name,mat,rings)
    handle('Saw / ferrule core','Black oxide',-115,116,17)
    handle('Saw / grip','Bakelite',-87,87,21)
    for s in [-1,1]:
        handle('Saw / collar','Steel satin',s*89-5,s*89+5,23)
        handle('Saw / flange','Black oxide',s*81-3,s*81+3,24)
    # The flat cutting face runs parallel to the original blade. Keep relief on both sides.
    tip = V((955,390,528))
    base = saw(113,-8,0)
    L = (tip-base).normalized()
    L,U,F = basis(L,(.74,.28,-.62))
    F = -F
    blade = frame(base,U,L,F)
    length = (tip-base).length
    section('Saw / spine','Black oxide',18,blade,
            [(-14,-9,0,24,10),(6,-7,0,25,10),(30,0,0,11,7),
             (length-27,0,0,10,7),(length-6,0,0,15,9),(length+8,0,0,13,9)])
    section('Saw / blade','Steel satin',18,blade,
            [(-7,22,0,26,3),(22,25,0,25,3),(length-28,26,0,24,3),(length+2,24,0,21,3)])
    # Each tooth has a raked face, a sharpened land, and a tapered point.
    teeth = 40
    pitch = (length-56)/teeth
    rings = []
    for i in range(teeth):
        for shift,extra in [(0,0),(.30,8),(.43,8),(.91,0)]:
            d = 28+pitch*(i+shift)
            rings.append([(blade(x,d,z),u,d,[(18,1)]) for x,z,u in
                          [(42,-3.1,-1),(48,-2.9,-.8),(51+extra,-.5,.92),(51+extra,.5,.92),
                           (48,2.9,.8),(42,3.1,1)]])
    loft('Saw / raked teeth','Honed edge',rings)
    # Bow follows the outside of the closed hand. Strut cross-sections stay normal to the path.
    bow = [saw(-105,-12,0),saw(-112,2,0),saw(-114,29,0),blade(-146,133,0),
           blade(-136,length-116,0),blade(-128,length-65,0),blade(-110,length-33,0),
           blade(-79,length-12,0),blade(-46,length-3,0),blade(0,length-3,0)]
    rings = []
    for i,p in enumerate(bow):
        tangent = (bow[min(i+1,len(bow)-1)]-bow[max(i-1,0)]).normalized()
        across = F.cross(tangent).normalized()
        w = 17 if i<3 else 10
        rings.append([(p+across*(a*w)+F*(b*8),a,i*21,[(18,1)]) for a,b in
                      [(-1,-.61),(-.72,-1),(.72,-1),(1,-.61),(1,.61),(.72,1),(-.72,1),(-1,.61)]])
    loft('Saw / curved bow','Steel satin',rings)
    for d in (6,length-6):
        for s in (-1,1):
            pin('Saw / blade fastener',18,lambda x,y,z:blade(x,y,s*z),2,d,10,7.7)

    # Scalpel with a ribbed tang, a thick spine and a very thin asymmetric grind.
    section('Scalpel / handle','Steel satin',12,knife,
            [(9,0,0,9,4),(15,0,0,15,8),(46,0,0,16,9),(125,0,0,15,8),
             (199,0,0,12,7),(224,0,0,13,6),(236,2,0,10,5),(264,3,0,7,4)])
    for i in range(18):
        y = 101+i*6
        section('Scalpel / grip groove','Black oxide',12,knife,
                [(y,0,0,14,8.5),(y+2,0,0,14,8.5)])
    grind = [(243,-4,10),(258,-12,13),(272,-23,14),(297,-28,15),
             (321,-25,16),(339,-19,16),(358,-10,16),(379,3,15),(397,14,14.7)]
    rings = []
    for y,low,high in grind:
        w = high-low
        rings.append([(knife(low+u*w,y,d),u*2-1,y,[(12,1)]) for u,d in
                      [(0,-.24),(.19,-2.4),(.93,-3.1),(1,-2.2),(1,2.2),(.93,3.1),(.19,2.4),(0,.24)]])
    loft('Scalpel / curved bevel','Honed edge',rings)
    for s in (-1,1):
        section('Scalpel / locking slot','Black oxide',12,knife,
                [(269,4,s*3,1,.4),(273,4,s*3,2.4,.4),(313,4,s*3,2.4,.4),(317,4,s*3,1,.4)])

    for s in (-1,1):
        rings=[]
        for u,v in circle(40):
            rings.append([(forceps(s*72+u*(33+7*a),v*(37+7*a),6*b),a,v*43,[(15,1)])
                          for a,b in circle(8)])
        loft('Forceps / finger loop','Steel satin',rings,True)
        section('Forceps / shank','Steel satin',15,forceps,
                [(25,s*49,0,10,5),(38,s*43,0,11,6),(56,s*32,s*2,8,5),
                 (128,s*9,s*5,7,5),(147,0,s*5,11,5),(162,0,s*5,12,5),
                 (178,-s*4,s*5,8,5),(229,-s*12,s*3,7,5),(290,-s*24,0,6,5),
                 (343,-s*35,0,5,4),(382,-s*40,3,4,3),(405,-s*38,8,3.6,3),(409,-s*37,9,2,1.5)])
        section('Forceps / ratchet','Black oxide',15,forceps,
                [(35,s*24,-s*3,22,3),(42,s*24,-s*3,22,3)])
        for i in range(10):
            y = 351+i*5
            x = -s*(31+min(4,i))
            section('Forceps / jaw serration','Honed edge',15,forceps,
                    [(y,x,3+i*.36,1.6,2.6),(y+2,x,3+i*.36,1.6,2.6)])
    pin('Forceps / pivot',15,forceps,0,154,10,9)
