"""Bake the reception handset and base from Telephone.fbx. Run in background Blender."""
from pathlib import Path
import bpy
import bmesh
from mathutils import Matrix, Vector

art = Path(__file__).resolve().parents[1] / 'Assets/Game/Art/Hospital'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(art / 'Telephone.fbx'))
source = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
mesh = bmesh.new()
mesh.from_mesh(source.data)
mesh.transform(source.matrix_world)
bmesh.ops.remove_doubles(mesh, verts=list(mesh.verts), dist=.000005)
# Remove the broken scan of the cord before splitting the receiver. A single
# continuous flexible cable follows the handset, including while on the hook.
wire = [v for v in mesh.verts if (v.co.x>.051 and v.co.z<.059) or (v.co.x>.073 and v.co.z<.084)]
bmesh.ops.delete(mesh, geom=wire, context='VERTS')
# Sloped seam below the cradle, with a lower cut at the two earpieces.
for x in (-.056, .021):
    bmesh.ops.bisect_plane(mesh, geom=list(mesh.verts)+list(mesh.edges)+list(mesh.faces),
                           plane_co=(x,0,0),plane_no=(1,0,0),dist=.000001)
for left,right,x,slope in ((-1,-.056,-.056,.45),(-.056,.021,0,0),(.021,1,.021,-.45)):
    faces = [f for f in mesh.faces if left < f.calc_center_median().x < right]
    edges = {e for f in faces for e in f.edges}
    verts = {v for e in edges for v in e.verts}
    bmesh.ops.bisect_plane(mesh,geom=list(verts)+list(edges)+faces,
                           plane_co=(x,0,.086),plane_no=(-slope,0,1),dist=.000001)

# Cut the switch hooks away from the two sides and underside of the grip.
# They were fused to the receiver in the scan and should stay on the base.
for point,normal in [((0,-.052,0),(0,1,0)),((0,-.014,0),(0,1,0)),((0,0,.096),(0,0,1))]:
    faces = [f for f in mesh.faces if -.056 < f.calc_center_median().x < .021]
    edges = {e for f in faces for e in f.edges}
    verts = {v for e in edges for v in e.verts}
    bmesh.ops.bisect_plane(mesh, geom=list(verts)+list(edges)+faces,
                           plane_co=point,plane_no=normal,dist=.000001)

def handset(f):
    x,y,z = f.calc_center_median()
    if -.056 < x < .021:
        return -.052 < y < -.014 and z > .096
    return z > .086 - .45 * max(-.056-x, x-.021, 0) and y < .016

bpy.ops.object.select_all(action='DESELECT')
for name, origin in (('Cradle',Vector()),('Receiver',Vector((-.017,-.033,.106)))):
    part = mesh.copy()
    bmesh.ops.delete(part,geom=[f for f in part.faces if handset(f)!=(name=='Receiver')],context='FACES')
    rims = [e for e in part.edges if e.is_boundary]
    caps = bmesh.ops.holes_fill(part, edges=rims, sides=0)['faces']
    if caps:
        bmesh.ops.triangulate(part, faces=caps)
    part.normal_update()
    bmesh.ops.translate(part,verts=list(part.verts),vec=-origin)
    if name == 'Receiver':
        # The right hand rolls the handset onto the ear with the cord at the mouth end.
        part.transform(Matrix.Diagonal((-1.,-1.,1.,1.)))
    data=bpy.data.meshes.new(name)
    part.to_mesh(data)
    obj=bpy.data.objects.new(name,data)
    bpy.context.scene.collection.objects.link(obj)
    obj.location=origin
    obj.select_set(True)
    print(name, len(data.polygons),obj.dimensions[:])
    part.free()
bpy.ops.export_scene.fbx(filepath=str(art/'ReceptionPhone.fbx'),use_selection=True,
                         object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')
