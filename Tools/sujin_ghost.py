"""Bake a non-contact apparition using the Rodin Unity skeleton and mesh.
Run Blender in background mode with --python Tools/sujin_ghost.py.
"""
from pathlib import Path
from math import pi, sin, cos, tanh, radians
from mathutils import Vector, Quaternion
import bpy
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

