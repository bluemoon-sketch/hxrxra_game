using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

// Re-import the original Tripo source from the local art archive when available.
public static class SpiderNestImport {
    [MenuItem("Horora/Hospital/Reimport Tripo nest")]
    public static void Bake(){
        foreach(string key in new[]{"baby","egg"})Import(key);
        AssetDatabase.SaveAssets();
    }
    static void Import(string key){
        bool baby=key=="baby";
        string name=baby?"Spiderling":"SpiderEggs";
        string path="Assets/Game/Art/Hospital/SpiderNest/"+key;
        string source="ArtSource/Tripo/SpiderNest/"+key+".mesh";
        using var r=new BinaryReader(File.OpenRead(source));
        var go=new GameObject(name);
        try{
            int count=r.ReadInt32(),indices=r.ReadInt32();
            Vector3 Point()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            var pos=new Vector3[count];var normals=new Vector3[count];var uv=new Vector2[count];
            for(int i=0;i<count;i++){
                pos[i]=Point();normals[i]=Point().normalized;
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            }
            var mesh=new Mesh{name=name,vertices=pos,normals=normals,uv=uv,
                triangles=Enumerable.Range(0,indices).Select(i=>r.ReadInt32()).ToArray()};
            mesh.RecalculateTangents();mesh.RecalculateBounds();
            Renderer renderer;
            if(baby){
                var bones=new Transform[17];
                for(int i=0;i<bones.Length;i++){
                    var t=bones[i]=new GameObject(i==0?"Thorax":i<=8?"Leg"+(i-1):"Knee"+(i-9)).transform;
                    t.SetParent(i==0?go.transform:i<=8?bones[0]:bones[i-8],false);
                    t.position=Point();
                }
                mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix).ToArray();
                var weights=new BoneWeight[count];
                for(int i=0;i<count;i++){
                    var v=Point();
                    weights[i]=new BoneWeight{boneIndex0=0,boneIndex1=(int)v.x,boneIndex2=(int)v.x+8,
                        weight0=Mathf.Max(0,1-v.y-v.z),weight1=v.y,weight2=v.z};
                }
                mesh.boneWeights=weights;
                var skin=go.AddComponent<SkinnedMeshRenderer>();
                skin.rootBone=bones[0];skin.bones=bones;skin.sharedMesh=Save(mesh,path+".asset");
                skin.localBounds=new Bounds(Vector3.up*.15f,new Vector3(1.4f,.9f,1.4f));
                renderer=skin;
            }else{
                go.AddComponent<MeshFilter>().sharedMesh=Save(mesh,path+".asset");
                renderer=go.AddComponent<MeshRenderer>();
            }
            var normal=(TextureImporter)AssetImporter.GetAtPath(path+"_N.png");
            if(normal.textureType!=TextureImporterType.NormalMap){
                normal.textureType=TextureImporterType.NormalMap;normal.SaveAndReimport();
            }
            var shader=baby?Resources.Load<Shader>("WardSkin"):Shader.Find("Universal Render Pipeline/Lit");
            var mat=new Material(shader){name=name};
            if(baby)ActorShadingBake.Bind(mat,"Spiderling");
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path+".png"));
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path+"_N.png"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness",baby?.53f:.36f);
            mat.SetFloat("_Cull",0);
            renderer.sharedMaterial=Save(mat,path+".mat");
            PrefabUtility.SaveAsPrefabAsset(go,"Assets/Game/Resources/"+name+".prefab");
        }finally{Object.DestroyImmediate(go);}
    }
    static T Save<T>(T data,string path) where T:Object {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old){AssetDatabase.CreateAsset(data,path);return data;}
        EditorUtility.CopySerialized(data,old);EditorUtility.SetDirty(old);Object.DestroyImmediate(data);
        return old;
    }
}
