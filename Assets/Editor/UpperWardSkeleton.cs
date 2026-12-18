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

    void BindModel()
    {
        string prefix=Folder+"/"+kind;
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(prefix+".asset");
        string source=Environment.GetEnvironmentVariable("UPPER_WARD_SOURCE");
        if(!mesh || !string.IsNullOrEmpty(source))
            mesh=ImportSkin(Path.Combine(source??"ArtSource/Tripo/UpperWard",kind+".skin"));
        if(hose!=null && mesh.bindposes.Length!=joints.Count)ReskinHose(mesh);
        if(mesh.bindposes.Length!=joints.Count) throw new InvalidOperationException(prefix);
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
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=kind.ToString()};
            mat.SetTexture("_BaseMap",color);
            mat.SetTexture("_MainTex",color);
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
