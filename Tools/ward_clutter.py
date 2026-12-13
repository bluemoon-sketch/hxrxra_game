"""Convert Rodin props to metre-scale, bottom-pivot meshes in Blender."""
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector

def reshelve(mesh):
    """Move the nine fused Rodin bottles as a group, retaining their label UVs."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
    cut = bmesh.ops.bisect_plane(bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
        plane_co=(0, 0, .946), plane_no=(0, 0, 1), dist=1e-7)
    bmesh.ops.split_edges(bm, edges=[e for e in cut['geom_cut'] if isinstance(e, bmesh.types.BMEdge)])
    # Select connected components above the tray, excluding raised rim and handle.
    for v in bm.verts:
        v.tag = False
    bottles = []
    for root in bm.verts:
        if root.tag:
            continue
        island = [root]
        root.tag = True
        for v in island:
            for e in v.link_edges:
                w = e.other_vert(v)
                if not w.tag:
                    w.tag = True
                    island.append(w)
        if all(abs(v.co.x)<.16 and abs(v.co.y)<.29 and v.co.z>.945 for v in island):
            bottles.append(island)
    assert len(bottles) == 9
    for island in bottles:
        for v in island:
            v.co.z -= .403
            v.co.y += .07
    # Rejoin the rails, seal the cuts and sample the empty shelf's enamel.
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.000002)
    edges = [e for e in bm.edges if e.is_boundary and
             all(min(abs(v.co.z-.946),abs(v.co.z-.543)) < .00001 for v in e.verts)]
    caps = bmesh.ops.holes_fill(bm, edges=edges, sides=0)['faces']
    bmesh.ops.triangulate(bm, faces=caps)
    # Remove the irregular footprints instead of projecting their vertical faces
    # flat, which would leave overlapping triangles.
    footprints = [v for v in bm.verts if abs(v.co.x)<.17 and -.294<v.co.y<.18
                  and .9413<v.co.z<.9461]
    bmesh.ops.delete(bm, geom=footprints, context='VERTS')
    border = [e for e in bm.edges if e.is_boundary and all(.937<v.co.z<.949 for v in e.verts)]
    patch = bmesh.ops.holes_fill(bm, edges=border, sides=0)['faces']
    assert patch and not any(e.is_boundary for e in bm.edges)
    bmesh.ops.triangulate(bm, faces=patch)
    bm.normal_update()
    uv = bm.loops.layers.uv.active
    for f in bm.faces:
        p = f.calc_center_median()
        if .94 < p.z < .9461 and abs(p.x)<.214 and abs(p.y)<.33 and f.normal.z>.25:
            for loop in f.loops:
                x,y,_ = loop.vert.co
                loop[uv].uv = (.526+.386*y, .386-.398*x)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()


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
    ('AmberJar', .19, 512), ('LabPapers', .304, 1024), ('LabBasin', .28, 1024),
    ('GuardCCTV', 1.32, 2048), ('GuardRoster', 1.22, 1024), ('GuardDesk', .765, 1024),
    ('GuardSwitcher', .47, 1024), ('GuardFan', .42, 512), ('GuardRadio', .29, 512),
    ('GuardKeys', .96, 1024), ('GuardTape', .26, 512), ('GuardClock', .36, 512),
    ('GuardFiles', .79, 512), ('GuardLog', .445, 1024),
    ('GuardPharmacy', .152, 512), ('GuardStorage', .155, 512), ('GuardInjection', .15, 512),
    ('PowerSlider', 2.382, 1024), ('PowerPad', .372, 1024), ('GuardHooks', .19, 1024),
    ('SqueakyDuck', .165, 1024), ('SqueakyPig', .147, 1024),
    ('SqueakyWhale', .126, 1024), ('SqueakyFrog', .143, 1024),
    ('SqueakyBunny', .179, 1024), ('SqueakyTurtle', .118, 1024)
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
    if name in {'LabPapers', 'GuardLog'}:
        obj.data.transform(Matrix.Rotation(-1.57079632679, 4, 'X'))
    obj.parent = None
    obj.matrix_world = Matrix.Identity(4)
    lo, hi = [Vector(f(v.co[a] for v in obj.data.vertices) for a in range(3))
              for f in (min, max)]
    origin = Vector(((lo.x+hi.x)/2, (lo.y+hi.y)/2, lo.z))
    # Horizontal office supplies are sized by their longest edge, rather than thickness.
    span = max(hi - lo) if name in {'CashLedger', 'AddingMachine', 'EnamelCup', 'ChartSorter', 'StampPad', 'ExamCouch', 'PanScale', 'LabPapers', 'LabBasin', 'GuardSwitcher', 'GuardTape', 'GuardLog'} else hi.z-lo.z
    obj.data.transform(Matrix.Scale(metres/span, 4) @ Matrix.Translation(-origin))
    # Fit the steel door skins inside the existing wall pockets and frame.
    if name == 'PowerSlider':
        size = (hi - lo) * (metres / span)
        obj.data.transform(Matrix.Diagonal((.784 / size.x, .133 / size.y, 1, 1)))
    if name == 'MedicineCart':
        reshelve(obj.data)
    obj.data.update()
    bpy.ops.export_scene.fbx(filepath=str(out / (name + '.fbx')), object_types={'MESH'},
                             bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
