"""Export the laminated ID with its two printed faces. Run in background Blender from the project root."""
from pathlib import Path
from math import pi, sin, cos
import bpy

out = Path.cwd() / 'Assets/Game/Resources/StaffBadge'
bpy.ops.wm.read_factory_settings(use_empty=True)
# Millimetres, centre pivot. Front faces Unity -Z. A narrow rolled rim catches the light.
points, faces, uvs = [], [], []
def ring(z, inset):
    contour = []
    for n, (x, y) in enumerate(((38, 59), (-38, 59), (-38, -59), (38, -59))):
        for j in range(9):
            a = (n + j / 8) * pi / 2
            u = x + (4-inset)*cos(a)
            v = y + (4-inset)*sin(a)
            contour.append(len(points))
            points.append((-u*.001, -z*.001, v*.001))
    return contour

def face(indices, back=False):
    faces.append(indices)
    # Stop two texels short of the atlas seam.
    uvs.extend([((.75 if back else .25) + points[i][0] * (1 if back else -1) * .247/.042,
                 .5 + points[i][2]*.497/.063) for i in indices])

front, top, bottom, back = [ring(*k) for k in ((-1.2,.35),(-.87,0),(.87,0),(1.2,.35))]
face(front)
face(back[::-1], True)
for a,b in ((front,top),(top,bottom),(bottom,back)):
    for i in range(len(a)):
        # Roll the printing over the edge, with an ivory PVC core.
        indices = [a[i],a[i-1],b[i-1],b[i]]
        if a is top:
            faces.append(indices)
            uvs.extend([(.558,.64)]*4)
        else:
            face(indices, a is bottom)

mesh = bpy.data.meshes.new('StaffBadge')
mesh.from_pydata(points, [], faces)
mesh.update()
layer = mesh.uv_layers.new(name='Print')
for loop,uv in zip(layer.data,uvs):
    loop.uv = uv
obj = bpy.data.objects.new('StaffBadge',mesh)
bpy.context.collection.objects.link(obj)
bpy.ops.export_scene.fbx(filepath=str(out/'Card.fbx'), object_types={'MESH'},
                         bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
