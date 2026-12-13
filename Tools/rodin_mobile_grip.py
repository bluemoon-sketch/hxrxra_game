"""Phone pose for the left hand of Horora_Twins. Distances in phone space are mm."""
from mathutils import Vector
import math

def mobile_shape(coords, starts, thumb, palm):
    wrist=Vector((.381,-.01,.874))
    u=Vector((.65,0,-.76)).normalized()
    v=Vector((0,-1,0))
    n=v.cross(u)
    # Same wrist frame as PoseMobile. The display faces local -Z.
    along=Vector((.53,.72,.45)).normalized()
    across=Vector((.72,-.53,0)).normalized()
    inward=along.cross(across)
    origin=Vector((-60,-95,-6))
    def local(p):
        d=(Vector(p)-origin)*.001
        return wrist+u*d.dot(along)+v*d.dot(across)+n*d.dot(inward)
    # Palm cross sections from wrist to knuckles. Each row follows the
    # little-finger side, back of hand, index side, then thumb pad.
    rows=[
        [(-38,-105,-2),(-62,-97,15),(-76,-74,-4),(-51,-82,-20)],
        [(-33,-101,3),(-57,-90,20),(-74,-65,-2),(-49,-75,-17)],
        [(-26,-94,10),(-51,-79,25),(-70,-53,1),(-47,-65,-12)],
        [(-19,-86,15),(-44,-68,28),(-64,-42,5),(-46,-56,4)],
        [(-12,-78,17),(-36,-56,29),(-55,-29,10),(-36,-45,6)],
        [(-11,-72,17),(-31,-50,27),(-49,-23,13),(-30,-40,7)],
        [(-11,-64,16),(-27,-45,24),(-42,-22,15),(-25,-37,9)],
        [(-11,-55,16),(-22,-41,21),(-34,-24,16),(-21,-36,12)]]
    for r,row in enumerate(rows):
        side,back,index,pad=map(Vector,row)
        center=(side+back+index+pad)*.25
        for j in range(28):
            a=math.tau*j/28
            h,k=math.cos(a),math.sin(a)
            p=center+abs(h)*((side if h>0 else index)-center)+abs(k)*((back if k>0 else pad)-center)
            # Round the thenar pad along the case edge.
            margin=min(p.x+44,p.y+84)
            floor=6.5+min(0,margin)*1.65
            p.z=.5*(p.z+floor+math.hypot(p.z-floor,1.8))
            coords[palm+28*r+j]=local(p)
    def spline(xs):
        out=[]
        for j in range(len(xs)-1):
            a,b,c,d=[xs[max(0,min(len(xs)-1,j+t))] for t in (-1,0,1,2)]
            out.extend([b,(b+c)*.5625-(a+d)*.0625])
        return out+[xs[-1]]
    def finger(start,points,radii,basis):
        path=spline([local(p) for p in points])
        sizes=spline(radii)
        for i,p in enumerate(path):
            axis=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
            basis=(basis-axis*axis.dot(basis)).normalized()
            side=axis.cross(basis)
            for j in range(14):
                a=math.tau*j/14
                coords[start+14*i+j]=p+sizes[i]*.001*(math.cos(a)*basis+.96*math.sin(a)*side)
    # Let each fingertip rest against the rear shell at its own angle.
    paths=[
        [(-47,-37,16),(-44,-28,18),(-39,-20,19),(-32,-13,18),(-22,-6,16),
         (-13,1,15),(-4,8,13.4),(4,12,11.9),(11,15,11),(16,16,10),(19,16,10)],
        [(-36,-49,17),(-31,-39,20),(-25,-31,20),(-17,-24,18),(-6,-17,15),
         (5,-11,13),(14,-7,12),(23,-4,11.6),(29,-2,11),(34,-1,10),(37,-1,10)],
        [(-28,-62,17),(-21,-55,19),(-13,-48,19),(-5,-42,17),(4,-36,14),
         (13,-31,12.6),(20,-28,12),(26,-25,11.2),(31,-23,10.6),(35,-22,9.7),(37,-22,9.7)],
        [(-22,-73,16),(-16,-69,17),(-10,-64,17),(-4,-59,16),(2,-54,14),
         (8,-50,12),(13,-47,11),(18,-45,10.4),(22,-43.5,9.8),(25,-43,9),(27,-43,9)]]
    for start,pts,r in zip(starts,paths,[1,1,.945,.83]):
        finger(start,pts,[r*q for q in [5,8.2,8.6,8,7.9,7.5,7.4,7,6.6,5.7,2.5]],v)
    finger(thumb,[(-56,-71,-5),(-56,-63,-5),(-55,-53,-6),(-53,-43,-8),(-50,-34,-10),
                  (-45,-24,-12.5),(-39,-16,-13),(-34,-11,-12.4),(-31,-8,-11)],
                 [7,11,11,10,9,8.5,8,6.7,3],u)
