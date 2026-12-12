"""Convert Rodin props to metre-scale, bottom-pivot meshes in Blender."""
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector

out = Path.cwd() / 'Assets/Game/Resources/WardClutter/Models'
out.mkdir(parents=True, exist_ok=True)

# Pass names after -- to export only those props without touching older imports.
selection = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
for name, metres, resolution in [
    ('TornTeddy', .276, 1024), ('WiltedPot', .84, 1024),
    ('KnottedSack', .46, 512), ('BlueSack', .405, 512), ('SmallSack', .335, 512),
    ('CashLedger', .48, 1024), ('AddingMachine', .29, 512), ('EnamelCup', .125, 512),
    ('ChartSorter', .39, 1024), ('StampPad', .14, 512),
    ('ExamCouch', 1.92, 1024), ('ExamLamp', 1.66, 512), ('EyeChart', .87, 1024),
    ('WeighScale', 1.18, 512), ('DressingCart', 1.11, 1024), ('Sterilizer', .61, 512),
    ('UtilitySink', 1.30, 1024), ('InfusionChair', 1.32, 1024), ('SupplyTrolley', 1.03, 1024),
    ('SharpsBin', .24, 512), ('MedicineCart', 1.16, 1024), ('PanScale', .31, 1024),
    ('AmberJar', .19, 512)
]:
    if selection and name not in selection:
        continue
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
    # Horizontal office supplies are sized by their longest edge, rather than thickness.
    span = max(hi - lo) if name in {'CashLedger', 'AddingMachine', 'EnamelCup', 'ChartSorter', 'StampPad', 'ExamCouch', 'PanScale'} else hi.z-lo.z
    obj.data.transform(Matrix.Scale(metres/span, 4) @ Matrix.Translation(-origin))
    obj.data.update()
    bpy.ops.export_scene.fbx(filepath=str(out / (name + '.fbx')), object_types={'MESH'},
                             bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
