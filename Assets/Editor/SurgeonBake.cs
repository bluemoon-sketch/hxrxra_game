using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

static class SurgeonBake
{
    // Work across UV islands without changing any indices, UVs or joint weights.
    public static void Refine(Mesh mesh)
    {
        if(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3)) return;
        var v=mesh.vertices;
        var triangles=mesh.triangles;
        // Blender fittings have authored bevels. Keep the scan smoothing off those islands.
        var uv=mesh.uv;
        var weld=new Dictionary<Vector3,int>();
        var index=new int[v.Length];
        for(int i=0;i<v.Length;i++)
        {
            if(!weld.TryGetValue(v[i],out int first)) weld.Add(v[i],first=i);
            index[i]=first;
        }

        var sums=new Vector3[v.Length];
        var count=new int[v.Length];
        var original=mesh.vertices;
        // A small reverse pass retains the volume of the fingers and instruments.
        foreach(float amount in new[]{.49f,-.32f,.49f,-.32f,.38f})
        {
            System.Array.Clear(sums,0,sums.Length);
            System.Array.Clear(count,0,count.Length);
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=index[triangles[i]], b=index[triangles[i+1]], c=index[triangles[i+2]];
                sums[a]+=v[b]+v[c]; sums[b]+=v[c]+v[a]; sums[c]+=v[a]+v[b];
                count[a]+=2; count[b]+=2; count[c]+=2;
            }
            for(int i=0;i<v.Length;i++)
            {
                if(uv[i].x>1) continue;
                if(index[i]!=i) v[i]=v[index[i]];
                else if(count[i]>0)
                {
                    var delta=sums[i]/count[i]-v[i];
                    v[i]+=Vector3.ClampMagnitude(delta,.009f)*amount;
                }
            }
        }

        // Raise the reflector clear of the brow, tapering the movement into its mount.
        var center=new Vector3(-.277f,2.216f,.737f);
        var axis=new Vector3(-.204f,-.125f,.971f).normalized;
        for(int i=0;i<v.Length;i++)
        {
            Vector3 p=original[i]-center;
            float depth=Vector3.Dot(p,axis);
            Vector3 radial=p-depth*axis;
            if(radial.sqrMagnitude>.082f*.082f || depth<-.054f) continue;
            float mount=SmoothStep(0,1,InverseLerp(-.054f,-.019f,depth));
            Vector3 dish=center+new Vector3(-.006f,.027f,0)+.89f*radial+axis*(.77f*depth);
            v[i]=Vector3.Lerp(v[i],dish,mount);
        }

        System.Array.Clear(sums,0,sums.Length);
        for(int i=0;i<triangles.Length;i+=3)
        {
            int a=index[triangles[i]], b=index[triangles[i+1]], c=index[triangles[i+2]];
            var normal=Vector3.Cross(v[b]-v[a],v[c]-v[a]);
            sums[a]+=normal; sums[b]+=normal; sums[c]+=normal;
        }
        var normals=mesh.normals;
        for(int i=0;i<v.Length;i++)
        {
            var average=sums[index[i]].normalized;
            if(uv[i].x<=1 && Vector3.Dot(average,normals[i])>.3f)
                normals[i]=Vector3.Lerp(normals[i],average,.82f).normalized;
        }
        mesh.vertices=v;
        mesh.normals=normals;
        mesh.SetUVs(3,v);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
    }
}
