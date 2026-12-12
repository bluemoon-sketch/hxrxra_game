"""Convert the five Rodin props to metre-scale, floor-pivot meshes in Blender."""
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

out = Path.cwd() / 'Assets/Game/Resources/WardClutter/Models'
out.mkdir(parents=True, exist_ok=True)

for name, height, resolution in [
    ('TornTeddy', .276, 1024), ('WiltedPot', .84, 1024),
    ('KnottedSack', .46, 512), ('BlueSack', .405, 512), ('SmallSack', .335, 512)
]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(Path.cwd() / 'ArtSource/Rodin' / (name + '.glb')))
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    diffuse = next(n.image for n in obj.active_material.node_tree.nodes
                   if n.type == 'TEX_IMAGE' and n.image.colorspace_settings.name == 'sRGB')
    diffuse.scale(resolution, resolution)
    diffuse.filepath_raw = str(out / (name + '.png'))
    diffuse.file_format = 'PNG'
    diffuse.save()
    obj.data.materials.clear()
    obj.name = obj.data.name = name
    obj.data.transform(obj.matrix_world)
    obj.parent = None
    obj.matrix_world = Matrix.Identity(4)
    lo, hi = [Vector(f(v.co[a] for v in obj.data.vertices) for a in range(3))
              for f in (min, max)]
    origin = Vector(((lo.x+hi.x)/2, (lo.y+hi.y)/2, lo.z))
    obj.data.transform(Matrix.Scale(height/(hi.z-lo.z), 4) @ Matrix.Translation(-origin))
    obj.data.update()
    bpy.ops.export_scene.fbx(filepath=str(out / (name + '.fbx')), object_types={'MESH'},
                             bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
