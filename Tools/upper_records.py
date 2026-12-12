"""Trim floor litter from the upper copy of the Rodin records cabinet in Blender."""
from pathlib import Path

import bmesh
import bpy

game = Path.cwd() / 'Assets/Game'
source = game / 'Art/Hospital/FallenRecords.fbx'
target = game / 'Resources/WardClutter/Models/UpperRecords.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(source))
obj, = bpy.context.selected_objects
mesh = obj.data
bm = bmesh.new()
bm.from_mesh(mesh)
bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
# Loose pages are fused to the bottom lip and the bent side rail. Limit the
# trim to the lower right, keeping the folders inside the open compartments.
lip = .066
faces = [f for f in bm.faces if any(v.co.x > 0 and v.co.z < .18 for v in f.verts)]
edges = {e for f in faces for e in f.edges}
verts = {v for e in edges for v in e.verts}
bmesh.ops.bisect_plane(bm, geom=list(verts)+list(edges)+faces, plane_co=(0,lip,0),
                       plane_no=(0,1,0), dist=1e-7)
loose = [v for v in bm.verts if v.co.y > lip+.00001 and v.co.x > 0 and v.co.z < .175]
bmesh.ops.delete(bm, geom=loose, context='VERTS')
# One folded sheet extends behind the lip into the bottom right cubby.
fold = [f for f in bm.faces if any(.43 < v.co.x < .76 and .041 < v.co.z < .108 for v in f.verts)]
edges = {e for f in fold for e in f.edges}
verts = {v for e in edges for v in e.verts}
bmesh.ops.bisect_plane(bm, geom=list(verts)+list(edges)+fold, plane_co=(0,-.022,0),
                       plane_no=(0,1,0), dist=1e-7)
folded = [v for v in bm.verts if .46<v.co.x<.75 and v.co.y>-.02199 and .037<v.co.z<.107]
bmesh.ops.delete(bm, geom=folded, context='VERTS')
boundary = [e for e in bm.edges if e.is_boundary]
caps = bmesh.ops.holes_fill(bm, edges=boundary, sides=0)['faces']
assert caps and not any(e.is_boundary for e in bm.edges)
uv = bm.loops.layers.uv.active
for face in caps:
    face.smooth = False
    for loop in face.loops:
        x, _, z = loop.vert.co
        # Match the enamel along the intact section of the bottom lip.
        loop[uv].uv = (.334 + .127*x, .389 - .024*z)
bmesh.ops.triangulate(bm, faces=caps)
# The cut can leave tiny, disconnected folded corners inside the cubbies.
for v in bm.verts:
    v.tag = False
body = [min(bm.verts, key=lambda v:v.co.y)]
body[0].tag = True
for v in body:
    for e in v.link_edges:
        other = e.other_vert(v)
        if not other.tag:
            other.tag = True
            body.append(other)
scraps = [v for v in bm.verts if not v.tag]
assert len(scraps)<50
bmesh.ops.delete(bm, geom=scraps, context='VERTS')
# Re-establish the square front edge of the bottom rail under the fold.
rim = [f for f in bm.faces if .42<f.calc_center_median().x<.77
       and f.calc_center_median().z<.05 and f.normal.z>.2]
edges = {e for f in rim for e in f.edges}
verts = {v for e in edges for v in e.verts}
cut = bmesh.ops.bisect_plane(bm, geom=list(verts)+list(edges)+rim,
    plane_co=(0,.06,0), plane_no=(0,1,0), dist=1e-7)
for v in cut['geom_cut']:
    if isinstance(v,bmesh.types.BMVert) and .441<v.co.x<.766:
        v.co.z = .042
for v in bm.verts:
    x, y, z = v.co
    if .43<x<.756 and -.02201<=y<=lip+.00001 and .035<z<.052:
        v.co.z=.042
bm.normal_update()
for f in bm.faces:
    x, y, z = f.calc_center_median()
    if .27<x<.79 and z<.048 and y>-.041 and (f.normal.z>.7 or f.normal.y>.7):
        f.smooth = False
        for l in f.loops:
            px, py, pz = l.vert.co
            if f.normal.z>.7:
                l[uv].uv=(.208+.007*px+.069*py, .477-.057*px-.023*py)
            else:
                l[uv].uv=(.488+.178*px, .391-.162*pz)
bm.to_mesh(mesh)
bm.free()
mesh.update()
mesh.materials.clear()
obj.name = mesh.name = 'UpperRecords'
bpy.ops.export_scene.fbx(filepath=str(target), object_types={'MESH'}, bake_anim=False,
                         axis_forward='-Z', axis_up='Y', path_mode='STRIP')
