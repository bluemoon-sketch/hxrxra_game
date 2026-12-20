using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Ponyeo;

// Builds a stand-alone, non-interactive apparition for cutscenes.
public static class SujinStudy {
    const string Folder="Assets/Game/Art/Hospital/Sujin/";
    const string Model=Folder+"SujinGhost.fbx";
    const string Shot="Assets/Scenes/Game/SujinStudy.unity";
    [MenuItem("Horora/Hospital/Check Sujin neck turn")]
    public static void CheckTurn(){
        var ghost=Object.Instantiate(Resources.Load<GameObject>("WashroomSujin"));
        var mesh=new Mesh();
        try{
            var anim=ghost.GetComponent<Animation>();
            anim.clip.SampleAnimation(ghost,0);
            var skin=ghost.GetComponentInChildren<SkinnedMeshRenderer>();
            var head=skin.bones.Single(b=>b.name=="Head");
            var rest=head.rotation;
            skin.BakeMesh(mesh);
            var depth=mesh.uv3;
            var baseline=mesh.vertices;
            if(mesh.uv2.Length!=baseline.Length||depth.Length!=baseline.Length||!depth.Any(d=>d.y>=2))
                throw new System.Exception("Missing Sujin portrait coordinates");
            // BakeMesh already puts these vertices in metres. Don't apply FBX scale twice.
            var toWorld=Matrix4x4.TRS(skin.transform.position,skin.transform.rotation,Vector3.one);
            float drift=0;
            foreach(float angle in new[]{61,90,150,180,191,185}){
                var snap=Quaternion.AngleAxis(angle==185?14:0,Vector3.back)*Quaternion.AngleAxis(angle,Vector3.up);
                head.rotation=snap*rest;
                skin.BakeMesh(mesh);
                var posed=mesh.vertices;
                for(int i=0;i<posed.Length;i++){
                    var expected=toWorld.MultiplyPoint3x4(baseline[i]);
                    if(depth[i].y>=2)expected=head.position+snap*(expected-head.position);
                    drift=Mathf.Max(drift,Vector3.Distance(expected,toWorld.MultiplyPoint3x4(posed[i])));
                }
            }
            Debug.Log($"Sujin neck turn drift {drift*1000:F4} mm, {baseline.Length} vertices");
            if(drift>.0001f)throw new System.Exception("Face or collar deformed during turn");
        }finally{
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(ghost);
        }
    }
    [MenuItem("Horora/Hospital/Bake Sujin apparition")]
    public static void Bake(){
        AssetDatabase.Refresh();
        var importer=(ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType=ModelImporterAnimationType.Legacy;
        importer.importAnimation=true;
        importer.importCameras=false;
        importer.importLights=false;
        importer.addCollider=false;
        importer.materialImportMode=ModelImporterMaterialImportMode.None;
        importer.animationCompression=ModelImporterAnimationCompression.Off;
        importer.SaveAndReimport();
        var takes=importer.defaultClipAnimations;
        if(takes.Length!=1)throw new System.Exception("Expected one hover take.");
        takes[0].name="Sujin_Hover";
        takes[0].loopTime=true;
        takes[0].wrapMode=WrapMode.Loop;
        importer.clipAnimations=takes;
        importer.SaveAndReimport();
        var clip=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Single(a=>a.name=="Sujin_Hover");
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"Apparition.shader");
        if(ShaderUtil.ShaderHasError(shader))throw new System.Exception(string.Join(" / ",ShaderUtil.GetShaderMessages(shader).Select(m=>m.message+" "+m.line)));
        var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Apparition.mat");
        if(!mat){
            mat=new Material(shader);
            AssetDatabase.CreateAsset(mat,Folder+"Apparition.mat");
        }
        mat.shader=shader;
        ActorShadingBake.Bind(mat,"Sujin");
        mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"SujinColor.png");
        if(!mat.mainTexture)throw new System.Exception("Missing Rodin base texture.");
        var normal=AssetImporter.GetAtPath(Folder+"SujinNormal.png") as TextureImporter;
        if(normal&&normal.textureType!=TextureImporterType.NormalMap){
            normal.textureType=TextureImporterType.NormalMap;
            normal.SaveAndReimport();
        }
        mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"SujinNormal.png"));
        var faces=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"SujinExpressions.png");
        if(!faces)throw new System.Exception("Missing Sujin expressions.");
        mat.SetTexture("_Expressions",faces);
        var grin=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"SujinGrin.png");
        if(!grin)throw new System.Exception("Missing Sujin grin.");
        mat.SetTexture("_GrinMap",grin);
        mat.SetFloat("_Smile",0);
        mat.SetFloat("_Scream",0);
        EditorUtility.SetDirty(mat);
        var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        try{
            go.name="SujinApparition";
            var renderer=go.GetComponentInChildren<SkinnedMeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.updateWhenOffscreen=true;
            var anim=go.GetComponent<Animation>()??go.AddComponent<Animation>();
            AnimationUtility.SetAnimationClips(anim,new[]{clip});
            anim.clip=clip;
            anim.wrapMode=WrapMode.Loop;
            anim.playAutomatically=true;
            anim.cullingType=AnimationCullingType.AlwaysAnimate;
            if(go.GetComponentInChildren<Collider>()||go.GetComponentInChildren<WardMonster>())throw new System.Exception("Unexpected gameplay component");
            PrefabUtility.SaveAsPrefabAsset(go,Folder+"SujinApparition.prefab");
            AssetDatabase.SaveAssets();
        }finally{Object.DestroyImmediate(go);}
    }
    public static void Review(){
        Bake();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"SujinApparition.prefab"));
        var cam=new GameObject("Main Camera",typeof(Camera)).GetComponent<Camera>();
        cam.gameObject.tag="MainCamera";
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.042f,.078f,.088f);
        cam.nearClipPlane=.03f;
        cam.fieldOfView=33;
        cam.transform.position=new Vector3(0,1.1f,3.86f);
        cam.transform.LookAt(new Vector3(0,1.0f,0));
        RenderSettings.fog=false;
        EditorSceneManager.SaveScene(scene,Shot);
        var anim=go.GetComponent<Animation>();
        var render=go.GetComponentInChildren<SkinnedMeshRenderer>();
        var mesh=new Mesh();
        var clip=anim.clip;
        var report=$"vertices {render.sharedMesh.vertexCount} bones {render.bones.Length} clip {clip.name} {clip.length} s\n";
        var head=go.GetComponentsInChildren<Transform>().Single(b=>b.name=="Head");
        var height=0f;
        var sweep=0f;
        Quaternion first=default;
        for(int frame=0;frame<=60;frame++){
            clip.SampleAnimation(go,frame*.1f);
            render.BakeMesh(mesh,false);
            mesh.RecalculateBounds();
            height=Mathf.Max(height,mesh.bounds.size.z);
            if(frame==0)first=head.rotation;
            sweep=Mathf.Max(sweep,Quaternion.Angle(first,head.rotation));
            if(frame%12==0)report+=$"{frame}: head {head.position} bounds {mesh.bounds}\n";
        }
        report+=$"maximum sweep {sweep:F1} size {height:F2} m\n";
        File.WriteAllText("Logs/Hospital/sujin.txt",report);
        Debug.Log(report);
        if(!Application.isBatchMode||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){
            // Batch captures share one editor frame. Bake each pose to avoid the
            // renderer reusing the first skinning buffer for successive shots.
            var pose=new GameObject("Preview",typeof(MeshFilter),typeof(MeshRenderer));
            pose.GetComponent<MeshFilter>().sharedMesh=mesh;
            pose.GetComponent<MeshRenderer>().sharedMaterial=render.sharedMaterial;
            render.enabled=false;
            void Sample(float t){
                clip.SampleAnimation(go,t);
                render.BakeMesh(mesh,false);
                pose.transform.SetPositionAndRotation(render.transform.position,render.transform.rotation);
            }
            Sample(.4f);
            HaewolBuilder.Capture(cam,"SujinFull",680,1000);
            cam.transform.position=new Vector3(.025f,1.72f,1.26f);
            cam.transform.LookAt(new Vector3(0,1.68f,0));
            HaewolBuilder.Capture(cam,"SujinFace",800,800);
            Sample(2.85f);
            HaewolBuilder.Capture(cam,"SujinSnap",800,800);
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordSujin")>=0){
                Directory.CreateDirectory("Logs/Hospital/SujinClip");
                for(int i=0;i<144;i++){
                    float t=i/24f;
                    Sample(t);
                    float u=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.4f)/2.1f))*(1-Mathf.SmoothStep(0,1,(t-4)/1.9f));
                    cam.transform.position=new Vector3(.21f*Mathf.Sin(t*Mathf.PI/3),Mathf.Lerp(1.1f,1.72f,u),Mathf.Lerp(3.86f,1.26f,u));
                    cam.transform.LookAt(new Vector3(0,Mathf.Lerp(1f,1.68f,u),0));
                    HaewolBuilder.Capture(cam,"SujinClip/"+i.ToString("D3"),720,960);
                }
            }
            Object.DestroyImmediate(pose);
            render.enabled=true;
        }
        Object.DestroyImmediate(mesh);
        if(sweep<15||height<1.35f||height>3||render.bones.Length<55)throw new System.Exception("Rig validation failed");
    }
}
