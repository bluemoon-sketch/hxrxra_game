using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Ponyeo;
public static class HaewolBuilder {
    const string Art="Assets/Game/Art/Hospital/", Dir="Assets/Game/Materials/Hospital/", Root="Assets/Scenes/Game/", Log="Logs/Hospital/";
    public const string Path=Root+"Haewol.unity";
    [Serializable] public class Box {public float[] center,size;}
    [Serializable] public class Room {public string name;public float x,z,tx,tz,ex,ez;}
    [Serializable] public class Lamp {public float x,y,z,power;public string color;}
    [Serializable] public class Door {public float x,z,width;public string axis;}
    [Serializable] public class Fixture {public string name;public float x,y,z,yaw,width,height,depth;}
    [Serializable] public class Layout {public Fixture[] fixtures;public Box[] boxes;public Lamp[] lights;public Room[] rooms;public Door[] doors;}
    [Serializable] public class Entry{public string key,hex;}
    [Serializable] public class Palette{public Entry[] entries;}
    static Dictionary<string,Material> materials=new();
    public static Layout Plan(int i)=>JsonUtility.FromJson<Layout>(File.ReadAllText(Art+"Ward"+(i+1)+".json"));
    static Vector3 V(float[] a)=>new(a[0],a[1],a[2]);
    static GameObject Node(string n, Transform parent=null){
        var o=new GameObject(n);o.transform.SetParent(parent,false);return o;
    }
    static Material Surface(string name, Color c, string map=null,float intensity=0,float opacity=1){
        string path=Dir+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        bool glow=intensity>0;
        var sh=Shader.Find(glow?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
        if(!m){m=new Material(sh);AssetDatabase.CreateAsset(m,path);}
        m.shader=sh;m.enableInstancing=true;
        if(glow)c*=intensity;
        c.a=opacity;m.SetColor("_BaseColor",c);m.SetFloat("_Cull",0);
        if(map!=null){
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(map);
            if(!t)throw new Exception("Missing "+map);
            m.SetTexture("_BaseMap",t);
        }
        if(!glow)m.SetFloat("_Smoothness",name=="HW_Nickel"?.58f:.185f);
        if(opacity<1){
            m.SetFloat("_Surface",1);m.SetFloat("_ZWrite",0);m.SetFloat("_SrcBlend",5);m.SetFloat("_DstBlend",10);
            m.SetOverrideTag("RenderType","Transparent");m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue=3000;m.SetShaderPassEnabled("ShadowCaster",false);
        }
        EditorUtility.SetDirty(m);materials[name]=m;return m;
    }
    static Texture2D RoadTexture(string n,bool color=false,bool normal=false){
        string path=Art+n+".png";
        var ti=(TextureImporter)AssetImporter.GetAtPath(path);
        var type=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        if(ti.npotScale!=TextureImporterNPOTScale.None||ti.maxTextureSize!=8192||ti.textureType!=type||ti.sRGBTexture!=color||ti.wrapMode!=TextureWrapMode.Clamp){
            ti.maxTextureSize=8192;ti.npotScale=TextureImporterNPOTScale.None;ti.wrapMode=TextureWrapMode.Clamp;
            ti.textureType=type;ti.sRGBTexture=color;ti.alphaSource=TextureImporterAlphaSource.FromInput;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static void PrepareDoorText(){
        var ink=Surface("DoorText",new Color(.74f,.78f,.79f),Art+"DoorText.png");
        ink.SetFloat("_SpecularHighlights",0);
        ink.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        ink.SetFloat("_Cull",(float)CullMode.Back);
        ink.SetFloat("_AlphaClip",1);
        ink.SetFloat("_Cutoff",.44f);
        ink.EnableKeyword("_ALPHATEST_ON");
        ink.SetOverrideTag("RenderType","TransparentCutout");
        ink.renderQueue=(int)RenderQueue.AlphaTest;
        ink.SetShaderPassEnabled("ShadowCaster",false);
    }
    static void Prepare(){
        Directory.CreateDirectory(Dir);Directory.CreateDirectory(Log);AssetDatabase.Refresh();materials.Clear();
        foreach(var e in JsonUtility.FromJson<Palette>(File.ReadAllText(Art+"Palette.json")).entries){
            ColorUtility.TryParseHtmlString("#"+e.hex,out var c);
            string n=e.key.Substring(3);
            var map=n switch{"Sea" or "Ivory" or "Linen" or "Curtain" or "Mattress" or "Teal" or "Loam" or "Stain"=>"Plaster","Plinth" or "Wet" or "Terrazzo"=>"Concrete","Oak" or "Bark"=>"Wood","Nickel" or "Skirt" or "Rusty"=>"Steel",_=>null};
            float glow=n switch{"Warm"=>3.4f,"Moon"=>2.65f,"Cross"=>1.1f,"Rain"=>.91f,"Lamp"=>.17f,"Window"=>.86f,_=>0};
            if(n=="Wet"){
                RoadTexture("BrokenRoad",true);
                var road=Surface(e.key,Color.white,Art+"BrokenRoad.png");
                road.SetFloat("_Metallic",0);road.SetFloat("_Smoothness",.98f);
                road.SetTexture("_BumpMap",RoadTexture("RoadNormal",false,true));
                road.SetFloat("_BumpScale",.85f);road.EnableKeyword("_NORMALMAP");
                road.SetTexture("_MetallicGlossMap",RoadTexture("RoadMoisture"));
                road.EnableKeyword("_METALLICSPECGLOSSMAP");EditorUtility.SetDirty(road);
                continue;
            }
            Surface(e.key,c,n is "Sea" or "Ivory" or "Loam" or "Teal"?Art+"Peeling.png":map==null?null:"Assets/Game/Art/Textures/"+map+".png",glow,n=="GlassDoor"?.31f:n=="Rain"?.285f:1);
        }
        var wardSkin=Resources.Load<Shader>("WardSkin");
        foreach(string n in names){
            var patient=Surface(n,Color.white,Art+n+".png");
            patient.shader=wardSkin;
            ActorShadingBake.Bind(patient,n);
        }
        foreach(string n in new[]{"Sanatorium","Wheelchair","Monitor"})Surface(n,Color.white,Art+n+".png");
        foreach(string n in new[]{"Tile","Storm","Sanatorium","ForestFloor"}){
            var path=Art+n+".png";
            var tex=(TextureImporter)AssetImporter.GetAtPath(path);
            tex.maxTextureSize=4096;tex.npotScale=TextureImporterNPOTScale.None;tex.anisoLevel=8;
            tex.textureCompression=TextureImporterCompression.CompressedHQ;tex.SaveAndReimport();
        }
        Surface("HW_Mud",new Color(.82f,.86f,.85f),Art+"ForestFloor.png").SetFloat("_Smoothness",.29f);
        Surface("HW_Pebble",new Color(.32f,.31f,.29f),Art+"Peeling.png");
        Surface("HW_Litter",new Color(.34f,.232f,.13f),Art+"ForestFloor.png");
        Surface("HW_Sign",new Color(.115f,.174f,.19f),Art+"AgedSign.png");
        Surface("HW_Plate",Color.white,Art+"CounterSigns.png").SetFloat("_Smoothness",.236f);
        foreach(string n in new[]{"Washbasin","Toilet","DrugShelf","Soap","LobbyBench","Reception","Files","OfficeSeat","Telephone","EntryFrame","Privacy","Sash","WashPanel","Waste","PharmacyCounter","Compound","PharmaCase","Portico","Cladding","Stall","RecordsCart"}){
            var fixture=Surface(n,n is "WashPanel" or "Stall"?new Color(.49f,.646f,.61f):n=="Cladding"?new Color(.76f,.802f,.77f):n=="LobbyBench"?new Color(.61f,.802f,.784f):Color.white,Art+n+".png");
            fixture.SetFloat("_Smoothness",n is "Toilet" or "Washbasin"?.39f:.176f);
        }
        foreach(string n in Plan(0).fixtures.Concat(Plan(2).fixtures).Select(x=>x.name).Concat(new[]{"ExitCase","PryIron","Shears","WardTorch","StepsDoor","PortalLeaf","ClinicLeaf","Marquee"}).Distinct()){
            if(materials.ContainsKey(n))continue;
            var tex=(TextureImporter)AssetImporter.GetAtPath(Art+n+".png");
            int cap=n=="Cartridge"?2048:n.StartsWith("Remnant")?512:1024;
            if(tex.maxTextureSize!=cap){tex.maxTextureSize=cap;tex.SaveAndReimport();}
            var m=Surface(n,n=="DoctorPC"?new Color(.81f,.828f,.93f):n=="HideLocker"?new Color(.54f,.62f,.64f):Color.white,Art+n+".png");
            m.SetFloat("_Smoothness",n=="PryIron"?.49f:.216f);
            if(n=="Cartridge"){
                m.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"CartridgeFinish.png"));
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness",1);
            }
            if(n is "WardTorch" or "PryIron" or "Shears"){
                var equipment=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/Art/Rodin/HororaEquipment.shader");
                if(!equipment)throw new InvalidOperationException("Missing Horora equipment shader");
                m.shader=equipment;
                // Match the rig's low ambient fill even when the room goes black.
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap",m.GetTexture("_BaseMap"));
                m.SetColor("_EmissionColor",new Color(.084f,.092f,.109f));
                m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
            }
        }
        materials["LockerLeaf"]=materials["HideLocker"];
        foreach(string n in new[]{"Chalk","WardStone"}){
            var wall=Surface("HW_"+n,n=="Chalk"?new Color(.80f,.807f,.762f):Color.white,Art+n+".png");
            wall.SetTexture("_BumpMap",RoadTexture(n+"N",false,true));
            wall.SetFloat("_BumpScale",.63f);wall.EnableKeyword("_NORMALMAP");
            wall.SetFloat("_Smoothness",n=="WardStone"?.282f:.14f);
        }
        var mirror=materials["HW_Reflect"];
        mirror.shader=Shader.Find("Horora/Silver");mirror.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Chalk.png"));
        foreach(var n in new[]{"GlassDoor","Window"}){
            var glass=Surface("HW_"+n,new Color(.17f,.27f,.29f),Art+"Chalk.png",0,n=="Window"?.135f:.175f);
            glass.shader=Shader.Find("Horora/RainGlass");
            glass.SetTexture("_Night",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Storm.png"));
            glass.SetFloat("_Wet",n=="Window"?1:0);
        }
        PrepareDoorText();
        Surface("HW_Letter",new Color(.75f,.725f,.62f),Art+"Peeling.png").SetTextureScale("_BaseMap",new Vector2(2.85f,2.85f));
        Surface("HW_Backlit",new Color(.012f,.675f,.35f),null,1.31f);
        Surface("HW_ExitPrint",new Color(.89f,1,.92f),null,2.24f);
        var ink=Surface("StrikeLight",Color.white,null,1,.87f);
        ink.shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
        ink.SetColor("_BaseColor",Color.white);ink.SetFloat("_Surface",1);ink.SetFloat("_Blend",2);
        ink.SetFloat("_SrcBlend",5);ink.SetFloat("_DstBlend",1);ink.SetFloat("_ZWrite",0);
        ink.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");ink.renderQueue=3001;
        Surface("HW_Drip",new Color(.091f,.15f,.15f));
        Surface("HW_Porcelain",new Color(.81f,.81f,.75f));
        Surface("HW_Seal",new Color(.72f,.12f,.12f));
        Surface("HW_Tile",new Color(.84f,.87f,.88f),Art+"Tile.png");
        Surface("HW_Gasket",new Color(.085f,.12f,.132f));
        Surface("HW_Oxide",new Color(.44f,.42f,.39f),Art+"Peeling.png");
        Surface("HW_Soffit",new Color(.6f,.62f,.62f),Art+"Peeling.png");
        Surface("HW_Dirty",new Color(.21f,.29f,.31f),Art+"Peeling.png");
        Surface("HW_Tube",new Color(.63f,.82f,.78f),null,.94f);
        Surface("HW_FaultA",new Color(1,.70f,.43f),null,3.4f);
        Surface("HW_FaultB",new Color(.78f,.86f,1),null,2.65f);
        foreach(string k in new[]{"Fern","Teal","Sea","Loam","Oak","Bark"}){
            Color tint=k switch{"Fern"=>new Color(.19f,.34f,.177f),"Teal"=>new Color(.112f,.23f,.15f),"Sea"=>new Color(.30f,.398f,.21f),"Bark"=>new Color(.27f,.23f,.197f),_=>new Color(.37f,.308f,.16f)};
            Surface("GroveHW_"+k,tint,k=="Bark"?"Assets/Game/Art/Textures/Wood.png":null);
        }
        Surface("HW_Sea",new Color(.64f,.817f,.8f),Art+"Enamel.png").SetTextureScale("_BaseMap",new Vector2(1,2.38f));
        void Age(string n,float kind){
            var m=materials[n];m.shader=Shader.Find("Horora/AgedPaint");
            m.SetTexture("_Weather",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Weather.png"));
            m.SetFloat("_Kind",kind);
        }
        Age("HW_Chalk",0);
        Age("Marquee",3);
        materials["Marquee"].SetTexture("_Weather",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"MarqueeFace.png"));
        Age("DrugShelf",4);
        foreach(string variant in new[]{"B","C","D"}){
            foreach(string family in new[]{"WardBed","LockerLeaf"}){
                string original=family=="WardBed"?family:"HideLocker";
                Surface(family+variant,materials[original].GetColor("_BaseColor"),Art+original+".png");
                Age(family+variant,4);
            }
        }
        materials["Marquee"].SetColor("_BaseColor",new Color(.91f,.94f,.92f));
        Age("HW_Seal",2);
        foreach(var name in new[]{"HW_Letter","HW_Porcelain"})Age(name,2);
        foreach(var name in new[]{"ScreenPanel","Stall","WashPanel","Privacy","ClinicLeaf","TallUrinal"})Age(name,1);
        var paints=new[]{new Color(0.84f,0.96f,0.94f),new Color(0.98f,0.956f,0.85f),new Color(0.78f,0.87f,0.77f),new Color(0.88f,0.915f,0.986f)};
        for(int variant=0;variant<paints.Length;variant++){
            string key="ClinicLeaf"+"BCDE"[variant];
            Surface(key,paints[variant],Art+"ClinicLeaf.png");
            Age(key,1);
        }
        AssetDatabase.SaveAssets();
    }
    static GameObject ArtModel(string n, Transform parent){
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+n+".fbx");
        if(!prefab)throw new Exception(n);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
        go.name=n;
        foreach(var r in go.GetComponentsInChildren<Renderer>()){
            string k=materials.ContainsKey(n)?n:n=="Rain"?"HW_Rain":"HW_"+r.name.Substring(n.Length+1).Split('.')[0];
            bool plant=n is "Elm" or "Ash" or "Sedge" or "Bracken" or "Hazel";
            r.sharedMaterial=materials[plant?"Grove"+k:k];
            if(plant||k=="HW_Mud"||k=="HW_Litter"){
                var mat=r.sharedMaterial;
                mat.SetFloat("_EnvironmentReflections",0);mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                mat.SetFloat("_SpecularHighlights",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            if(k is "HW_Rain" or "HW_GlassDoor" or "HW_Window" or "HW_Reflect")r.shadowCastingMode=ShadowCastingMode.Off;
        }
        return go;
    }
    static Transform Place(Transform parent,string name,Vector3 pos,float yaw,float size=1,Vector3 bounds=default,string model=null){
        var t=Node(name,parent).transform;t.localPosition=pos;t.localRotation=Quaternion.Euler(0,yaw,0);t.localScale=Vector3.one*size;
        ArtModel(model??name,t).name=name;
        if(bounds.sqrMagnitude>0){
            var box=t.gameObject.AddComponent<BoxCollider>();box.size=bounds;box.center=Vector3.up*bounds.y*.5f;
        }
        return t;
    }
    [Serializable] class Plant {public string name;public Vector3 position;public Quaternion rotation;public float scale;}
    [Serializable] class Grove {public Plant[] plants;}
    static void Grounds(Transform yard){
        var woods=Node("Roadside grove",yard).transform;
        ArtModel("Banks",yard);
        var grove=JsonUtility.FromJson<Grove>(File.ReadAllText("ArtSource/Hospital/Grove.json"));
        foreach(var plant in grove.plants)
            Place(woods,plant.name,plant.position,0,plant.scale).localRotation=plant.rotation;
    }
    static void Equipment(Transform f,int i,List<Transform> lockers){
        var plan=Plan(i);
        // Each sequence follows the fixed floor plan. A keeps the original Rodin mesh.
        string beds=new[]{"ABCDACBA","BCDACBDABCD","DBAC","CDBADCBADBC"}[i];
        string leaves=new[]{"ABCDBCADBCDABCDABC","CDABDACBACDBACDBAC","BDCADABCDBACBDACDB","DABCBDACABCDACBDCA"}[i];
        int bed=0,leaf=0;
        string Model(string family,char v)=>v=='A'?family:family+v;
        foreach(var item in plan.fixtures){
            string model=item.name=="WardBed"?Model(item.name,beds[bed++]):item.name;
            var fixture=Place(f,item.name,new Vector3(item.x,item.y,item.z),item.yaw,model:model);
            fixture.localScale=new Vector3(item.width,item.height,item.depth>0?item.depth:1);
            if(item.name=="HideLocker"){
                var hinge=Node("Hinge",fixture).transform;
                hinge.localPosition=new Vector3(-.399f,0,-.32f);
                Place(hinge,"LockerLeaf",-hinge.localPosition,0,model:Model("LockerLeaf",leaves[leaf++]));
                lockers.Add(fixture);
            }
        }
        // One finish per double door, in floor-plan order. Keep the hinge and collider unchanged.
        string clinicStyles=new[]{"BACCDABDECBEADBBEACDABDEEBC","CADDBBCADEACBCDDABEADCEEBCA","DBEECDBACDEBABEACBDCADCEBBA","ECBBDECAEBADCCEBDAECDBEACCD"}[i];
        int clinicIndex=0;
        foreach(var d in plan.doors){
            bool stall=d.axis=="stall",stairs=d.z<.2f||d.z>41.8f;
            if(d.z<.2f)continue;
            var door=Node(stall?"Cubicle":stairs?"Fire door":"Ward door",f).AddComponent<HospitalDoor>();
            door.transform.localPosition=new Vector3(d.x,stall?.154f:.026f,d.z);
            door.transform.localRotation=Quaternion.Euler(0,d.axis=="z"?90:0,0);
            door.span=d.width-(stall?.01f:.128f);
            door.stair=stairs?(i==0?1:-1):0;
            door.stall=stall;
            door.hinges=new Transform[stall?1:2];
            float w=door.span/door.hinges.Length;
            float h=stall?1.84f:2.37f;
            string model=stall?"Stall":stairs?"StepsDoor":"ClinicLeaf";
            string mesh=stall||stairs?model:Model(model,clinicStyles[clinicIndex++]);
            for(int j=0;j<door.hinges.Length;j++){
                int sign=j==0?1:-1;
                var pivot=Node("Door hinge",door.transform).transform;
                pivot.localPosition=Vector3.left*(sign*door.span*.5f);
                door.hinges[j]=pivot;
                var panel=Place(pivot,model,new Vector3(sign*w*.5f,0,0),0,model:mesh);
                panel.localScale=new Vector3(sign*(w-.006f)/(stairs?1.271f:stall?.923f:.93f),h/(stall?1.84f:stairs?2.435f:2.325f),1);
                var box=pivot.gameObject.AddComponent<BoxCollider>();
                box.size=new Vector3(w,h,.096f);box.center=new Vector3(sign*w*.5f,h*.5f,0);
            }
        }
        if(i==1){
            // Static landing only. Reuse the Rodin steel panels from the motor door.
            var landing=Node("Elevator 02F",f).transform;
            landing.localPosition=new Vector3(16,.026f,16.75f);
            landing.localRotation=Quaternion.Euler(0,90,0);
            var slider=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Resources/WardClutter/Models/PowerSlider.fbx");
            var steel=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Resources/WardClutter/PowerSlider.mat");
            for(int side=-1;side<=1;side+=2){
                var pivot=Node("Steel panel",landing).transform;
                pivot.localPosition=Vector3.right*(side*.518f);
                pivot.localScale=new Vector3(side*1.036f/.784f,1,1);
                var panel=(GameObject)PrefabUtility.InstantiatePrefab(slider,pivot);
                foreach(var r in panel.GetComponentsInChildren<Renderer>())r.sharedMaterial=steel;
            }
        }else{
            var chair=new Vector3(.78f,1,.98f);
            var monitor=new Vector3(.62f,1.44f,.55f);
            Place(f,"Wheelchair",new Vector3(-2.35f,0,4.8f),138,1,chair);
            Place(f,"Wheelchair",new Vector3(4,0,17.18f),-63,1,chair);
            Place(f,"Monitor",new Vector3(-12.28f,0,19.25f),44,1,monitor);
        }
        foreach(var r in f.GetComponentsInChildren<Renderer>()){
            r.gameObject.layer=11;
            if(r.sharedMaterial==materials["HW_Reflect"]){
                r.gameObject.layer=12;
                f.gameObject.AddComponent<WashroomMirror>().panes=r;
            }
        }
    }
    static Light LightAt(Transform p,Vector3 pos,Color c,float intensity,float range,LightType kind=LightType.Point){
        var l=Node("Light",p).AddComponent<Light>();l.transform.localPosition=pos;l.type=kind;l.color=c;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;return l;
    }
    static void Boxes(Transform p,Layout plan){
        var ob=Node("Collision",p);
        foreach(var b in plan.boxes){var box=ob.AddComponent<BoxCollider>();box.size=V(b.size);box.center=V(b.center);}
        foreach(var l in plan.lights)LightAt(p,new Vector3(l.x,l.y,l.z),new Color(.46f,.69f,.88f),l.power*.041f,5.8f);
    }
    static Camera View(){
        var o=Node("Main Camera");o.tag="MainCamera";o.AddComponent<AudioListener>();
        var c=o.AddComponent<Camera>();c.nearClipPlane=.044f;c.farClipPlane=98;c.fieldOfView=63;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.08f,.136f,.205f);
        return c;
    }
    static readonly string[] names=WardRig.Species;
    public static void ReceptionPhone(HospitalTour tour){
        var telephone=tour.floors[0].transform.Cast<Transform>().Single(t=>t.name=="Telephone"&&t.localPosition.y>1);
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"ReceptionPhone.fbx");
        var original=telephone.GetChild(0);
        var material=original.GetComponentInChildren<Renderer>().sharedMaterial;
        UnityEngine.Object.DestroyImmediate(original.gameObject);
        // Move the feet to the visitor side of the counter, within arm's reach.
        telephone.localPosition=new Vector3(3.699f,1.057f,8.744f);
        foreach(var part in model.GetComponentsInChildren<MeshFilter>()){
            var pivot=Node(part.name,telephone).transform;
            pivot.localPosition=part.transform.localPosition;
            var mesh=Node("Mesh",pivot).transform;
            // The receiver keeps its animated pivot. Only the counter phone uses the detailed base.
            bool cradle=part.name=="Cradle";
            var source=cradle?AssetDatabase.LoadAssetAtPath<GameObject>(Art+"ReceptionDial.fbx").GetComponentInChildren<MeshFilter>():part;
            mesh.localRotation=source.transform.localRotation;
            mesh.localScale=source.transform.localScale;
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            mesh.gameObject.AddComponent<MeshRenderer>().sharedMaterial=cradle?AssetDatabase.LoadAssetAtPath<Material>(Dir+"ReceptionDial.mat"):material;
        }
        tour.receiver=telephone.Find("Receiver");
        if(!tour.receiver||!telephone.Find("Cradle"))throw new Exception("Check ReceptionPhone.fbx");
        tour.phoneRing=telephone.gameObject.AddComponent<AudioSource>();
        tour.phoneRing.playOnAwake=false;tour.phoneRing.loop=true;
        tour.phoneRing.spatialBlend=.74f;tour.phoneRing.dopplerLevel=0;
        tour.phoneRing.rolloffMode=AudioRolloffMode.Linear;
        tour.phoneRing.minDistance=1;tour.phoneRing.maxDistance=16;
        tour.phoneLamp=LightAt(telephone,new Vector3(.19f,.56f,-.39f),new Color(.65f,.84f,1),1.25f,2.7f);
        tour.phoneLamp.enabled=false;
        tour.phoneCord=Node("Cord",telephone).AddComponent<LineRenderer>();
        tour.phoneCord.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Dir+"HW_Ink.mat");
        tour.phoneCord.widthMultiplier=.007f;tour.phoneCord.generateLightingData=true;
        tour.phoneCord.positionCount=24;tour.phoneCord.enabled=false;
    }
    public static void ReceptionMap(HospitalTour tour){
        var item=Node("Hospital guide",tour.floors[0].transform);
        item.transform.localPosition=tour.receiver.parent.localPosition+new Vector3(-.38f,.003f,.04f);
        item.transform.localRotation=Quaternion.Euler(0,9,0);
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"ReceptionMap.fbx");
        var paper=(GameObject)PrefabUtility.InstantiatePrefab(model,item.transform);
        paper.GetComponentInChildren<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Dir+"ReceptionMap.mat");
        var sparkle=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/PickupSparkle.prefab");
        tour.mapPickup=item;
        tour.mapSparkle=(GameObject)PrefabUtility.InstantiatePrefab(sparkle,item.transform);
        tour.mapSparkle.transform.localPosition=Vector3.up*.10f;
        tour.mapSparkle.SetActive(false);
    }
    public static void FirstFloorMonsters(HospitalTour tour){
        var floor=tour.floors[0].transform;
        var passage=floor.GetComponentsInChildren<HospitalDoor>().Single(d=>
            Vector3.Distance(d.transform.localPosition,new Vector3(10,.026f,39.30f))<.05f);
        passage.heldOpen=false;
        passage.Swing(0,1);
        EditorUtility.SetDirty(passage);
        Vector3 P(float x,float z)=>new(x,.012f,z);
        void PlaceMonster(string kind,Vector3 start,float yaw,params Vector3[] patrol){
            var existing=floor.Find(kind);
            var go=existing?existing.gameObject:WardRig.Spawn(kind,floor);
            var monster=go.GetComponent<WardMonster>();
            go.transform.SetPositionAndRotation(start,Quaternion.Euler(0,yaw,0));
            monster.tour=tour;
            monster.patrol=patrol;
            if(monster.voice is WardVoice.WardPatient or WardVoice.Crawler){
                go.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(monster);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }
        // Staff corridor turns south at each end, towards the two doorways.
        var west=P(-6.24f,32.16f);
        var east=P(6.24f,32.16f);
        PlaceMonster("WardPatient",P(-1.8f,32.16f),-90,
            west,P(west.x,26.57f),west,east,P(east.x,27.75f),east);
        PlaceMonster("Matron",P(1.22f,27.21f),26);
        PlaceMonster("Crawler",P(8.89f,3.30f),-90);
        // The storage link is locked. The Warden stays on the electrical-room side.
        float crossing=passage.transform.position.z;
        var power=P(6.58f,crossing);
        var link=P(8.52f,crossing);
        var start=P(power.x,36.93f);
        PlaceMonster("Warden",start,0,power,link,P(link.x,36.94f),link,power,start);
    }
    static GameObject Study(Transform parent,int i){
        var go=WardRig.Spawn(names[i],parent);
        go.transform.localPosition=new Vector3(new[]{-3.08f,-1.18f,.61f,3.05f}[i],0,0);
        go.transform.localRotation=Quaternion.Euler(0,180,0);
        var monster=go.GetComponent<WardMonster>();monster.showcase=true;
        PrefabUtility.RecordPrefabInstancePropertyModifications(monster);
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        return go;
    }
    static void Gallery(){
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var view=View();view.transform.position=new Vector3(.48f,1.77f,-9.35f);view.fieldOfView=37;view.backgroundColor=new Color(.035f,.048f,.063f);
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.18f,.22f,.26f);RenderSettings.fog=false;
        var root=Node("Ward studies");
        for(int i=0;i<4;i++){
            var go=Study(root.transform,i);
            LightAt(root.transform,go.transform.position+new Vector3(-.42f,2.46f,-1.63f),new Color(.84f,.9f,1),5,4);
            LightAt(root.transform,go.transform.position+new Vector3(.7f,1.36f,1),new Color(.59f,.83f,1),6,3);
        }
        EditorSceneManager.SaveScene(scene,Root+"WardStudies.unity");
        Capture(view,"Monsters",1480,830);
    }
    public static void Capture(Camera c,string n,int w=1152,int h=648){
        var rt=RenderTexture.GetTemporary(w,h,24);var old=RenderTexture.active;var ot=c.targetTexture;
        var img=new Texture2D(w,h,TextureFormat.RGB24,false);
        try{
            c.targetTexture=rt;c.Render();RenderTexture.active=rt;
            img.ReadPixels(new Rect(0,0,w,h),0,0);img.Apply();File.WriteAllBytes(Log+n+".png",img.EncodeToPNG());
        }finally{c.targetTexture=ot;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(img);}
    }
    [MenuItem("Horora/Hospital/Assemble")]
    public static void Build(){
        if(EditorApplication.isPlaying||EditorSceneManager.GetActiveScene().isDirty)throw new Exception("Save first");
        Prepare();WardRig.Generate();Gallery();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var tour=Node("명숙 종합병원").AddComponent<HospitalTour>();tour.floors=new GameObject[4];
        tour.opening=tour.gameObject.AddComponent<ArrivalDialogue>();
        string portrait=Art+"HororaExpressions.png";
        var ti=(TextureImporter)AssetImporter.GetAtPath(portrait);
        ti.npotScale=TextureImporterNPOTScale.None;ti.alphaIsTransparency=true;ti.maxTextureSize=4096;
        ti.wrapMode=TextureWrapMode.Clamp;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
        tour.opening.sheet=AssetDatabase.LoadAssetAtPath<Texture2D>(portrait);
        var shade=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"DialogueShade.asset");
        if(!shade){
            shade=new Texture2D(1,128,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<128;y++){
                float a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(27,127,y));
                shade.SetPixel(0,y,new Color(.018f,.027f,.064f,a*.97f));
            }
            shade.Apply();AssetDatabase.CreateAsset(shade,Art+"DialogueShade.asset");
        }
        tour.opening.BakePanel(shade);
        var port=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Portrait.mat");
        if(!port){port=new Material(Shader.Find("Horora/Portrait"));AssetDatabase.CreateAsset(port,Dir+"Portrait.mat");}
        tour.opening.canvas.GetComponentsInChildren<UnityEngine.UI.RawImage>(true).Single(im=>im.texture==tour.opening.sheet).material=port;
        AudioClip Sound(string n){
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Art+n+".wav");
            if(!clip)throw new Exception("Missing sound "+n);
            return clip;
        }
        tour.wind=Sound("PineRain");
        tour.swish=Sound("Swing");tour.blow=Sound("Impact");
        tour.weather=tour.gameObject.AddComponent<AudioSource>();tour.cues=tour.gameObject.AddComponent<AudioSource>();
        tour.outpatientPlan=AssetDatabase.LoadAssetAtPath<TextAsset>(Art+"Ward2.json");
        var lockers=new List<Transform>();
        for(int i=0;i<4;i++){
            var floor=Node("0"+(i+1)+"F");tour.floors[i]=floor;ArtModel("Ward"+(i+1),floor.transform);Boxes(floor.transform,Plan(i));Equipment(floor.transform,i,lockers);floor.SetActive(i==0);
        }
        tour.lockers=lockers.ToArray();
        ReceptionPhone(tour);
        ReceptionMap(tour);
        FirstFloorMonsters(tour);
        tour.doors=tour.floors.SelectMany(f=>f.GetComponentsInChildren<HospitalDoor>(true)).ToArray();
        tour.pauseArt=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Paused.png");
        tour.actionPlate=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"ActionPlate.png");
        tour.hidePrompt=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"HidePrompt.png");
        tour.grounds=Node("Grounds");var yard=tour.grounds.transform;
        var sky=AssetDatabase.LoadAssetAtPath<Material>(Dir+"Storm.mat");
        if(!sky){sky=new Material(Shader.Find("Skybox/Panoramic"));AssetDatabase.CreateAsset(sky,Dir+"Storm.mat");}
        sky.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Storm.png"));
        sky.SetFloat("_Exposure",.114f);sky.SetFloat("_Rotation",215);
        EditorUtility.SetDirty(sky);RenderSettings.skybox=sky;
        var outside=ArtModel("Yard",yard);ArtModel("Sanatorium",yard);Grounds(yard);
        Place(yard,"ExitCase",new Vector3(0,2.633f,.14f),180);
        LightAt(yard,new Vector3(0,2.78f,.38f),new Color(.09f,.94f,.41f),.198f,1.45f);
        Place(yard,"Portico",new Vector3(0,-.055f,-1.605f),0,1);
        // Keep the bottom flush with the canopy while giving the lettering more height.
        Place(yard,"Marquee",new Vector3(0,2.645f,-3.273f),0,1).localScale=new Vector3(1,1.48f,1);
        foreach(float side in new[]{-1,1}){
            Place(yard,"Cladding",new Vector3(side*2.51f,.002f,-.588f),0,1).localScale=new Vector3(.545f,2.421f,1);
            Place(yard,"Cladding",new Vector3(side*5.21f,.002f,-.455f),0,1).localScale=new Vector3(.998f,2.847f,1);
            Place(yard,"Cladding",new Vector3(side*8.685f,.002f,-.455f),0,1).localScale=new Vector3(.998f,2.847f,1);
        }
        foreach(float floorY in new[]{3.68f,7.325f,10.975f,14.584f})
            foreach(float x in new[]{-14.16f,-10.62f,-7.08f,-3.54f,0,3.54f,7.08f,10.62f,14.16f})
                Place(yard,"Cladding",new Vector3(x,floorY,-.376f),0,1);
        var jamb=Place(yard,"EntryFrame",new Vector3(0,.004f,-.807f),0,1);
        jamb.localScale=new Vector3(1.033f,.953f,.59f);
        Boxes(yard,JsonUtility.FromJson<Layout>(File.ReadAllText(Art+"Yard.json")));
        tour.leaves=new Transform[2];tour.rain=new Transform[6];
        var fringe=Node("Window gardens").transform;
        foreach(int side in new[]{-1,1}){
            var trees=new (string n,float x,float z,float size,int yaw)[]{
                ("Ash",20,1,.89f,43),("Hazel",18,4,.88f,84),("Elm",24,6,1.2f,13),("Ash",19,7.8f,.9f,47),
                ("Elm",22,12,1.13f,146),("Hazel",19,13,.92f,217),("Ash",25,15,1.3f,18),("Elm",19,19,.86f,87),
                ("Hazel",18,22,.86f,93),("Ash",24,23,1.27f,156),("Elm",21,26,.96f,133),("Ash",18,28,.79f,78),
                ("Elm",24,32,1.4f,199),("Hazel",19,34,1.24f,240),("Ash",21,37,1.1f,36),("Elm",25,40,1.3f,97)};
            foreach(var a in trees){
                float z=a.z+(side>0?.56f:0);
                Place(fringe,a.n,new Vector3(side*a.x,-.28f,z),a.yaw*side,a.size);
                Place(fringe,"Bracken",new Vector3(side*17.84f,-.17f,z),a.yaw,1.39f);
            }
            for(int j=0;j<2;j++){
                var rain=ArtModel("Rain",fringe).transform;
                rain.localScale=new Vector3(.46f,1,1.8f);rain.localPosition=new Vector3(side*22,j*11,51.8f);
                tour.rain[(side>0?4:2)+j]=rain;
            }
        }
        foreach(var r in fringe.GetComponentsInChildren<Renderer>())r.gameObject.layer=13;
        for(int i=0;i<2;i++){
            int sign=i*2-1;var hinge=Node("Pivot",yard).transform;
            hinge.localPosition=new Vector3(sign*1.441f,0,-.71f);
            var door=ArtModel("GlassLeaf",hinge);door.transform.localScale=new Vector3(-sign,1,1);tour.leaves[i]=hinge;
            ArtModel("DoorText",hinge).transform.localPosition=new Vector3(-sign*.713f,0,0);
            var frame=Place(hinge,"PortalLeaf",new Vector3(-sign*.717f,.036f,0),0,1);
            frame.localScale=new Vector3(-sign,1,1);
            var panel=hinge.gameObject.AddComponent<BoxCollider>();panel.center=new Vector3(-sign*.717f,1.196f,0);panel.size=new Vector3(1.434f,2.32f,.118f);
            tour.rain[i]=ArtModel("Rain",yard).transform;tour.rain[i].localPosition=Vector3.up*(i*11);
            foreach(float z in new[]{-4.2f,-13.2f,-23f}){
                if(i==0&&z==-4.2f)continue;
                var color=i==0?new Color(1,.639f,.28f):new Color(.5f,.766f,1);
                var pos=new Vector3(sign*2.43f,4.61f,z);
                var street=LightAt(yard,pos,color,z==-13.2f&&i==0?12:20,10,LightType.Spot);
                street.transform.rotation=Quaternion.LookRotation(new Vector3(-sign*.30f,-1,.08f));
                street.spotAngle=86;street.innerSpotAngle=37;street.shadows=LightShadows.Soft;
                var extra=new SerializedObject(street.GetUniversalAdditionalLightData());
                extra.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=1;
                extra.ApplyModifiedPropertiesWithoutUndo();
                street.shadowStrength=.75f;street.shadowBias=.04f;street.shadowNormalBias=.19f;
                var halo=LightAt(yard,pos-Vector3.up*.12f,color,.66f,2.7f);
                if(i==0&&z==-13.2f||i==1&&z==-4.2f){
                    var failure=street.gameObject.AddComponent<FailingLamp>();
                    failure.lens=outside.GetComponentsInChildren<Renderer>().Single(r=>r.sharedMaterial.name==(i==0?"HW_FaultA":"HW_FaultB"));
                    failure.pool=street;failure.halo=halo;failure.circuit=i;
                }
            }
        }
        var wash=LightAt(yard,new Vector3(-.52f,2.49f,-5.3f),new Color(.73f,.81f,1),2.45f,5.8f,LightType.Spot);
        wash.transform.rotation=Quaternion.LookRotation(new Vector3(.10f,.41f,1));wash.spotAngle=140;wash.innerSpotAngle=102;
        tour.canopy=LightAt(yard,new Vector3(0,3.04f,-1.77f),new Color(.56f,.87f,.91f),2.15f,4.5f);
        tour.blocker=Node("Glass collision",yard);var slab=tour.blocker.AddComponent<BoxCollider>();slab.center=new Vector3(0,1.4f,-.71f);slab.size=new Vector3(3.16f,2.8f,.14f);
        var moon=LightAt(yard,Vector3.zero,new Color(.52f,.71f,1),.015f,100,LightType.Directional);moon.transform.rotation=Quaternion.Euler(38,39,0);tour.moon=moon.gameObject;
        moon.cullingMask=~(1<<11);moon.shadows=LightShadows.Soft;moon.shadowStrength=.75f;
        var p=Node("Horora_Player");p.layer=9;var motor=p.AddComponent<CharacterController>();motor.height=1.65f;motor.center=new Vector3(0,.85f,0);motor.radius=.26f;motor.stepOffset=.31f;motor.skinWidth=.031f;
        var player=p.AddComponent<HororaPlayer>();tour.player=player;player.tour=tour;player.view=View();
        p.AddComponent<FootContact>().player=player;
        foreach(var floor in tour.floors){
            var mirror=floor.GetComponent<WashroomMirror>();
            mirror.source=player.view;
            mirror.reflection=Node("Washroom reflection",floor.transform).AddComponent<Camera>();
            mirror.reflection.enabled=false;
            mirror.reflection.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        }
        var data=player.view.GetUniversalAdditionalCameraData();
        data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
        var volume=Node("Night optics").AddComponent<Volume>();volume.isGlobal=true;volume.priority=10;
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Dir+"Night.asset");
        if(!profile){
            profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,Dir+"Night.asset");
        }
        T Effect<T>() where T:VolumeComponent {
            if(!profile.TryGet<T>(out var fx)){fx=profile.Add<T>();AssetDatabase.AddObjectToAsset(fx,profile);}
            EditorUtility.SetDirty(fx);return fx;
        }
        var bloom=Effect<Bloom>();bloom.threshold.Override(.79f);bloom.intensity.Override(.32f);bloom.scatter.Override(.84f);
        var edge=Effect<Vignette>();edge.intensity.Override(.24f);edge.smoothness.Override(.47f);
        volume.sharedProfile=profile;EditorUtility.SetDirty(profile);
        if(!HororaRodin.Install(player))throw new Exception("Missing Rodin");
        BindTools(player);
        p.transform.position=new Vector3(0,.025f,-15.8f);
        player.view.transform.SetPositionAndRotation(new Vector3(.45f,1.51f,-18.25f),Quaternion.Euler(-7,0,0));
        var beam=LightAt(null,new Vector3(-.218f,1.27f,-15.44f),new Color(1,.91f,.77f),10.5f,17,LightType.Spot);
        HororaPlayer.ConfigureHospitalBeam(beam);
        beam.shadows=LightShadows.Soft;beam.cullingMask=~(1<<9);player.flashlight=beam;
        RenderSettings.ambientMode=AmbientMode.Flat;tour.SetAtmosphere(false);
        EditorSceneManager.SaveScene(scene,Path);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Path,true)};
        AssetDatabase.SaveAssets();
        File.WriteAllText(Log+"assembly.txt",DateTime.Now+" Haewol built");
    }
    static void BindTools(HororaPlayer p){
        p.toolbelt=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Toolbelt.png");
        Transform Item(string name){
            var item=Place(p.transform,name,Vector3.zero,0);
            foreach(var t in item.GetComponentsInChildren<Transform>())t.gameObject.layer=9;
            item.gameObject.SetActive(false);return item;
        }
        p.crowbar=Item("PryIron");p.cutters=Item("Shears");
        var rig=p.visual.GetComponentsInChildren<Transform>();
        Transform B(string n)=>rig.Single(t=>t.name==n+".R");
        foreach(var part in p.visual.GetComponentsInChildren<Renderer>().Where(r=>r.name.StartsWith("Torch_")))part.enabled=false;
        var torch=Place(p.transform,"WardTorch",Vector3.zero,0);
        var beam=(p.torchAim.position-p.torchLens.position).normalized;
        torch.SetPositionAndRotation(p.torchLens.position-.181f*beam,Quaternion.FromToRotation(Vector3.up,beam));
        torch.SetParent(p.torchLens,true); // Preserve metres under the imported centimetre rig.
        p.torchParts=torch.GetComponentsInChildren<Renderer>();
        foreach(var part in p.torchParts){
            part.gameObject.layer=9;
            part.shadowCastingMode=ShadowCastingMode.Off;
        }
        p.leftShoulder=rig.Single(t=>t.name=="UpperArm.L");p.leftElbow=rig.Single(t=>t.name=="Forearm.L");
        Transform Left(string n)=>rig.Single(t=>t.name==n+".L");
        p.leftPalm=Left("Hand");p.leftIndex=Left("Index1");p.leftLittle=Left("Little1");
        p.leftFingers=new[]{"Index","Middle","Ring","Little"}.SelectMany(f=>new[]{Left(f+"1"),Left(f+"2")}).ToArray();
        p.rightPalm=B("Hand");p.knuckle=B("Index1");p.pinky=B("Little1");p.ankle=B("Foot");
        p.gripJoints=new[]{"Index","Middle","Ring","Little","Thumb"}.SelectMany(f=>new[]{B(f+"1"),B(f+"2")}).ToArray();
        var a=p.animationPlayer;
        a["Run"].clip.SampleAnimation(p.visual.gameObject,.15f);
        p.closedGrip=p.gripJoints.Select(t=>t.localRotation).ToArray();
        a["Idle"].clip.SampleAnimation(p.visual.gameObject,0);
        var trail=Node("Follow through",p.transform);trail.layer=9;
        var tfx=p.streak=trail.AddComponent<TrailRenderer>();
        tfx.emitting=false;tfx.time=.147f;tfx.minVertexDistance=.018f;tfx.widthMultiplier=.118f;
        tfx.widthCurve=new AnimationCurve(new Keyframe(0,.29f),new Keyframe(.22f,1),new Keyframe(1,0));
        tfx.startColor=new Color(1,.846f,.64f,.69f);tfx.endColor=new Color(.91f,.51f,.26f,0);
        tfx.sharedMaterial=materials["StrikeLight"];tfx.shadowCastingMode=ShadowCastingMode.Off;
        var strike=(TextureImporter)AssetImporter.GetAtPath(Art+"Strike.png");
        strike.textureType=TextureImporterType.Sprite;strike.spriteImportMode=SpriteImportMode.Single;
        strike.alphaIsTransparency=true;strike.spritePixelsPerUnit=1254;strike.SaveAndReimport();
        var spark=Node("Contact flash",p.transform);spark.layer=9;
        p.flash=spark.AddComponent<SpriteRenderer>();
        p.flash.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"Strike.png");
        p.flash.enabled=false;
    }
    [MenuItem("Horora/Hospital/Build Windows")]
    public static void Windows(){
        Directory.CreateDirectory("Builds/Haewol");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Path},locationPathName="Builds/Haewol/Horora.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        File.WriteAllText(Log+"windows.txt",DateTime.Now+" "+report.summary.result+" / errors="+report.summary.totalErrors+" bytes="+report.summary.totalSize);
    }
}
