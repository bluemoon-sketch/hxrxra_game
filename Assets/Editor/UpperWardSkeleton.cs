using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Ponyeo;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig
{
    [Serializable] class Layout { public JointInfo[] bones = null; }
    [Serializable] class JointInfo
    {
        public string name = "", parent = "";
        public Vector3 position = Vector3.zero;
    }

    void Skeleton()
    {
        var data=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/"+kind+".json");
        foreach(var b in JsonUtility.FromJson<Layout>(data.text).bones)
        {
            if(kind==Kind.OxygenPatient && b.name is "Hose" or "HoseEnd") continue;
            Joint(b.name,string.IsNullOrEmpty(b.parent)?null:b.parent,b.position);
        }
        if(kind==Kind.OxygenPatient)
        {
            for(int i=0;i<OxygenHose.Count;i++)
                Joint(OxygenHose.Name(i),i==0?"Head":OxygenHose.Name(i-1),OxygenHose.Bind(i));
            hose=new OxygenHose(root.transform,bone["Hose"]);
        }
    }

    // The Tripo source ends in two tube weights. Reproject only that region onto
    // the measured curve, including the bend that turns the outlet forward.
    void ReskinHose(Mesh mesh)
    {
        int first=joints.IndexOf(bone["Hose"]);
        if(mesh.bindposes.Length!=first+2)throw new InvalidDataException("Unexpected oxygen skin layout");
        var vertices=mesh.vertices;
        var weights=mesh.boneWeights;
        for(int v=0;v<vertices.Length;v++)
        {
            var p=vertices[v];
            if(weights[v].boneIndex0<first || p.y>1.18f)continue;
            float best=float.PositiveInfinity;
            for(int i=1;i<OxygenHose.Count;i++)
            {
                var a=OxygenHose.Bind(i-1);
                var axis=OxygenHose.Bind(i)-a;
                float t=Clamp01(Vector3.Dot(p-a,axis)/axis.sqrMagnitude);
                float d=(p-a-axis*t).sqrMagnitude;
                if(d>=best)continue;
                best=d;
                int lo=first+i-1;
                weights[v]=new BoneWeight{
                    boneIndex0=t>.5f?lo+1:lo,weight0=Max(t,1-t),
                    boneIndex1=t>.5f?lo:lo+1,weight1=Min(t,1-t)
                };
            }
        }
        mesh.boneWeights=weights;
        mesh.bindposes=joints.Select(j=>j.worldToLocalMatrix).ToArray();
        EditorUtility.SetDirty(mesh);
    }

    // The source files are only required to import new geometry. Subsequent motion
    // bakes can use the checked-in mesh, skin weights and joint layout directly.
    Mesh ImportSkin(string path)
    {
        using var file=new BinaryReader(File.OpenRead(path));
        int len=file.ReadInt32(), count=file.ReadInt32();
        int originalCount=kind==Kind.OxygenPatient?joints.Count-OxygenHose.Count+2:joints.Count;
        if(file.ReadInt32()!=originalCount || len<3 || count%3!=0 ||
           file.BaseStream.Length!=12L+64L*len+4L*count)
            throw new InvalidDataException(path);
        Vector3 Vec()=>new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
        var v=new Vector3[len];
        var normal=new Vector3[len];
        var uv=new Vector2[len];
        var triangles=new int[count];
        var w=new BoneWeight[len];
        for(int i=0;i<len;i++) v[i]=Vec();
        for(int i=0;i<len;i++) normal[i]=Vec().normalized;
        for(int i=0;i<len;i++) uv[i]=new Vector2(file.ReadSingle(),file.ReadSingle());
        for(int i=0;i<count;i++) triangles[i]=file.ReadInt32();
        for(int i=0;i<len;i++)
        {
            w[i].boneIndex0=file.ReadInt32();w[i].boneIndex1=file.ReadInt32();
            w[i].boneIndex2=file.ReadInt32();w[i].boneIndex3=file.ReadInt32();
        }
        for(int i=0;i<len;i++)
        {
            w[i].weight0=file.ReadSingle();w[i].weight1=file.ReadSingle();
            w[i].weight2=file.ReadSingle();w[i].weight3=file.ReadSingle();
        }
        var skin=new Mesh { name=kind.ToString(), vertices=v, normals=normal, uv=uv, triangles=triangles };
        skin.boneWeights=w;
        skin.bindposes=joints.Take(originalCount).Select(j=>j.worldToLocalMatrix).ToArray();
        skin.RecalculateTangents();
        skin.RecalculateBounds();
        return Save(skin,Folder+"/"+kind+".asset");
    }

    // The sleeve meets the torso behind the left elbow. Carry the inner forearm
    // with the arm and soften its transition into the fabric at the seam.
    void BindSpiderElbow(Mesh mesh)
    {
        var weights=mesh.boneWeights;
        var vertices=mesh.vertices;
        int chest=joints.IndexOf(bone["Chest"]);
        int upper=joints.IndexOf(bone["ArmL"]);
        int lower=joints.IndexOf(bone["ArmLMid"]);
        for(int i=0;i<vertices.Length;i++){
            var p=vertices[i];
            if(p.y<.71f||p.y>1.01f||p.x<-.19f||p.x>.003f||p.z<.405f)continue;
            float arm=Rise(p.z,.406f,.45f)*(1-Rise(p.x,-.036f,.003f));
            if(p.y<.86f && p.z>.446f)arm=1;
            float elbow=1-Rise(p.y,.814f,.915f);
            weights[i]=new BoneWeight{
                boneIndex0=upper,weight0=arm*(1-elbow),
                boneIndex1=lower,weight1=arm*elbow,
                boneIndex2=chest,weight2=1-arm
            };
        }
        mesh.boneWeights=weights;
    }

    // Project the lining in the undeformed neck. Only the front wall folds inward.
    void BakeSpiderThroat(Mesh mesh)
    {
        var vertices=mesh.vertices;
        var offsets=new Vector3[vertices.Length];
        var lining=new System.Collections.Generic.List<Vector3>(vertices.Length);
        for(int i=0;i<vertices.Length;i++)
        {
            var p=vertices[i];
            float y=(p.y-1.313f)/.082f;
            float x=(p.x+.005f+.14f*(p.y-1.313f))/.066f;
            float front=Rise(p.z,.45f,.504f);
            lining.Add(new Vector3(x,y,front));
            float radius=Sqrt(x*x+y*y);
            float rim=front*(1-Rise(radius,.72f,1.34f));
            float hollow=1-Rise(radius,.18f,.88f);
            offsets[i]=V(.032f*x,.012f*y,.018f-.058f*hollow)*rim;
        }
        BindSpiderElbow(mesh);
        mesh.SetUVs(2,lining);
        mesh.AddBlendShapeFrame("Throat",100,offsets,null,null);
        EditorUtility.SetDirty(mesh);
    }

    void BindModel()
    {
        string prefix=Folder+"/"+kind;
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(prefix+".asset");
        string source=Environment.GetEnvironmentVariable("UPPER_WARD_SOURCE");
        if(!mesh || !string.IsNullOrEmpty(source))
            mesh=ImportSkin(Path.Combine(source??"ArtSource/Tripo/UpperWard",kind+".skin"));
        if(hose!=null && mesh.bindposes.Length!=joints.Count)ReskinHose(mesh);
        if(mesh.bindposes.Length!=joints.Count) throw new InvalidOperationException(prefix);
        if(Spider && mesh.GetBlendShapeIndex("Throat")<0)BakeSpiderThroat(mesh);
        var mat=AssetDatabase.LoadAssetAtPath<Material>(prefix+".mat");
        if(!mat)
        {
            string normalPath=prefix+"_N.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(normalPath);
            if(importer.textureType!=TextureImporterType.NormalMap)
            {
                importer.textureType=TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var color=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+".png");
            mat=new Material(Resources.Load<Shader>("WardSkin")) {name=kind.ToString()};
            ActorShadingBake.Bind(mat,kind.ToString());
            mat.SetTexture("_BaseMap",color);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.SetFloat("_BumpScale",.76f);
            mat.SetFloat("_Smoothness",Spider?.34f:.23f);
            mat.SetFloat("_Cull",0);
            mat.doubleSidedGI=true;
            mat=Save(mat,prefix+".mat");
        }
        var renderer=root.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh=mesh;
        renderer.bones=joints.ToArray();
        renderer.rootBone=bone["Hip"];
        renderer.quality=SkinQuality.Bone4;
        renderer.sharedMaterial=mat;
        // Manual clips include a pounce, an overhead saw swing and extended hands.
        renderer.localBounds=new Bounds(new Vector3(0,0,.22f),new Vector3(4.4f,4.8f,4.4f));
        if(hose!=null)renderer.localBounds=new Bounds(new Vector3(0,0,.75f),new Vector3(5.2f,4.8f,6.6f));
    }
}
