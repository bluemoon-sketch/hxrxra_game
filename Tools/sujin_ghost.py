"""Bake a non-contact apparition using the Rodin Unity skeleton and mesh.
Run Blender in background mode with --python Tools/sujin_ghost.py.
"""
from pathlib import Path
from math import pi, sin, cos, tanh, radians, exp
from mathutils import Vector, Quaternion
import bpy
import bmesh
import shutil

root=Path(__file__).resolve().parents[1]
source=root/'ArtSource/Rodin/Sujin'
dest=root/'Assets/Game/Art/Hospital/Sujin'
dest.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.import_scene.fbx(filepath=str(source/'SujinRig.fbx'))
scene=bpy.context.scene
rig,=[obj for obj in scene.objects if obj.type=='ARMATURE']
skin,=[obj for obj in scene.objects if obj.type=='MESH']
assert skin.find_armature()==rig
assert all(v.groups for v in skin.data.vertices)
print('Rodin',len(rig.data.bones),'joints',len(skin.data.vertices),'weighted vertices')
# Preserve original idle take in Blender, export only the ghost loop.
rig.animation_data.action.use_fake_user=True
rig.animation_data_clear()
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.ops.object.select_all(action='DESELECT')
skin.select_set(True)
bpy.context.view_layer.objects.active=skin

def free_head():
    # Rodin fused the bob to the collar. Split just the throat loop and tuck
    # both edges inside one another so a half-turn cannot wind up the skin.
    mesh=bmesh.new()
    mesh.from_mesh(skin.data)
    cut=bmesh.ops.bisect_plane(mesh,geom=list(mesh.verts)+list(mesh.edges)+list(mesh.faces),
        plane_co=(0,0,1.538),plane_no=(0,0,1),dist=1e-6)
    edges={e for e in cut['geom_cut'] if isinstance(e,bmesh.types.BMEdge)}
    rim=set()
    todo=[max(edges,key=lambda e:sum(v.co.y for v in e.verts))]
    while todo:
        edge=todo.pop()
        if edge in rim:continue
        rim.add(edge)
        todo.extend(e for v in edge.verts for e in v.link_edges if e in edges and e not in rim)
    assert all(sum(e in rim for e in v.link_edges)==2 for e in rim for v in e.verts)
    bmesh.ops.split_edges(mesh,edges=list(rim))
    head=set()
    todo=[max(mesh.verts,key=lambda v:v.co.z)]
    while todo:
        v=todo.pop()
        if v in head:continue
        head.add(v)
        todo.extend(e.other_vert(v) for e in v.link_edges if e.other_vert(v) not in head)
    assert 4000<len(head)<6000 and min(v.co.z for v in head)>1.52
    # Include disconnected hair detail above the cut.
    head.update(v for v in mesh.verts if v.co.z>1.53801)
    joint=set()
    for upper in (False,True):
        loop=[e for e in mesh.edges if e.is_boundary and (e.verts[0] in head)==upper
              and all(abs(v.co.z-1.538)<.00001 for v in e.verts)]
        assert len(loop)==len(rim),(len(loop),len(rim))
        origin=Vector((.005,.023,1.538))
        # A short, inset underside keeps the chin clear of the throat at full tilt.
        profile=((.63,.004),(.56,.005),(.35,.002)) if upper else ((.82,.008),(.78,.028),(.38,.009))
        for scale,dz in profile:
            strip=bmesh.ops.extrude_edge_only(mesh,edges=loop)['geom']
            ring={v for v in strip if isinstance(v,bmesh.types.BMVert)}
            joint.update(ring)
            if upper:head.update(ring)
            for v in ring:
                v.co.x=origin.x+(v.co.x-origin.x)*scale
                v.co.y=origin.y+(v.co.y-origin.y)*scale
                v.co.z+=-dz if upper else dz
            loop=[e for e in strip if isinstance(e,bmesh.types.BMEdge) and all(v in ring for v in e.verts)]
        bmesh.ops.holes_fill(mesh,edges=loop)
    assert all(e.is_manifold for e in mesh.edges if any(v in joint for v in e.verts))
    weights=mesh.verts.layers.deform.active
    skull=skin.vertex_groups['Head'].index
    neck=skin.vertex_groups['Neck'].index
    # The shader uses the original face coordinates, before sculpt and skinning.
    mesh.loops.layers.uv.new('Portrait')
    mesh.loops.layers.uv.new('Depth')
    portrait=mesh.loops.layers.uv['Portrait']
    depth=mesh.loops.layers.uv['Depth']
    for v in mesh.verts:
        x,y,z=v.co
        for corner in v.link_loops:
            corner[portrait].uv=(x,z-1.6)
            # Separate ranges identify the two disconnected shells for validation.
            corner[depth].uv=(-y,2*float(v in head)+float(v in joint))
        blend=v[weights]
        if v not in head:
            if skull in blend:del blend[skull]
            if v in joint:
                blend.clear()
                blend[neck]=1
            continue
        blend.clear()
        blend[skull]=1
        # Hollow the sockets and cheeks. Draw down one side of the jaw while
        # retaining the original nose, hairline and characteristic wide grin.
        if y>-.05 or z>1.75:continue
        def falloff(cx,cz,rx,rz):
            return exp(-((x-cx)/rx)**2-((z-cz)/rz)**2)
        face=min(1,(-y-.05)/.043)
        side=1 if x>.009 else -1
        socket=falloff(.009+side*.045,1.683,.032,.021)
        cheek=falloff(.009+side*.059,1.631,.022,.026)
        corner=falloff(.009+side*.051,1.614,.022,.017)
        jaw=falloff(.003,1.569,.043,.046)
        v.co.y+=face*(.009*socket+.006*cheek+.004*corner)
        v.co.x+=face*(side*.006*corner-.003*jaw)
        v.co.z+=face*((.005+.002*side)*corner-.014*jaw)
    # Scale the whole rigid shell about its hinge after storing portrait UVs.
    # This keeps the cap, hair and facial details aligned without changing the take.
    pivot=rig.data.bones['Head'].head_local
    for v in head:
        v.co=pivot+(v.co-pivot)*.765
    mesh.normal_update()
    mesh.to_mesh(skin.data)
    mesh.free()
    skin.data.uv_layers.active_index=0

