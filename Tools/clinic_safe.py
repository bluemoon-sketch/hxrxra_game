"""Build the First Clinic safe. Run in Blender from the Unity project root."""
import bpy
import bmesh
from pathlib import Path
from math import pi
from mathutils import Matrix, Vector

out = Path.cwd() / 'Assets/Game/Resources/ClinicSafe'
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(Path.cwd() / 'ArtSource/Rodin/ClinicSafe.glb'))
shell = bpy.context.object
enamel = shell.data.materials[0]
enamel.name = 'Enamel'
diffuse = next(n.image for n in enamel.node_tree.nodes
               if n.type == 'TEX_IMAGE' and n.image.colorspace_settings.name == 'sRGB')
diffuse.filepath_raw = str(out / 'Enamel.png')
diffuse.file_format = 'PNG'
diffuse.save()

# Local coordinates in metres, front toward Unity -Z, hinge on the right.
def point(x, y, z):
    return (-x, -z, y)

shell.data.transform(Matrix.Diagonal(Vector((-.52 / shell.dimensions.x,
                                            -.42 / shell.dimensions.y,
                                            .43 / shell.dimensions.z, 1))))
shell.data.transform(Matrix.Translation((0, 0, .215)))
door = shell.copy()
door.data = shell.data.copy()
bpy.context.collection.objects.link(door)
for obj in [shell, door]:
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:],
                           plane_co=(0, .147, 0), plane_no=(0, 1, 0),
                           clear_inner=obj == door, clear_outer=obj == shell)
    bm.to_mesh(obj.data)
    bm.free()

# Keep separate movable meshes and material slots.
parts = {'Housing': [shell], 'Door': [door], 'Key': [], 'Note': []}
def finish(mat, bevel=0):
    o = bpy.context.object
    if bevel:
        m = o.modifiers.new('Rolled edges', 'BEVEL')
        m.width, m.segments = bevel, 3
        bpy.ops.object.modifier_apply(modifier=m.name)
    o.data.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    parts[group].append(o)
    return o

def box(mat, xyz, size, bevel=.002):
    bpy.ops.mesh.primitive_cube_add(size=1, location=point(*xyz))
    o = bpy.context.object
    o.dimensions = (size[0], size[2], size[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(mat, bevel)

def rod(mat, xyz, radius, length, axis='x'):
    angles = dict(x=(0, pi/2, 0), y=(0, 0, 0), z=(pi/2, 0, 0))
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=radius, depth=length,
                                       location=point(*xyz), rotation=angles[axis])
    finish(mat, min(.0015, radius * .22))

group = 'Housing'
box('Inner', (0, .215, .156), (.511, .421, .093))
for side in (-1, 1):
    box('Inner', (0, .215 + side*.192, .009), (.515, .042, .314), .004)
    box('Inner', (side*.235, .215, .009), (.043, .35, .314), .004)
    box('Trim', (side*.236, .215, -.150), (.035, .34, .005))
    for h in [.123, .307]:
        rod('Steel', (side*.236, h, -.153), .005, .003, 'z')
box('Felt', (0, .047, -.016), (.424, .008, .25))
box('Felt', (0, .216, .102), (.424, .34, .016))
# A small hook for the key ring.
rod('Steel', (-.112, .312, .070), .006, .060, 'z')
rod('Steel', (-.112, .312, .041), .009, .006, 'z')
group = 'Door'
box('Inner', (0, .215, -.149), (.512, .422, .008))
box('Trim', (0, .215, -.132), (.399, .315, .033), .009)
for y in [.115, .215, .315]:
    rod('Steel', (-.194, y, -.133), .012, .047)
for x in [-.178, .178]:
    for y in [.079, .351]:
        rod('Steel', (x, y, -.114), .005, .004, 'z')

# Rodin 21f70208-c214-4d3a-983a-f7734f42a223. Align the inside of the ring with the hook.
bpy.ops.import_scene.gltf(filepath=str(Path.cwd() / 'ArtSource/Rodin/EmergencyKey.glb'))
key = bpy.context.object
key_mat = key.data.materials[0]
key_mat.name = 'EmergencyKey'
key_art = next(n.image for n in key_mat.node_tree.nodes if n.type == 'TEX_IMAGE'
               and n.image.colorspace_settings.name == 'sRGB')
key_art.filepath_raw = str(out / 'EmergencyKey.png')
key_art.file_format = 'PNG'
key_art.save()
key.data.transform(Matrix.Translation(point(-.112, .318, .055)) @
                   Matrix.Rotation(pi, 4, 'Z') @ Matrix.Scale(.232 / key.dimensions.z, 4) @
                   Matrix.Translation((-.13, 0, -.86)))
parts['Key'].append(key)

group = 'Note'
# A loose paper letter resting against the back lining.
bpy.ops.mesh.primitive_plane_add()
paper = finish('Letter')
for v in paper.data.vertices:
    u, t, _ = v.co
    v.co = point(.083 + u*.103, .175 + t*.124, .058 + t*.033 + u*.002)
paper.data.update()

for name, objects in parts.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    obj = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.name = obj.data.name = name

bpy.ops.export_scene.fbx(filepath=str(out / 'Vault.fbx'), object_types={'MESH'},
                         bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
