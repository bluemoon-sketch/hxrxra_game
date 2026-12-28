using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Polish the existing ward scan in bind space, before storing the shared mesh.
// Keep UV seams, joint weights and the stretcher close-up's lip seam in place.
static class WardPatientBake {
    public static void Refine(Mesh mesh){
        var v=mesh.vertices;
        var n=mesh.normals;
        var triangles=mesh.triangles;
        var ids=new Dictionary<Vector3,int>();
        var weld=new int[v.Length];
        var neighbours=new Dictionary<int,HashSet<int>>();
        var amount=new float[v.Length];
        float Ramp(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        for(int i=0;i<v.Length;i++){
            var p=v[i];
            if(!ids.TryGetValue(p,out int id)){
                ids.Add(p,id=i);
                float arm=Ramp(.29f,.39f,Abs(p.x))*Ramp(1.8f,1.34f,p.y);
                float face=Ramp(1.57f,1.73f,p.y)*Ramp(.375f,.54f,p.z);
                float lips=Ramp(.038f,.068f,(p-new Vector3(.057f,1.705f,.539f)).magnitude);
                float gown=Ramp(.31f,.22f,Abs(p.x))*Ramp(.68f,.87f,p.y)*Ramp(1.73f,1.56f,p.y);
                amount[i]=Max(.48f*arm,Max(.235f*face*lips,.31f*gown));
                if(amount[i]>0)neighbours.Add(i,new HashSet<int>());
            }
            weld[i]=id;
        }
        for(int i=0;i<triangles.Length;i+=3)for(int j=0;j<3;j++){
            if(!neighbours.TryGetValue(weld[triangles[i+j]],out var ring))continue;
            ring.Add(weld[triangles[i+(j+1)%3]]);
            ring.Add(weld[triangles[i+(j+2)%3]]);
        }
        var scan=(Vector3[])v.Clone();
        var next=new Vector3[v.Length];
        // Paired smoothing and expansion retain thin fingers and loose hair.
        foreach(float pass in new[]{1f,-.53f,1f,-.48f,1f}){
            foreach(var pair in neighbours){
                int i=pair.Key;
                var delta=Vector3.zero;
                foreach(int j in pair.Value)delta+=v[j]-v[i];
                next[i]=v[i]+Vector3.ClampMagnitude(delta/pair.Value.Count,.009f)*(pass*amount[i]);
            }
            foreach(int i in neighbours.Keys)v[i]=next[i];
        }
        foreach(int i in neighbours.Keys){
            var p=scan[i];
            if(Abs(p.x)>.33f&&p.y<.72f){
                // Fan the bent fingers slightly without opening a gap at the knuckles.
                float s=Ramp(.716f,.50f,p.y);
                v[i].z+=(p.z-.212f)*.15f*s;
                v[i].x-=Sign(p.x)*.009f*s*s;
            }
            // Round the deeply recessed eye bed behind the overhanging brow.
            var eye=p-new Vector3(.1491f,1.7971f,.5756f);
            if(eye.sqrMagnitude<.062f*.062f){
                var forward=new Vector3(-.15737f,-.61517f,.77253f);
                float depth=Vector3.Dot(eye,forward);
                float radius=Vector3.ProjectOnPlane(eye,forward).magnitude;
                float mask=Ramp(.042f,.013f,radius)*Ramp(.029f,.01f,Abs(depth));
                v[i]+=forward*((.017f-9*radius*radius-depth)*mask);
            }
            if(p.z>.59f&&p.y>1.7f){
                // Draw the centre fringe aside at the bridge, tapering toward its roots.
                float strand=Ramp(.61f,.672f,p.z)*Ramp(2.01f,1.84f,p.y)
                             *Ramp(.045f,.01f,Abs(p.x-.083f));
                v[i].x-=.005f*strand;
            }
        }
        var normals=new Vector3[v.Length];
        for(int i=0;i<v.Length;i++)v[i]=v[weld[i]];
        for(int i=0;i<triangles.Length;i+=3){
            int a=weld[triangles[i]],b=weld[triangles[i+1]],c=weld[triangles[i+2]];
            var face=Vector3.Cross((v[b]-v[a])*1000,(v[c]-v[a])*1000).normalized;
            normals[a]+=face;normals[b]+=face;normals[c]+=face;
        }
        for(int i=0;i<v.Length;i++){
            int j=weld[i];
            if(amount[j]>0&&normals[j].sqrMagnitude>.001f)
                n[i]=Vector3.Lerp(n[i],normals[j].normalized,Min(.93f,amount[j]*2.6f)).normalized;
        }
        mesh.vertices=v;mesh.normals=n;
        AddWisps(mesh,scan);
    }

    // Short, tapered ribbons break up the scan's solid fringe and temple edges.
    // The guides are in bind-pose millimetres. UV3.x = 3 marks a loose strand.
    static void AddWisps(Mesh mesh,Vector3[] scan){
        var v=new List<Vector3>(mesh.vertices);
        var n=new List<Vector3>(mesh.normals);
        var tangents=new List<Vector4>(mesh.tangents);
        var uv=new List<Vector2>(mesh.uv);
        var bind=new List<Vector3>(scan);
        var weights=new List<BoneWeight>(mesh.boneWeights);
        var tris=new List<int>(mesh.triangles);
        var random=new System.Random(317);
        float Noise()=>(float)random.NextDouble()*2-1;
        var forward=new Vector3(-.15737f,-.61517f,.77253f);
        var across=new Vector3(-.97988f,0,-.19960f);
        void Lock(Vector3 root,Vector3 a,Vector3 b,Vector3 end){
            const int cuts=16;
            for(int k=0;k<4;k++){
                float shift=Noise(),length=.94f+Noise()*.06f;
                float width=k==0?1.62f:1.02f+.24f*Noise();
                var p1=a+across*(12*shift)+forward*(7*Noise());
                var p2=b+across*(15*shift+5*Noise())+forward*(9*Noise());
                var tip=end+across*(18*Noise())+forward*(10*Noise());
                for(int i=0;i<=cuts;i++){
                    float u=i/(float)cuts,t=u*length,s=1-t;
                    var p=s*s*s*root+3*s*s*t*p1+3*s*t*t*p2+t*t*t*tip;
                    var dir=(s*s*(p1-root)+2*s*t*(p2-p1)+t*t*(tip-p2)).normalized;
                    var side=Vector3.Cross(dir,forward).normalized;
                    var normal=Vector3.Cross(side,dir).normalized;
                    float radius=width*(1-.90f*Pow(u,4));
                    int j=v.Count;
                    for(int edge=-1;edge<=1;edge+=2){
                        v.Add((p+side*(radius*edge))*.001f);
                        n.Add(normal);
                        tangents.Add(new Vector4(dir.x,dir.y,dir.z,1));
                        uv.Add(Vector2.zero);
                        bind.Add(new Vector3(3,u,shift));
                        weights.Add(new BoneWeight{boneIndex0=2,weight0=1});
                    }
                    if(i==0)continue;
                    tris.Add(j-2);tris.Add(j-1);tris.Add(j);
                    tris.Add(j);tris.Add(j-1);tris.Add(j+1);
                }
            }
        }
        Lock(new(171,1911,721),new(205,1843,768),new(216,1713,658),new(206,1640,553));
        Lock(new(153,1970,717),new(207,1876,794),new(259,1814,666),new(251,1755,589));
        Lock(new(187,1884,708),new(191,1764,722),new(162,1715,608),new(196,1635,527));
        Lock(new(174,1936,722),new(171,1824,771),new(120,1823,694),new(170,1763,642));
        Lock(new(136,1943,726),new(126,1835,763),new(73,1787,715),new(94,1754,655));
        Lock(new(86,1961,731),new(96,1821,775),new(41,1835,705),new(77,1737,644));
        Lock(new(61,1947,725),new(33,1838,764),new(-8,1775,678),new(-9,1721,565));
        Lock(new(39,1957,710),new(-27,1812,757),new(-49,1836,660),new(-3,1790,624));
        Lock(new(-3,1980,694),new(-56,1840,736),new(-26,1734,631),new(-72,1672,508));
        Lock(new(-28,1941,669),new(-79,1819,702),new(-69,1771,547),new(-124,1706,458));
        Lock(new(-14,1978,682),new(-135,1904,636),new(-67,1811,627),new(-146,1773,511));
        Lock(new(194,1865,676),new(178,1720,670),new(134,1700,574),new(159,1638,526));
        mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetTangents(tangents);
        mesh.SetUVs(0,uv);mesh.SetUVs(3,bind);
        mesh.boneWeights=weights.ToArray();
        mesh.SetTriangles(tris,0);
    }
}