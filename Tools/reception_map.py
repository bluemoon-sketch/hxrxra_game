"""Prepare the Rodin ReceptionMap model as folded paper for the 03 counter."""
from pathlib import Path
import bpy
from math import exp, sin, pi
from mathutils import Vector, Matrix

root=Path(__file__).resolve().parents[1]
out=root/'Assets/Game/Art/Hospital'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root/'ArtSource/Rodin/ReceptionMap.glb'))
paper=next(obj for obj in bpy.context.scene.objects if obj.type=='MESH')
paper.data.transform(paper.matrix_world)
paper.matrix_world=Matrix.Identity(4)
paper.name='Hospital Guide'
points=[v.co.copy() for v in paper.data.vertices]
low=Vector(map(min,zip(*points)))
high=Vector(map(max,zip(*points)))
# Rodin painted the plan on -Y. Face it upward with the header away from the player.
for v in paper.data.vertices:
    x,y,z=((v.co[i]-low[i])/(high[i]-low[i]) for i in range(3))
    folds=.0034*(1-abs(2*x-1))+.004*exp(-((z-.51)/.12)**2)
    curl=.008*max(0,1-4*(x+z))**2+.005*max(0,1-5*(2-x-z))**2
    v.co=((.5-x)*.266,(.5-z)*.294,.0028*(1-y)+folds+curl)
paper.data.update()
image=next(n.image for n in paper.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE' and n.image.colorspace_settings.name=='sRGB')
image.filepath_raw=str(out/'ReceptionMap.png')
image.file_format='PNG'
image.save()
bpy.ops.object.select_all(action='DESELECT')
paper.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(out/'ReceptionMap.fbx'),use_selection=True,
                         object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')
