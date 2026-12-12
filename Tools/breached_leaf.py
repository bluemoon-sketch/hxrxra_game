"""Extract the Rodin leaf and a tapered splinter, in Unity metres."""
from pathlib import Path
import bpy
from mathutils import Matrix
out = Path.cwd()/'Assets/Game/Resources/PatientEscape'
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(Path.cwd()/'ArtSource/Rodin/BreachedLeaf.glb'))
door = bpy.context.object
door.name = door.data.name = 'BreachedLeaf'
texture = next(node.image for node in door.data.materials[0].node_tree.nodes
               if node.type == 'TEX_IMAGE' and node.image.colorspace_settings.name == 'sRGB')
texture.filepath_raw = str(out/'ChippedPaint.png')
texture.file_format = 'PNG'
texture.save()
# Hinge at the bottom left. Forward is -Z in the imported model.
w, d, h = door.dimensions
door.data.transform(Matrix.Translation((-.5, 0, 0)) @ Matrix.Diagonal((-1/w, -.16/d, 2.37/h, 1)))
def export(obj):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(out/(obj.name+'.fbx')), use_selection=True,
                             object_types={'MESH'}, bake_anim=False,
                             axis_forward='-Z', axis_up='Y', path_mode='STRIP')
export(door)
mesh = bpy.data.meshes.new('Splinter')
mesh.from_pydata([(-.5,-.4,-.44),(.45,-.5,-.35),(.5,.45,-.5),(-.4,.5,-.5),
                  (-.35,0,.5),(.42,.15,.17)], [],
                 [(0,3,2,1),(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4)])
obj = bpy.data.objects.new('Splinter',mesh)
bpy.context.collection.objects.link(obj)
export(obj)
