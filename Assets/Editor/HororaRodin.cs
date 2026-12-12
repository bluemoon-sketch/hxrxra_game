using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Ponyeo;

public static class HororaRodin {
    const string Folder = "Assets/Game/Art/Rodin/";
    public const string Model = Folder + "Horora_Twins.fbx";
    const string Prefab = "Assets/Game/Prefabs/Horora_Twins.prefab";
    static readonly string[] Clips = { "Idle","Walk","Run","Punch","Heavy","Dodge","Interact","Hit","Jump","Leap","Land","Load","Crouch","Sneak","ArcIn","ArcOut","ArcDown","FlyKick","Stow" };
    static string ShortName(string n) => Clips.FirstOrDefault(s => n.EndsWith(s, StringComparison.OrdinalIgnoreCase));

    [MenuItem("Horora/Character/Prepare Rodin Twins")]
    public static void Prepare(){
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode only");
        var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType=ModelImporterAnimationType.Legacy;
        importer.importAnimation=true;
        importer.animationCompression=ModelImporterAnimationCompression.Off;
        importer.materialImportMode=ModelImporterMaterialImportMode.None;
        var takes=importer.defaultClipAnimations.Where(c=>ShortName(c.name)!=null).ToArray();
        foreach(var c in takes){
            c.name=ShortName(c.name);
            c.loopTime=c.name is "Idle" or "Walk" or "Run" or "Crouch" or "Sneak";
            c.wrapMode=c.loopTime?WrapMode.Loop:WrapMode.Once;
        }
        importer.clipAnimations=takes;
        importer.SaveAndReimport();
        var tex=(TextureImporter)AssetImporter.GetAtPath(Folder+"Horora_Color.png");
        tex.maxTextureSize=4096;tex.textureCompression=TextureImporterCompression.Uncompressed;
        tex.sRGBTexture=true;tex.mipMapsPreserveCoverage=false;tex.SaveAndReimport();
        var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Horora.mat");
        if(!mat){
            mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Horora/Materials/Horora.mat"));
            AssetDatabase.CreateAsset(mat,Folder+"Horora.mat");
        }
        var characterShader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"HororaCharacter.shader");
        if(!characterShader)throw new InvalidOperationException("Missing Horora character shader");
        mat.shader=characterShader;
        var color=AssetDatabase.LoadAssetAtPath<Texture2D>(tex.assetPath);
        mat.mainTexture=color;mat.SetTexture("_BaseMap",color);mat.SetTexture("_MainTex",color);
        EditorUtility.SetDirty(mat);
        Material Detail(string name){
            var path=Folder+"Horora_"+name;
            var ti=(TextureImporter)AssetImporter.GetAtPath(path+".png");
            ti.npotScale=TextureImporterNPOTScale.None;ti.maxTextureSize=2048;
            ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
            var result=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");
            if(!result){result=new Material(mat);AssetDatabase.CreateAsset(result,path+".mat");}
            result.shader=characterShader;
            var image=AssetDatabase.LoadAssetAtPath<Texture2D>(ti.assetPath);
            result.mainTexture=image;result.SetTexture("_BaseMap",image);result.SetTexture("_MainTex",image);EditorUtility.SetDirty(result);
            return result;
        }
        var face=Detail("Face");var locks=Detail("Locks");var tailor=Detail("Tailor");
        var visual=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        try {
            visual.name="Horora_Twins";
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>()){
                skin.gameObject.layer=9;skin.updateWhenOffscreen=true;
                if(skin.name.StartsWith("Torch_"))skin.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Torch_V2_"+(skin.name.Contains("Lens")?"Lens":"Dark")+".mat");
                else if(skin.name.StartsWith("Skin_"))skin.sharedMaterial=tailor;
                else skin.sharedMaterials=new[]{mat,skin.name.StartsWith("Tail_")?locks:face};
            }
            var anim=visual.GetComponent<Animation>()??visual.AddComponent<Animation>();
            anim.cullingType=AnimationCullingType.AlwaysAnimate;
            var clips=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
            foreach(var n in Clips)anim.AddClip(clips.Single(c=>c.name==n),n);
            anim.clip=anim.GetClip("Idle");anim.playAutomatically=true;anim.clip.SampleAnimation(visual,0);
            if(!PrefabUtility.SaveAsPrefabAsset(visual,Prefab))throw new Exception("Could not save character prefab");
            AssetDatabase.SaveAssets();
            File.WriteAllLines("Logs/rodin-import.txt", clips.Select(c=>c.name+" "+c.length));
        } finally {UnityEngine.Object.DestroyImmediate(visual);}
    }
    public static bool Install(HororaPlayer p){
        var template=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        if(!template)return false;
        var visual=(GameObject)PrefabUtility.InstantiatePrefab(template,p.transform);
        var bones=visual.GetComponentsInChildren<Transform>();
        var lens=bones.Single(b=>b.name=="TorchLens");var aim=bones.Single(b=>b.name=="TorchAim");
        if(p.visual)UnityEngine.Object.DestroyImmediate(p.visual.gameObject);
        p.visual=visual.transform;p.animationPlayer=visual.GetComponent<Animation>();p.torchLens=lens;p.torchAim=aim;
        return true;
    }
    [MenuItem("Horora/Character/Review Rodin Twins")]
    public static void Review(){
        var visual=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        var cam=new GameObject("Review camera").AddComponent<Camera>();
        var rt=new RenderTexture(512,704,24);
        var sheet=new Texture2D(1536,1408,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;bool fog=RenderSettings.fog;
        var skins=visual.GetComponentsInChildren<SkinnedMeshRenderer>();
        var baked=skins.Select(s=>new Mesh()).ToArray();
        var copies=skins.Select(s=>new GameObject("Preview",typeof(MeshFilter),typeof(MeshRenderer))).ToArray();
        try{
            RenderSettings.fog=false;
            cam.targetTexture=rt;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.13f,.145f,.18f);
            cam.cullingMask=1<<30;cam.orthographic=true;cam.orthographicSize=.91f;
            var anim=visual.GetComponent<Animation>();anim.enabled=false;
            var bones=visual.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var log=new System.Collections.Generic.List<string>();
            foreach(var s in skins.Where(s=>s.name.StartsWith("Tail_"))){
                var names=s.bones.Select(t=>t.name).ToArray();
                var prefix="Hair_"+s.name.Last();
                foreach(var w in s.sharedMesh.boneWeights){
                    void Check(int i,float weight){if(weight>0&&names[i]!="Head"&&!names[i].StartsWith(prefix))throw new Exception("Foreign bone "+names[i]);}
                    Check(w.boneIndex0,w.weight0);Check(w.boneIndex1,w.weight1);Check(w.boneIndex2,w.weight2);Check(w.boneIndex3,w.weight3);
                }
                log.Add("PASS "+s.name+" exclusive weights");
            }
            if(log.Count!=2)throw new Exception("Missing ponytail");
            foreach(string n in Clips){
                var clip=anim.GetClip(n);
                float travel=0,extension=0;Vector3 start=Vector3.zero;
                for(int i=0;i<=16;i++){
                    clip.SampleAnimation(visual,clip.length*i/16);
                    var foot=bones["Foot.L"].position;
                    if(i==0)start=foot;
                    travel=Mathf.Max(travel,Vector3.Distance(start,foot));
                    extension=Mathf.Max(extension,bones["Hand.R"].position.z);
                    var beam=bones["TorchAim"].position-bones["TorchLens"].position;
                    if(beam.normalized.z<.96f)throw new Exception("Beam "+n);
                    foreach(var side in new[]{"L","R"}){
                        var length=Vector3.Distance(bones["Hair_"+side+"1"].position,bones["Hair_"+side+"5"].position);
                        if(length<.58f||length>.69f)throw new Exception("Collapsed tail "+n);
                    }
                }
                if((n=="Run"||n=="Walk")&&travel<.35f)throw new Exception("Stationary gait "+n);
                if((n=="Punch"||n=="Heavy")&&extension<.42f)throw new Exception("Short strike "+n);
                log.Add("PASS "+n+" 17 phases, foot excursion "+travel+", hand reach "+extension);
            }
            for(int col=0;col<3;col++){
                var clip=anim.GetClip(Clips[col]);clip.SampleAnimation(visual,col==0?0:clip.length*(col==1?.06f:.26f));
                for(int i=0;i<skins.Length;i++){
                    var skin=skins[i];var go=copies[i];go.layer=30;
                    skin.BakeMesh(baked[i],false);
                    go.GetComponent<MeshFilter>().sharedMesh=baked[i];go.GetComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                    go.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);
                    go.transform.localScale=Vector3.one;
                    if(col==0)log.Add(skin.name+" "+baked[i].bounds+" "+skin.sharedMesh.subMeshCount);
                }
                for(int row=0;row<2;row++){
                    cam.transform.position=new Vector3(col==0?0:row==0?2.6f:-1.5f,row==0?1.1f:1.75f,row==0?4:-4);
                    cam.transform.LookAt(Vector3.up*.82f);cam.Render();RenderTexture.active=rt;
                    sheet.ReadPixels(new Rect(0,0,512,704),col*512,(1-row)*704);
                }
            }
            sheet.Apply();File.WriteAllBytes("Logs/rodin-unity.png",sheet.EncodeToPNG());File.WriteAllLines("Logs/rodin-check.txt",log);
        }finally{
            RenderSettings.fog=fog;RenderTexture.active=prev;cam.targetTexture=null;
            foreach(var o in copies)UnityEngine.Object.DestroyImmediate(o);
            foreach(var m in baked)UnityEngine.Object.DestroyImmediate(m);
            UnityEngine.Object.DestroyImmediate(visual);UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(sheet);UnityEngine.Object.DestroyImmediate(rt);
        }
    }
    [MenuItem("Horora/Character/Apply Rodin Twins")]
    public static void Apply(){
        var scene=EditorSceneManager.GetActiveScene();
        if(EditorApplication.isPlaying||scene.path!="Assets/Scenes/Game/Adventure.unity"||scene.isDirty)throw new InvalidOperationException("Adventure needs to be saved first");
        var p=UnityEngine.Object.FindAnyObjectByType<HororaPlayer>();
        if(!Install(p)) throw new Exception("Prepare the character first");
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Scene save failed");
        File.WriteAllText("Logs/rodin-scene.txt",p.visual.name+" "+p.animationPlayer.GetClipCount());
    }
}
