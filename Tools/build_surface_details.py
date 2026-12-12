import bpy,numpy as np,os
ROOT='C:/Repos/hxrxra_game';out=ROOT+'/Assets/Game/Art/Textures';os.makedirs(out,exist_ok=True)
rng=np.random.default_rng(1047);n=512;y,x=np.mgrid[0:n,0:n]
for name in ['Plaster','Concrete','Wood','Steel']:
    noise=rng.random((n,n))*.1
    base=.78+noise+.06*np.sin(x*.07)*np.sin(y*.043)
    for i in range(40):
        cx,cy=rng.uniform(0,n,2);sx,sy=rng.uniform(5,70,2)
        base-=rng.uniform(.025,.18)*np.exp(-((x-cx)**2/sx**2+(y-cy)**2/sy**2))
    if name=='Wood':base-=.16*(np.sin(x*.4+.6*np.sin(y*.03))*.5+.5);base[:,::128]*=.45
    if name=='Concrete':base[np.mod(x,128)<2]*=.65;base[np.mod(y,128)<2]*=.65
    if name=='Steel':base-=.12*np.maximum(0,np.sin(x*.19+y*.005))
    rgb=np.stack([base,base*.97,base*.91,np.ones_like(base)],axis=-1).clip(0,1).astype(np.float32)
    img=bpy.data.images.new('Baked_'+name,width=n,height=n);img.pixels.foreach_set(rgb.ravel());img.filepath_raw=out+'/'+name+'.png';img.file_format='PNG';img.save()
# Doorway lettering is also authored as Blender meshes, not Unity-created geometry.
scene=bpy.data.scenes.new('Wayfinding_Workshop');bpy.context.window.scene=scene
font=bpy.data.fonts.load('C:/Windows/Fonts/malgun.ttf')
mat=bpy.data.materials.new('SignInk');mat.diffuse_color=(.72,.79,.7,1)
labels={'Office':'관리실','Power':'전기실','Lounge':'휴게실','Storage':'유실물실','Records':'기록실','Broadcast':'방송실','Exit':'계단  ↑','401':'401','402':'402'}
for key,text in labels.items():
    curve=bpy.data.curves.new('Lettering_'+key,'FONT');curve.body=text;curve.font=font;curve.size=.24;curve.align_x='CENTER';curve.extrude=.001
    o=bpy.data.objects.new('Sign_'+key,curve);scene.collection.objects.link(o);o.rotation_euler=(1.5707963,0,0);o.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH')
    bpy.ops.export_scene.fbx(filepath=ROOT+'/Assets/Game/Art/Environment/Sign_'+key+'.fbx',use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')
bpy.ops.wm.save_as_mainfile(filepath=ROOT+'/ArtSource/Surface_Details.blend')
print('Four procedural surface textures and nine mesh signs authored in Blender.')
