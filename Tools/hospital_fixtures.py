"""Normalize the Rodin props once in Blender. FBX looks towards -Z in Unity."""
import bpy,math,numpy as np
from mathutils import Vector,Matrix
root='C:/Repos/hxrxra_game/'
out=root+'Assets/Game/Art/Hospital/'
def load(n):
    s=bpy.data.scenes.get('Fixture_'+n)
    if not s or not s.objects:
        s=s or bpy.data.scenes.new('Fixture_'+n)
        bpy.context.window.scene=s
        bpy.ops.import_scene.gltf(filepath=root+'ArtSource/Rodin/'+n+'.glb')
    bpy.context.window.scene=s
    return s,next(o for o in s.objects if o.type=='MESH')
dims=dict(Washbasin=(.929,.568,.625),Toilet=(.461,.737,.847),Urinal=(.409,.347,.76),DrugShelf=(2.026,.735,2.27),WardSign=(2.021,.068,.44),Soap=(.154,.135,.283),LobbyBench=(2.42,.598,.887))
# Telephone.fbx shares the fitted rotary base and handset atlas with ReceptionPhone.
# Do not overwrite either part of the set with the original unsplit scan.
dims.update(Reception=(3.024,.788,1.054),Terminal=(.508,.559,.483),Files=(1.67,.54,2.11),OfficeSeat=(.565,.565,.976),WallDoor=(.93,.117,2.325),EntryFrame=(3.045,.167,2.54))
dims.update(Privacy=(.532,.062,.974),Sash=(2.84,.161,1.48),WashPanel=(2.065,.066,2.078),Waste=(.315,.315,.521),
            PharmacyCounter=(2.425,.667,1.047),Compound=(2.12,.73,1.393),PharmaCase=(1.18,.524,2.037),SignCase=(8.52,.274,1.39),Portico=(8.57,3.42,3.861),Cladding=(3.545,.115,1.127),
            Stall=(.923,.101,1.84),Desk=(1.93,.884,.841),RecordsCart=(.842,.452,.981),MainDoor=(1.434,.19,2.32))
dims.update(WardTorch=(.052,.052,.181),TallUrinal=(.419,.445,1.315),ScreenPanel=(2.065,.066,2.078),ClinicLeaf=(.93,.117,2.325),Marquee=(8.52,.271,1.39),PortalLeaf=(1.434,.19,2.32),MenPlate=(.361,.042,.361),WomenPlate=(.361,.042,.361),TwinLight=(1.39,.36,.115),ServicePipe=(.187,2.092,.442),IntakeHeader=(1.77,.076,.531),HideLocker=(.912,.774,2.08),
 WardBed=(1.069,2.167,1.11),Drape=(2.79,.145,2.165),IVStand=(.48,.48,2.05),
 DoctorDesk=(1.76,.857,.788),DoctorPC=(.593,.629,.495),BreakTable=(1.66,.776,.823),VisitorSeat=(.553,.54,.859),
 Roster=(2.23,.104,1.17),Distribution=(.95,.78,2.318),SupplyRack=(2.081,.766,2.227),LabUnit=(.943,.912,1.431),
 StepsDoor=(1.271,.142,2.435),ExitCase=(.826,.115,.354),FusePanel=(1.189,.231,.814),FuseBase=(.125,.093,.264),Cartridge=(.039,.039,.182),
 Generator=(1.402,1.876,1.217),SupplyCrate=(1.036,1.016,1.112),LinenCart=(.708,.697,1.725),PryIron=(.127,.035,.679),Shears=(.168,.053,.531))
dims.update(FallenRecords=(2.16,1.195,1.052),FoldingScreen=(2.916,1.03,1.876))
for j,width in enumerate([.216,.33,.43,.16,.32,.36,.117,.165,.283,.193,.219,.139,.118,.219,.327,.377,.172,.493,.136,.123],1):
    dims['Remnant%02d'%j]=(width,)*3
