"""All prototype 3D scenery and props are modeled here in Blender, exported to FBX."""
import bpy, math, os, random, json
from mathutils import Vector
ROOT='C:/Repos/hxrxra_game';OUT=ROOT+'/Assets/Game/Art/Environment';os.makedirs(OUT,exist_ok=True)
scene=bpy.data.scenes.new('Missing_Ponye0_Asset_Workshop');bpy.context.window.scene=scene
random.seed(1047)
def mat(name,col,metal=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*col,1);m.use_nodes=True
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');p.inputs['Base Color'].default_value=(*col,1);p.inputs['Roughness'].default_value=.85;p.inputs['Metallic'].default_value=metal;return m
mats={k:mat(k,c) for k,c in {'Plaster':(.28,.32,.31),'Concrete':(.15,.18,.20),'Wood':(.18,.09,.045),'Rust':(.26,.10,.055),'Steel':(.12,.17,.19),'Tile':(.32,.38,.37),'Paper':(.75,.69,.52),'Dark':(.025,.035,.045),'Red':(.4,.025,.035),'Bone':(.5,.48,.37),'Glass':(.08,.22,.26),'Glow':(.12,.72,.58),'Yellow':(.75,.48,.09)}.items()}
assets={}
def start(name):
    bpy.ops.object.select_all(action='DESELECT');assets[name]=[];return name
def cube(a,name,pos,size,material,bevel=0):
    # Positions use Unity's x/y-up/z-forward convention throughout this authoring script.
    x,y,z=pos;bpy.ops.mesh.primitive_cube_add(size=1,location=(x,-z,y));o=bpy.context.object;o.name=name;o.dimensions=(size[0],size[2],size[1]);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mats[material]);assets[a].append(o)
    if bevel:
        mod=o.modifiers.new('Worn edges','BEVEL');mod.width=bevel;mod.segments=1;bpy.ops.object.modifier_apply(modifier=mod.name)
    return o
def sphere(a,name,pos,scale,material):
    x,y,z=pos;bpy.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=8,location=(x,-z,y));o=bpy.context.object;o.name=name;o.scale=(scale[0],scale[2],scale[1]);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(mats[material]);assets[a].append(o);return o
def bar(a,name,p1,p2,r,material):
    p=Vector((p1[0],-p1[2],p1[1]));q=Vector((p2[0],-p2[2],p2[1]));d=q-p
    bpy.ops.mesh.primitive_cylinder_add(vertices=10,radius=r,depth=d.length,location=(p+q)/2);o=bpy.context.object;o.name=name;o.rotation_euler=d.to_track_quat('Z','Y').to_euler();o.data.materials.append(mats[material]);assets[a].append(o);return o
def export(a):
    bpy.ops.object.select_all(action='DESELECT')
    for o in assets[a]:o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=OUT+'/'+a+'.fbx',use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='AUTO')
    for o in assets[a]:o.hide_set(True)
a=start('FloorShell')
cube(a,'Foundation',(0,-.18,9),(14,.35,20),'Concrete')
cube(a,'Ceiling',(0,3.25,9),(14,.2,20),'Concrete')
for x in [-7,7]:cube(a,'OuterWall',(x,1.5,9),(.22,3.2,20),'Plaster')
for z in [-1,19]:cube(a,'EndWall',(0,1.5,z),(14,3.2,.22),'Plaster')
for x in [-1.8,1.8]:
    for z in [0,6,12,18]:cube(a,'CorridorWall',(x,1.5,z),(.18,3.2,2),'Plaster')
    for z in [3,9,15]:
        cube(a,'DoorLintel',(x,2.8,z),(.18,.65,4),'Plaster')
        for dz in [-1.55,1.55]:cube(a,'DoorJamb',(x,1.2,z+dz),(.24,2.4,.9),'Concrete')
for z in [6,12]:
    for x in [-4.4,4.4]:cube(a,'RoomDivider',(x,1.5,z),(5.2,3.2,.15),'Plaster')
for z in range(0,19,2):
    cube(a,'FloorJoint',(0,.002,z),(3.5,.012,.025),'Dark')
    for x in [-1.6,1.6]:cube(a,'Skirting',(x,.13,z),(.08,.22,1.9),'Concrete')
for z in [3,9,15]:
    cube(a,'LightHousing',(0,3.05,z),(1,.13,.3),'Steel')
    cube(a,'LightTube',(0,2.97,z),(.75,.04,.15),'Paper')
    for x in [-6.83,6.83]:
        cube(a,'WindowDark',(x,1.85,z),(.02,1.35,2.1),'Glass')
        for dz in [-1,0,1]:cube(a,'WindowBar',(x,1.85,z+dz),(.06,1.5,.04),'Steel')
for x in [-1.3,1.3]:bar(a,'CeilingPipe',(x,2.85,-.8),(x,2.85,18.8),.055,'Rust')
for i in range(42):
    x=random.uniform(-6.5,6.5);z=random.uniform(1,18)
    cube(a,'Debris',(x,.025,z),(random.uniform(.06,.3),.035,random.uniform(.08,.4)),random.choice(['Paper','Concrete','Wood']))
export(a)
a=start('Desk');cube(a,'Top',(0,.8,0),(1.5,.09,.7),'Wood',.025)
for x in [-.62,.62]:
    for z in [-.25,.25]:cube(a,'Leg',(x,.39,z),(.07,.78,.07),'Steel')
