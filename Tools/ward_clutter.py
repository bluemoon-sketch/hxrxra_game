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


# Width, depth in metres. Atlas pairs are in shelf order, front on the left.
cartons = {
    'RxDencol': (.151, .061), 'RxBear': (.149, .046), 'Rx12': (.177, .045),
    'Rx17': (.198, .051), 'RxGalaxy': (.167, .054), 'RxGold': (.203, .085),
    'RxMaid': (.155, .043), 'RxTeeth': (.184, .062), 'RxPremium': (.15, .073),
    'RxVita': (.142, .066),
}


def finish_carton(mesh, name, height):
    """Straighten the scanned panels and unwrap each side of the existing Rodin mesh."""
    import bmesh
    width, depth = cartons[name]
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.000001)
    if name == 'RxTeeth':
        # The bottom 5% is a wider display plinth, not part of the carton.
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z <= .05*height], context='VERTS')
    if name == 'Rx17':
        # Compress the raised artwork in front of the actual panel.
        panel = .5*min(v.co.y for v in bm.verts)
        for v in bm.verts:
            if v.co.y < panel:
                v.co.y = panel + .01*(v.co.y-panel)
    lo, hi = [Vector(fn(v.co[i] for v in bm.verts) for i in range(3)) for fn in (min, max)]
    for v in bm.verts:
        for i, target in enumerate((width, depth, height)):
            x = 2*(v.co[i]-lo[i])/(hi[i]-lo[i])-1
            # Ease out the warped planes without losing the folded edges.
            if abs(x) > .89:
                x = (1 if x > 0 else -1) * (.985 + .015*(abs(x)-.89)/.11)
            v.co[i] = x*target/2
        v.co.z += height/2
    # Remove folded-in faces and vinyl relief so the box print is continuous.
    for edge in list(bm.edges):
        bm.edges.remove(edge)
    hull = bmesh.ops.convex_hull(bm, input=list(bm.verts), use_existing_faces=False)
    discard = [v for v in bm.verts if not v.link_faces or v in hull['geom_interior']]
    bmesh.ops.delete(bm, geom=discard, context='VERTS')
    bm.normal_update()
    # Reject scan artefacts that would taper a face when viewed edge-on.
    for x in (-width/2, width/2):
        for y in (-depth/2, depth/2):
            for z in (0, height):
                corner = Vector((x, y, z))
                assert min((v.co-corner).length for v in bm.verts) < .0015, (name, corner)
    row = .5 if list(cartons).index(name) % 2 == 0 else 0
    uv = bm.loops.layers.uv.active
    # Centres and heights in pixels on the 768x512 back print (top-left origin).
    # Fit the motif to the physical panel instead of stretching a whole strip.
    flap_prints = {
        'RxTeeth': ((136, 443, 118), (545, 70, 115)),
        'Rx17': ((383, 451, 99), (435, 68, 96)),
    }
    for f in bm.faces:
        axis = max(range(3), key=lambda i: abs(f.normal[i]))
        for loop in f.loops:
            x, y, z = loop.vert.co
            u, v = .5-x/width, z/height
            back = axis != 1 or f.normal.y < 0
            if axis == 1:
                if back:
                    u = 1-u
            elif name in flap_prints:
                if axis == 0:
                    cx, cy, h = flap_prints[name][0]
                    dx, dy = height/2-z, y if f.normal.x > 0 else -y
                else:
                    cx, cy, h = flap_prints[name][1]
                    dx, dy = -x, y if f.normal.z > 0 else -y
                loop[uv].uv = (.5+(cx+dx*h/depth)/1536, row+.5-(cy+dy*h/depth)/1024)
                continue
            elif axis == 0:
                end = .725 if name == 'RxMaid' else .98
                u = .022 + (end-.022)*(1-v)
                v = .103 + (.15 if f.normal.x>0 else -.15)*y/depth
            else:
                u = .019 + .962*u
                v = .872 + .193*y/depth
            loop[uv].uv = ((.505 if back else .005) + .49*u, row+.005+.49*v)
    assert all(e.is_manifold for e in bm.edges), name
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    mesh.set_sharp_from_angle(angle=.64)
    mesh.normals_split_custom_set([mesh.polygons[f.index].normal for f in mesh.polygons for _ in f.loop_indices])


