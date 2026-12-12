"""Run in Blender background mode from the Unity project root."""
from pathlib import Path
from math import radians, cos, sin
import bpy
import numpy as np

out = Path.cwd()/'Assets/Game/Resources'
bpy.ops.wm.read_factory_settings(use_empty=True)
rng = np.random.default_rng(7131)
w,h = 2048,128
atlas = np.ones((8*h,w,4),dtype=np.float32)
# Length, width, height above the threshold, tilt, depth course, lateral offset
boards = [(3.34,.21,.28,-4,0,-.07),(3.27,.27,.73,6,0,.03),
          (3.51,.215,1.13,3,0,-.08),(3.39,.25,1.56,-3,0,.04),
          (3.26,.19,2.05,5,0,-.02),(3.65,.225,1.17,30,1,.04),
          (3.51,.24,1.19,-32,2,-.03),(3.46,.16,1.84,-4,1,.09)]
vertices,faces,uvs=[],[],[]
y,x=np.mgrid[0:h,0:w]
for i,(length,width,height,angle,course,offset) in enumerate(boards):
    def noise(nx,ny):
        grid=rng.normal(size=(ny+1,nx+1))
        a,b=x*nx/w,y*ny/h
        u,v=a.astype(int),b.astype(int)
        top=grid[v,u]*(1-a+u)+grid[v,u+1]*(a-u)
        low=grid[v+1,u]*(1-a+u)+grid[v+1,u+1]*(a-u)
        return top*(1-b+v)+low*(b-v)
    warp=y+noise(6,2)*3+noise(18,4)*.66
    value=.79+noise(6,4)*.093+noise(36,94)*.08+noise(300,96)*.041+noise(2048,128)*.058
    for j in range(4):
        dx=(x-rng.uniform(60,w-60))/rng.uniform(12,32)
        dy=(y-rng.uniform(0,h))/rng.uniform(5,12)
        r=dx*dx+dy*dy
        value-=.55*np.exp(-r)+.19*np.exp(-r*.25)*np.cos(14*np.sqrt(r))
        warp-=dy*14*np.exp(-r*.18)
    grain=warp*.83+noise(8,7)*1.2
    value+=.069*np.cos(grain)+.033*np.sin(grain*3.5)-.093*(np.sin(grain*1.8)>.91)
    for side in [x,w-x]:
        for j in range(6):
            gap=abs(y-rng.uniform(5,123)+noise(16,1)*1.3+side*rng.normal()*.022)
            value*=np.where(gap<rng.uniform(.8,3.4)-side/rng.uniform(50,147),.28,1)
        value*=np.clip(side/96,.6,1)
        for cy in (30,95):
            dx=side-(length/2-1.41)*w/length+rng.uniform(-14,14)
            dy=y-cy+rng.uniform(-8,8)
            r=dx*dx+dy*dy
            value*=1-.49*np.exp(-r/164)
            value=np.where(r<36,.16+.61*np.exp(-((dx+2)**2+(dy-3)**2)/6),value)
    value*=np.clip(np.minimum(y,h-y)/7,.52,1)
    atlas[i*h:(i+1)*h,:,:3]=np.clip(value[...,None]*np.array([.92,.663,.417])*rng.uniform(.84,1.13),0,1)
    # Slightly chipped saw cuts at both ends. Each broad face follows the grain.
    a=radians(angle)
    start=len(vertices)
    n=18
    for j in range(n+1):
        v=j/n
        z=width*(v-.5)
        for side in (-1,1):
            chip=rng.uniform(0,.022)+(.06 if j in (3,14) else 0)
            u=side*(length/2-chip)
            for edge in (-1,1):
                vertices.append((offset+u*cos(a)-z*sin(a),.048*(course-1)+edge*.024,height+z*cos(a)+u*sin(a)))
                uvs.append((.001+.998*(u/length+.5),(i+.01+.98*v)/8))
        if j:
            k=start+(j-1)*4
            for l,r in [(0,1),(1,3),(3,2),(2,0)]:
                faces.append((k+l,k+r,k+4+r,k+4+l))
    k=start+n*4
    faces.extend([(start,start+2,start+3,start+1),(k,k+1,k+3,k+2)])

image=bpy.data.images.new('WeatheredFir',width=w,height=8*h)
image.pixels.foreach_set(atlas.ravel())
image.filepath_raw=str(out/'WeatheredFir.png')
image.file_format='PNG'
image.save()
mesh=bpy.data.meshes.new('OutsideBoards')
mesh.from_pydata(vertices,[],faces)
uv=mesh.uv_layers.new()
for loop in mesh.loops:
    uv.data[loop.index].uv=uvs[loop.vertex_index]
obj=bpy.data.objects.new(mesh.name,mesh)
bpy.context.collection.objects.link(obj)
obj.select_set(True)
bpy.context.view_layer.objects.active=obj
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode='OBJECT')
bevel=obj.modifiers.new('Worn edges','BEVEL')
bevel.width=.003
bevel.angle_limit=.65
bpy.ops.export_scene.fbx(filepath=str(out/'OutsideBoards.fbx'),object_types={'MESH'},
                         bake_anim=False,axis_forward='-Z',axis_up='Y')
