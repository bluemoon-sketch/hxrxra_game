using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ponyeo;

public static class HororaCharacterUpgrade {
    public const string Path="Assets/Game/Art/CharacterV2/Horora_V2.fbx";
    static readonly string[] Names={"Idle","Walk","Run","Punch","Heavy","Dodge","Interact","Hit"};
    static string Name(string source)=>Names.FirstOrDefault(n=>source.EndsWith(n,StringComparison.OrdinalIgnoreCase))??source;
    [MenuItem("Horora/Character/Apply V2 Character Only")]
    public static void Apply(){
        if(EditorApplication.isPlaying)throw new Exception("Stop Play mode with Unity MCP before applying character changes.");
        ConfigureImport();
        var p=UnityEngine.Object.FindFirstObjectByType<HororaPlayer>();if(!p)throw new Exception("Open Adventure scene first.");
        Upgrade(p);
        EditorSceneManager.MarkSceneDirty(p.gameObject.scene);EditorSceneManager.SaveScene(p.gameObject.scene);
        AssetDatabase.SaveAssets();
    }
    public static void ConfigureImport(){
        AssetDatabase.Refresh();
        var importer=(ModelImporter)AssetImporter.GetAtPath(Path);importer.animationType=ModelImporterAnimationType.Legacy;importer.importAnimation=true;importer.materialImportMode=ModelImporterMaterialImportMode.None;
        var clips=importer.defaultClipAnimations.Where(c=>Names.Contains(Name(c.name))).ToArray();
        foreach(var c in clips){c.name=Name(c.name);c.loopTime=new[]{"Idle","Walk","Run"}.Contains(c.name);c.wrapMode=c.loopTime?WrapMode.Loop:WrapMode.Once;}
        importer.clipAnimations=clips;importer.SaveAndReimport();
    }
    public static void Upgrade(HororaPlayer p){
        var old=p.visual;
        var visual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Path));visual.name="Blender_Horora_V2";visual.transform.SetParent(p.transform,false);
        var face=AssetDatabase.LoadAssetAtPath<Material>("Assets/Horora/Materials/Horora.mat");
        var dark=Mat("Torch_V2_Dark",new Color(.035f,.045f,.05f));var lens=Mat("Torch_V2_Lens",new Color(.85f,.86f,.72f));
        foreach(var r in visual.GetComponentsInChildren<Renderer>()){
            var mat=r.name.StartsWith("Torch_")?(r.name.Contains("Lens")?lens:dark):face;
            r.sharedMaterials=Enumerable.Repeat(mat,r.sharedMaterials.Length).ToArray();r.gameObject.layer=9;
            if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;
        }
        var anim=visual.GetComponent<Animation>()??visual.AddComponent<Animation>();
        foreach(var c in AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__"))){string n=Name(c.name);anim.AddClip(c,n);anim[n].wrapMode=new[]{"Idle","Walk","Run"}.Contains(n)?WrapMode.Loop:WrapMode.Once;}
        anim.clip=anim.GetClip("Idle");anim.playAutomatically=true;
        if(!anim.clip)throw new Exception("Missing V2 Idle clip");
        anim.clip.SampleAnimation(visual,0);
        p.visual=visual.transform;p.animationPlayer=anim;p.walkSpeed=1.25f;
        p.torchLens=visual.GetComponentsInChildren<Transform>().Single(t=>t.name=="TorchLens");p.torchAim=visual.GetComponentsInChildren<Transform>().Single(t=>t.name=="TorchAim");
        if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
        Directory.CreateDirectory("Assets/Game/Prefabs");PrefabUtility.SaveAsPrefabAsset(visual,"Assets/Game/Prefabs/Horora_Character_V2.prefab");
        File.WriteAllText("Logs/character-v2-unity.txt","Clips: "+string.Join(", ",Names.Where(n=>anim[n]!=null))+"\nMeshes: "+string.Join(", ",visual.GetComponentsInChildren<SkinnedMeshRenderer>().Select(s=>s.name))+"\nLens: "+p.torchLens.position+"\nAim: "+p.torchAim.position);
        Debug.Log("V2 character applied; scene layout and progression preserved.");
    }
    static Material Mat(string name,Color color){string path="Assets/Game/Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.color=color;m.SetFloat("_Smoothness",.35f);return m;}
    [MenuItem("Horora/Character/Runtime Motion Check")]
    public static void RuntimeCheck(){
        if(!EditorApplication.isPlaying)throw new Exception("Enter Play mode first.");
        var g=AdventureGame.Instance;var p=g.player;g.SetPanel("");p.enabled=false;
        foreach(var e in g.enemies)e.enabled=false;
        var foot=p.visual.GetComponentsInChildren<Transform>().Single(t=>t.name=="Foot.L");
        var camera=p.view;camera.cullingMask=1<<9;camera.backgroundColor=new Color(.12f,.14f,.16f);camera.clearFlags=CameraClearFlags.SolidColor;RenderSettings.fog=false;
        camera.transform.position=p.transform.position+new Vector3(-1.4f,1.4f,-3.4f);camera.transform.LookAt(p.transform.position+Vector3.up*.95f);camera.fieldOfView=30;
        string[] clips={"Idle","Walk","Run"};int phase=0;double started=EditorApplication.timeSinceStartup;Vector3 initial=foot.position;float distance=0;
        var lines=new System.Collections.Generic.List<string>();p.Animate(clips[phase]);
        EditorApplication.CallbackFunction tick=null;tick=()=>{
            if(!EditorApplication.isPlaying){EditorApplication.update-=tick;return;}
            distance=Mathf.Max(distance,Vector3.Distance(initial,foot.position));
            if(EditorApplication.timeSinceStartup-started<1)return;
            var rt=new RenderTexture(640,800,24);var image=new Texture2D(640,800,TextureFormat.RGB24,false);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,640,800),0,0);image.Apply();File.WriteAllBytes("Logs/v2-runtime-"+clips[phase]+".png",image.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(image);
            lines.Add((phase==0||distance>.2f?"PASS ":"FAIL ")+clips[phase]+" runtime foot travel="+distance);
            phase++;if(phase==3){EditorApplication.update-=tick;File.WriteAllLines("Logs/character-v2-runtime.txt",lines);return;}
            p.Animate(clips[phase]);initial=foot.position;distance=0;started=EditorApplication.timeSinceStartup;
        };EditorApplication.update+=tick;
    }
    [MenuItem("Horora/Character/Validate V2")]
    public static void Validate(){
        var p=UnityEngine.Object.FindFirstObjectByType<HororaPlayer>();var lines=new System.Collections.Generic.List<string>();
        var skins=p.visual.GetComponentsInChildren<SkinnedMeshRenderer>();
        var locks=skins.Where(s=>s.name.StartsWith("Horora_Back_")||s.name.StartsWith("Horora_Side_")||s.name.StartsWith("Horora_Front_")).ToArray();
        if(locks.Length!=7)throw new Exception("Expected seven separate hair meshes.");
        foreach(var s in locks){
            string key=s.name.Substring("Horora_".Length);
            foreach(var w in s.sharedMesh.boneWeights){
                int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] weights={w.weight0,w.weight1,w.weight2,w.weight3};
                for(int i=0;i<4;i++)if(weights[i]>1e-5f){string n=s.bones[ids[i]].name;if(n!="Head"&&!n.StartsWith("Hair_"+key+"_"))throw new Exception(s.name+" has foreign influence "+n);}
            }
            lines.Add("PASS exclusive skin ownership: "+s.name);
        }
        var heights=new System.Collections.Generic.Dictionary<string,float>();
        foreach(var s in skins)lines.Add("SKIN "+s.name+" scale="+s.transform.lossyScale+" mesh="+s.sharedMesh.bounds.size+" root="+s.rootBone.lossyScale);
        var foot=p.visual.GetComponentsInChildren<Transform>().Single(t=>t.name=="Foot.L");
        foreach(string name in Names){
            var clip=p.animationPlayer.GetClip(name);if(!clip)throw new Exception("Missing "+name);
            Vector3 firstFoot=Vector3.zero;float travel=0;
            for(int i=0;i<9;i++){
                clip.SampleAnimation(p.visual.gameObject,clip.length*i/8f);
                if(i==0)firstFoot=foot.position;else travel=Mathf.Max(travel,Vector3.Distance(firstFoot,foot.position));
                var beam=(p.torchAim.position-p.torchLens.position).normalized;
                if(Vector3.Dot(beam,p.transform.forward)<.8f)throw new Exception("Flashlight points away in "+name);
                foreach(var s in locks){var mesh=new Mesh();s.BakeMesh(mesh);var points=mesh.vertices.Select(v=>s.transform.TransformPoint(v)).ToArray();UnityEngine.Object.DestroyImmediate(mesh);
                    float height=points.Max(v=>v.y)-points.Min(v=>v.y);
                    if(!heights.ContainsKey(s.name))heights[s.name]=height;
                    float ratio=height/heights[s.name];
                    if(ratio<.75f||ratio>1.3f)throw new Exception("Hair collapsed/stretched in "+name+": "+s.name+" ratio="+ratio);
                }
            }
            if((name=="Walk"||name=="Run")&&travel<.2f)throw new Exception("Gait has no foot motion: "+name);
            lines.Add("PASS sampled motion and flashlight: "+name+" (9 phases); foot excursion="+travel);
        }
        p.animationPlayer.GetClip("Idle").SampleAnimation(p.visual.gameObject,0);
        File.WriteAllLines("Logs/character-v2-unity-validation.txt",lines);Debug.Log("V2 validation passed: seven locks, eight clips, 72 sampled poses.");
    }
    [MenuItem("Horora/Character/Capture V2 Contact Sheet")]
    public static void Capture(){
        if(EditorApplication.isPlaying)throw new Exception("Capture in edit mode.");
        var p=UnityEngine.Object.FindFirstObjectByType<HororaPlayer>();var camera=Camera.main;var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;float savedFov=camera.fieldOfView;
        int savedMask=camera.cullingMask;bool savedFog=RenderSettings.fog;var savedColor=camera.backgroundColor;var savedClear=camera.clearFlags;
        camera.cullingMask=1<<9;RenderSettings.fog=false;camera.backgroundColor=new Color(.12f,.14f,.16f);camera.clearFlags=CameraClearFlags.SolidColor;
        string[] clips={"Idle","Walk","Run"};var image=new Texture2D(1800,1000,TextureFormat.RGB24,false);
        var rt=new RenderTexture(600,500,24);camera.targetTexture=rt;camera.fieldOfView=30;
        bool animEnabled=p.animationPlayer.enabled;p.animationPlayer.enabled=false;
        int frame=0;EditorApplication.CallbackFunction step=null;
        step=()=>{
            int row=frame/9,col=(frame/3)%3;
            var clip=p.animationPlayer.GetClip(clips[col]);clip.SampleAnimation(p.visual.gameObject,clip.length*(col==0?0:.25f));
            camera.transform.position=p.transform.position+new Vector3(row==0?2:-1.4f,1.4f,row==0?3.4f:-3.4f);camera.transform.LookAt(p.transform.position+Vector3.up*.95f);
            if(frame%3==2){
            camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,600,500),col*600,(1-row)*500);
            }
            frame++;EditorApplication.QueuePlayerLoopUpdate();
            if(frame<18)return;
            EditorApplication.update-=step;
        image.Apply();File.WriteAllBytes("Logs/character-v2-unity-contact.png",image.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=null;camera.transform.SetPositionAndRotation(savedPosition,savedRotation);camera.fieldOfView=savedFov;
        p.animationPlayer.GetClip("Idle").SampleAnimation(p.visual.gameObject,0);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
        camera.cullingMask=savedMask;RenderSettings.fog=savedFog;camera.backgroundColor=savedColor;camera.clearFlags=savedClear;
        p.animationPlayer.enabled=animEnabled;
        };EditorApplication.update+=step;
    }
}