out = Path.cwd() / 'Assets/Game/Resources/WardClutter/Models'
out.mkdir(parents=True, exist_ok=True)
# WardProp loads the FBX by name. Its material references the texture by GUID.
textures = Path.cwd() / 'Assets/Game/Art/WardClutter/Textures'
textures.mkdir(parents=True, exist_ok=True)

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
    ('SqueakyBunny', .179, 1024), ('SqueakyTurtle', .118, 1024),
    ('LinenShelves', 2.12, 2048), ('LinenQuilts', 1.94, 2048),
    ('LinenHamper', 1.05, 1024), ('LinenBasket', .71, 1024), ('LinenSack', .85, 1024),
    ('LinenBundle', .54, 1024), ('LinenTable', .85, 1024), ('LinenTowels', .34, 1024),
    ('LinenRolls', .39, 1024), ('LinenHanger', 1.84, 1024),
    ('RxCounter', 1.04, 2048),
    ('RxShelves', 2.12, 1024),
    ('RxDisplay', 1.27, 1024),
    ('RxGlass', 2.03, 1024),
    ('RxDencol', 0.157, 512),
    ('RxBear', 0.109, 512),
    ('Rx03', 0.182, 512),
    ('Rx04', 0.126, 512),
    ('Rx05', 0.149, 512),
    ('Rx06', 0.204, 512),
    ('Rx07', 0.164, 512),
    ('Rx08', 0.185, 512),
    ('Rx09', 0.066, 512),
    ('Rx10', 0.154, 512),
    ('Rx11', 0.144, 512),
    ('Rx12', 0.115, 512),
    ('Rx13', 0.167, 512),
    ('Rx14', 0.126, 512),
    ('Rx15', 0.14, 512),
    ('Rx16', 0.107, 512),
    ('Rx17', 0.14, 512),
    ('Rx18', 0.168, 512),
    ('Rx19', 0.151, 512),
    ('Rx20', 0.16, 512),
    ('RxGalaxy', 0.108, 512),
    ('RxGold', 0.126, 512),
    ('RxMaid', 0.093, 512),
    ('RxTeeth', 0.126, 512),
    ('RxPremium', 0.15, 512),
    ('RxVita', 0.138, 512),
]:
    if selection and name not in selection:
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    source = 'RxPremium' if name == 'RxVita' else name
    bpy.ops.import_scene.gltf(filepath=str(Path.cwd() / 'ArtSource/Rodin' / (source + '.glb')))
    obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if name not in cartons:
        diffuse = next(n.image for n in obj.active_material.node_tree.nodes
                       if n.type == 'TEX_IMAGE' and n.image.colorspace_settings.name == 'sRGB')
        diffuse.scale(resolution, resolution)
        diffuse.filepath_raw = str(textures / (name + '.png'))
        diffuse.file_format = 'PNG'
        diffuse.save()
    obj.data.materials.clear()
    obj.name = obj.data.name = name
    obj.data.transform(obj.matrix_world)
    if name in {'LabPapers', 'GuardLog'}:
        obj.data.transform(Matrix.Rotation(-1.57079632679, 4, 'X'))
    elif name == 'RxCounter':
        obj.data.transform(Matrix.Rotation(-1.57079632679, 4, 'Z'))
    elif name in {'LinenShelves', 'LinenQuilts', 'RxShelves', 'RxDisplay', 'RxGlass'}:
        # Turn the open shelves towards the aisle (Unity -Z).
        obj.data.transform(Matrix.Rotation(3.14159265359, 4, 'Z'))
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
    # Restore straight institutional shelf and worktop proportions in the Rodin imports.
    footprints = {'LinenShelves': (1.54, .61), 'LinenQuilts': (1.49, .67),
                  'LinenTable': (1.78, .78), 'LinenHamper': (1.05, .71),
                  'LinenHanger': (1.56, .71),
                  'RxCounter': (3.04, .785), 'RxShelves': (1.7, .47),
                  'RxGlass': (1.12, .48), 'RxDisplay': (1.65, .59)}
    if name in cartons:
        finish_carton(obj.data, name, metres)
    if name in footprints:
        width, depth = footprints[name]
        size = (hi - lo) * (metres / span)
        obj.data.transform(Matrix.Diagonal((width / size.x, depth / size.y, 1, 1)))
    if name in {'LinenBasket', 'LinenBundle', 'LinenSack', 'LinenHamper'}:
        # Weld UV seams before relaxing angular facets in the rumpled fabric.
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
        bm.normal_update()
        hem = {'LinenBasket': .38, 'LinenBundle': .025, 'LinenSack': .05, 'LinenHamper': .86}
        cloth = [v for v in bm.verts if v.co.z > hem[name] and v.is_manifold
                 and all(e.calc_face_angle(0) < 1.25 for e in v.link_edges)]
        if name == 'LinenHamper':
            # The green towel continues down the short end of the cart.
            cloth += [v for v in bm.verts if .43 < v.co.z <= .86 and abs(v.co.x) > .413
                      and abs(v.co.y) < .245 and v.is_manifold]
        for _ in range(3):
            bmesh.ops.smooth_vert(bm, verts=cloth, factor=.38, use_axis_x=True,
                                  use_axis_y=True, use_axis_z=True)
        bm.normal_update()
        bm.to_mesh(obj.data)
        bm.free()
        if obj.data.has_custom_normals:
            bpy.context.view_layer.objects.active = obj
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        if name == 'LinenHamper':
            # Keep the metal tubes round where the canvas folds over the handle.
            bpy.context.view_layer.objects.active = obj
            sub = obj.modifiers.new('Soften folded hem', 'SUBSURF')
            sub.levels = 1
            bpy.ops.object.modifier_apply(modifier=sub.name)
    if name == 'MedicineCart':
        reshelve(obj.data)
    obj.data.update()
    bpy.ops.export_scene.fbx(filepath=str(out / (name + '.fbx')), object_types={'MESH'},
                             bake_anim=False, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