cube(a,'Drawer',(0,.64,0),(1.2,.2,.55),'Wood');export(a)
a=start('Chair');cube(a,'Seat',(0,.45,0),(.48,.07,.48),'Wood');cube(a,'Back',(0,.77,.23),(.48,.6,.055),'Wood')
for x in [-.19,.19]:
    for z in [-.19,.19]:cube(a,'Leg',(x,.22,z),(.045,.45,.045),'Steel')
export(a)
a=start('Locker');cube(a,'Cabinet',(0,.9,0),(.85,1.8,.45),'Steel',.025)
for x in [-.21,.21]:
    cube(a,'Door',(x,.9,-.235),(.4,1.72,.025),'Concrete');cube(a,'Handle',(x+.12,.95,-.27),(.025,.16,.04),'Rust')
    for y in [1.4,1.46,1.52]:cube(a,'Vent',(x,y,-.255),(.25,.018,.01),'Dark')
export(a)
a=start('FuseBox');cube(a,'Housing',(0,.0,0),(.75,.65,.18),'Steel',.02)
for x in [-.22,0,.22]:cube(a,'Switch',(x,0,-.13),(.1,.23,.08),'Red')
export(a)
a=start('Door');cube(a,'Slab',(0,1.1,0),(1.55,2.2,.12),'Wood',.02);cube(a,'Handle',(.55,1,-.1),(.18,.04,.06),'Steel');export(a)
a=start('Barricade')
for y in [.55,1.15,1.75]:
    o=cube(a,'Plank',(0,y,0),(2.4,.19,.1),'Wood',.015);o.rotation_euler.y=random.uniform(-.13,.13)
export(a)
a=start('Note');cube(a,'FoldedLetter',(0,0,0),(.24,.005,.32),'Paper')
for z in [-.1,-.06,-.02,.02,.06]:cube(a,'Ink',(0,.003,z),(.17,.002,.005),'Dark')
export(a)
a=start('Battery')
for x in [-.045,.045]:bar(a,'Cell',(x,0,0),(x,.12,0),.033,'Yellow');bar(a,'Cap',(x,.12,0),(x,.13,0),.022,'Steel')
export(a)
a=start('Flashlight');bar(a,'Handle',(0,0,0),(0,0,.22),.035,'Dark');bar(a,'Lamp',(0,0,.21),(0,0,.3),.065,'Steel');bar(a,'Lens',(0,0,.3),(0,0,.305),.053,'Paper');export(a)
a=start('Crowbar');bar(a,'Shaft',(0,0,0),(0,.55,0),.018,'Rust');bar(a,'Hook',(0,.55,0),(.09,.62,0),.018,'Rust');export(a)
a=start('BoltCutter')
for s in [-1,1]:bar(a,'Grip',(s*.08,0,0),(s*.025,.35,0),.02,'Red');bar(a,'Jaw',(s*.025,.35,0),(s*.06,.45,0),.028,'Steel')
export(a)
a=start('Recorder');cube(a,'Body',(0,.03,0),(.16,.06,.26),'Dark',.01);cube(a,'Display',(0,.064,.05),(.1,.005,.08),'Glow');export(a)
a=start('Guard')
cube(a,'Coat',(0,1.05,0),(.47,.7,.3),'Dark',.05);sphere(a,'Mask',(0,1.63,0),(.19,.26,.16),'Bone')
for x in [-.075,.075]:sphere(a,'EyeSocket',(x,1.67,.14),(.04,.065,.025),'Dark')
cube(a,'Mouth',(0,1.5,.155),(.12,.1,.02),'Dark')
for s in [-1,1]:
    bar(a,'Arm',(s*.25,1.35,0),(s*.39,.57,.08),.065,'Bone');sphere(a,'Hand',(s*.39,.54,.08),(.075,.13,.06),'Rust')
    bar(a,'Leg',(s*.13,.8,0),(s*.15,.12,0),.09,'Dark');cube(a,'Boot',(s*.15,.09,.06),(.21,.17,.33),'Steel')
export(a)
a=start('Boss')
sphere(a,'Torso',(0,1.8,0),(1,1.3,.65),'Dark');sphere(a,'Head',(0,3.2,0),(.55,.7,.45),'Bone')
for x in [-.22,.22]:sphere(a,'Eye',(x,3.3,.42),(.1,.15,.07),'Red')
cube(a,'Mouth',(0,2.96,.44),(.38,.25,.06),'Dark')
for s in [-1,1]:
    bar(a,'UpperArm',(s*.7,2.5,0),(s*1.8,1.8,.3),.2,'Bone');bar(a,'Forearm',(s*1.8,1.8,.3),(s*2.7,.65,1),.14,'Bone')
    for i in range(4):bar(a,'Finger',(s*2.7,.65,1),(s*(2.5+i*.14),.1,1.45),.04,'Bone')
export(a)
a=start('Stage')
cube(a,'Platform',(0,.2,0),(10,.4,5),'Wood')
for x in [-4.7,4.7]:cube(a,'Curtain',(x,2.6,0),(.6,4.7,1),'Red')
export(a)
# Leave the asset workshop visible and save editable sources outside Assets (no implicit .blend import).
for objects in assets.values():
    for o in objects:o.hide_set(False)
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Environment_Kit.blend')
print(json.dumps({a:len(obs) for a,obs in assets.items()}))