free_head()
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4)
bpy.ops.object.vertex_group_normalize_all(lock_active=False)
assert all(0<len(v.groups)<=4 and abs(sum(g.weight for g in v.groups)-1)<.0001 for v in skin.data.vertices)
scene.frame_start=1;scene.frame_end=181;scene.render.fps=30
for frame in range(1,182,2):
    scene.frame_set(frame)
    t=(frame-1)*pi/90
    snap=.5*(tanh(21*(t-2.5))-tanh(3*(t-4.2)))
    recoil=sin(17*(t-2.61))*max(0,1-abs(t-2.73)*4)
    def rotate(name,x=0,y=0,z=0):
        p=rig.pose.bones[name]
        rest=p.bone.matrix_local.to_quaternion()
        p.rotation_mode='QUATERNION'
        p.rotation_quaternion=rest.inverted()@Quaternion((0,0,1),radians(z))@Quaternion((0,1,0),radians(y))@Quaternion((1,0,0),radians(x))@rest
        p.keyframe_insert(data_path='rotation_quaternion')
    hip=rig.pose.bones['Hips']
    hip.location=hip.bone.matrix_local.to_quaternion().inverted()@Vector((.012*sin(t),.01*sin(2*t),.08+.025*cos(2*t)))
    hip.keyframe_insert(data_path='location')
    rotate('Spine',4+sin(t),2*sin(t),-3)
    rotate('Chest',3+1.5*sin(2*t),-2,5+3*sin(t))
    rotate('UpperChest',2,-1,-2)
    rotate('Neck',-2,3+snap*8,-4)
    rotate('Head',2-13*snap+2*cos(t*2),-13+27*snap+sin(3*t)+3*recoil,9-12*snap)
    rotate('Jaw',1.2+4*snap+cos(2*t))
    for s,side in [(1,'Left'),(-1,'Right')]:
        rotate(side+'UpperArm',-6+s*4+2*sin(t),s*(25+2*cos(t)),s*3)
        rotate(side+'LowerArm',-9+2*sin(2*t+s),s*8)
        rotate(side+'Hand',-5*sin(2*t),s*8,s*7)
        rotate(side+'UpperLeg',-5+s*3+2*cos(t),s*2)
        rotate(side+'LowerLeg',11+s*4+2*sin(t+s))
        rotate(side+'Foot',18+5*sin(t*2+s))
        for j,digit in enumerate(['Index','Middle','Ring','Pinky','Thumb']):
            for part in ['Proximal','Intermediate','Distal']:
                rotate(side+digit+part,0,s*(4+3*sin(2*t+j)+3*snap))
rig.animation_data.action.name='Sujin_Hover'
scene.frame_set(1)
rig.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/SujinGhost.blend'),compress=True)
skin.data.materials.clear()
bpy.ops.export_scene.fbx(filepath=str(dest/'SujinGhost.fbx'),use_selection=True,
    object_types={'ARMATURE','MESH'},add_leaf_bones=False,axis_forward='-Z',axis_up='Y',
    bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=.12)
for filename in ('SujinColor.png','SujinNormal.png'):
    shutil.copyfile(source/filename,dest/filename)