for n,extent in dims.items():
    if n not in globals().get('only',dims):continue
    if not __import__('os').path.isfile(root+'ArtSource/Rodin/'+n+'.glb'):continue
    s,o=load("BluePlate" if n=="MenPlate" else n)
    m=o.data.materials[0]
    pts=np.array([o.matrix_world@v.co for v in o.data.vertices])
    low=pts.min(0);high=pts.max(0)
    p=(pts-low)/(high-low)-.5
    if n=='TwinLight':p=p[:,[0,2,1]]*np.array([1,-1,1])
    if n.startswith('Remnant'):
        # Set the shortest extent vertical and place the broad face on the floor.
        if (high-low).argmin()==0:pts=pts[:,[2,1,0]]*[-1,1,1]
        elif (high-low).argmin()==1:pts=pts[:,[0,2,1]]*[1,-1,1]
        size=np.ptp(pts,axis=0)
        p=(pts-pts.min(0))/size-.5
        extent=size*extent[0]/size.max()
    # Canonicalize Blender front -Y into Unity -Z. Unit origin on the floor.
    if globals().get('bake',True):
        obj=o.copy();obj.data=o.data.copy();s.collection.objects.link(obj)
        obj.parent=None;obj.matrix_world=Matrix.Identity(4)
        for i,v in enumerate(obj.data.vertices):
            x,y,z=p[i];v.co=(-x*extent[0],-y*extent[1],(z+.5)*extent[2])
        if n=='HideLocker':
            import bmesh
            bm=bmesh.new();bm.from_mesh(obj.data)
            for axis,h in ((1,.286),(0,-.401),(0,.399),(2,.12),(2,2.012)):
                pt=Vector();pt[axis]=h;normal=Vector();normal[axis]=1
                bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=pt,plane_no=normal,dist=.000001)
            def leaf(f):
                x,y,z=f.calc_center_median()
                return -.401<x<.399 and .12<z<2.012 and y>.286
            door=bm.copy()
            bmesh.ops.delete(bm,geom=[f for f in bm.faces if leaf(f)],context='FACES')
            bmesh.ops.delete(door,geom=[f for f in door.faces if not leaf(f)],context='FACES')
            bm.to_mesh(obj.data);bm.free()
            lid=obj.copy();lid.data=obj.data.copy();s.collection.objects.link(lid)
            door.to_mesh(lid.data);door.free()
            import runpy
            runpy.run_path(root+'Tools/hospital_refit.py')['face_normals'](lid.data,1,.37025)
            mod=lid.modifiers.new('Steel return','SOLIDIFY');mod.thickness=.003
            bpy.ops.object.select_all(action='DESELECT');lid.select_set(True);bpy.context.view_layer.objects.active=lid
            bpy.ops.export_scene.fbx(filepath=out+'LockerLeaf.fbx',use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')
            bpy.data.objects.remove(lid,do_unlink=True)
        if n.startswith('Remnant'):
            dec=obj.modifiers.new('Floor LOD','DECIMATE');dec.ratio=.118
        if n=='Portico':
            # Match the landing to the road collider without changing the canopy.
            for v in obj.data.vertices:
                h=v.co.z
                v.co.z=h*.48 if h<.13 else .0624+(h-.13)*(extent[2]-.0624)/(extent[2]-.13)
            # The Rodin slab extended through the drains and intersected the planting beds.
            # Clip only the base, retaining the canopy and the four supporting columns.
            import bmesh
            bm=bmesh.new();bm.from_mesh(obj.data)
            def cut_base(point,axis):
                base=[v for v in bm.verts if v.co.z<.18]
                geom=base+list({e for v in base for e in v.link_edges})+list({f for v in base for f in v.link_faces})
                bmesh.ops.bisect_plane(bm,geom=geom,plane_co=point,plane_no=axis,dist=.000001)
            cut_base((0,0,.077),(0,0,1))
            for x in (-2.8,2.8):cut_base((x,0,0),(1,0,0))
            for y in (-.82,1.68):cut_base((0,y,0),(0,1,0))
            def off_path(f):
                x,y,h=f.calc_center_median()
                return h<.077 and (abs(x)>2.8 or y<-.82 or y>1.68 or h<.041)
            bmesh.ops.delete(bm,geom=[f for f in bm.faces if off_path(f)],context='FACES')
            # Seat the exposed column ends in the soil, level the old paving above the asphalt.
            for v in bm.verts:
                if abs(v.co.z-.077)<.00001:v.co.z=.02
                elif v.co.z<.077:v.co.z=.063
            uv=bm.loops.layers.uv.active
            obj.data.materials.append(bpy.data.materials.get('EntryGranite') or bpy.data.materials.new('EntryGranite'))
            for f in bm.faces:
                if abs(f.calc_center_median().x)<2.81 and f.calc_center_median().z<.075:
                    f.material_index=1
                    for loop in f.loops:
                        x,y,_=loop.vert.co
                        loop[uv].uv=(.5-x/5.6,(1.68-y)/2.5)
            bm.to_mesh(obj.data);bm.free()
        if n=='PortalLeaf':
            # Mirror handle to the free edge. Preserve the closer and the hinge plates.
            for v in obj.data.vertices:
                v.co.x*=-1
                if v.co.x>.46 and .96<v.co.z<1.38 and v.co.y>.02:v.co.z+=.028
            obj.data.flip_normals()
        if n=='MainDoor':
            # Cut away the opaque generated glazing on both sides, keeping the pull.
            import bmesh
            bm=bmesh.new();bm.from_mesh(obj.data)
            for point,normal in [((.576,0,0),(1,0,0)),((-.542,0,0),(1,0,0)),((0,0,.116),(0,0,1)),((0,0,2.197),(0,0,1))]:
                bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=point,plane_no=normal,dist=.000001)
            def pane(f):
                x,y,z=f.calc_center_median()
                return -.542<x<.576 and .116<z<2.197 and y<.040
            bmesh.ops.delete(bm,geom=[f for f in bm.faces if pane(f)],context='FACES')
            bm.to_mesh(obj.data);bm.free()
        if n=='EntryFrame':
            # Only the fixed exterior extrusion belongs to the wall.
            import bmesh
            bm=bmesh.new();bm.from_mesh(obj.data)
            for point,normal in [((0,0,2.466),(0,0,1)),((1.434,0,0),(1,0,0)),((-1.434,0,0),(-1,0,0))]:
                bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=point,plane_no=normal,dist=.000001)
            bmesh.ops.delete(bm,geom=[f for f in bm.faces if abs(f.calc_center_median().x)<1.434 and f.calc_center_median().z<2.466],context='FACES')
            bm.to_mesh(obj.data);bm.free()
        if n in ('WomenPlate','MenPlate','Compound','DrugShelf','IVStand','Waste'):
            import runpy
            runpy.run_path(root+'Tools/hospital_refit.py')['fixture'](n,obj)
        obj.data.update()
        image=next(t for t in m.node_tree.nodes if t.type=='TEX_IMAGE').image
        image.filepath_raw=out+n+'.png';image.file_format='PNG';image.save()
        bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
        bpy.ops.export_scene.fbx(filepath=out+n+'.fbx',use_selection=True,object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y')
        bpy.data.objects.remove(obj,do_unlink=True)
    print(n,len(o.data.vertices),np.round(high-low,2),np.round(p[p[:,2]>.25].mean(0),3),np.round(p[p[:,2]<-.25].mean(0),3),len(o.data.materials))
bpy.context.window.scene=bpy.data.scenes['Rodin_Game']
