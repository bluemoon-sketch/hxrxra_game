// Copy into Assets/Editor for an offline rebake. Invoke RodinSurfaceBake.Hair
// or RodinSurfaceBake.Cat. Review the PNGs in the project root before importing.
// Bake against the undeformed surfaces so markings follow every animation.
using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using static UnityEngine.Mathf;

public static class RodinSurfaceBake {
    const string Room="Assets/Game/Resources/Flashback/Room/";
    const string Hero="Assets/Game/Art/Rodin/";
    static Texture2D Load(string path){
        var map=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
        if(!map.LoadImage(File.ReadAllBytes(path)))throw new IOException(path);
        return map;
    }
    static float Ramp(float a,float b,float x)=>SmoothStep(0,1,InverseLerp(a,b,x));
    static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    delegate Color Shade(Vector3 p,Vector3 data,Color c);
    static void Bake(string file,Texture2D texture,Mesh mesh,Vector3[] attr,Shade shade){
        var pixels=texture.GetPixels32();
        int w=texture.width,h=texture.height;
        var marked=new byte[pixels.Length];
        var v=mesh.vertices;var uv=mesh.uv;
        var tris=mesh.GetTriangles(0);
        for(int j=0;j<uv.Length;j++){
            uv[j]=Vector2.Scale(uv[j],new Vector2(w,h))-Vector2.one*.5f;
            v[j]*=100000;
        }
        for(int j=0;j<tris.Length;j+=3){
            int a=tris[j],b=tris[j+1],c=tris[j+2];
            Vector2 o=uv[a],u=uv[b]-o,t=uv[c]-o;
            float det=Cross(u,t);
            if(Abs(det)<.00001f)continue;
            var min=Vector2.Min(o,Vector2.Min(uv[b],uv[c]));
            var max=Vector2.Max(o,Vector2.Max(uv[b],uv[c]));
            for(int y=Max(0,CeilToInt(min.y));y<=Min(h-1,FloorToInt(max.y));y++)
            for(int x=Max(0,CeilToInt(min.x));x<=Min(w-1,FloorToInt(max.x));x++){
                Vector2 q=new Vector2(x,y)-o;
                float wb=Cross(q,t)/det,wc=Cross(u,q)/det,wa=1-wb-wc;
                if(Min(wa,Min(wb,wc))<-.00001f)continue;
                int i=x+y*w;
                if(marked[i]!=0)continue;
                Vector3 data=attr[a]*wa+attr[b]*wb+attr[c]*wc;
                if(data.z<=0){marked[i]=255;continue;}
                pixels[i]=shade(v[a]*wa+v[b]*wb+v[c]*wc,data,pixels[i]);
                marked[i]=1;
            }
        }
        // Extend colour into UV gutters, never into adjacent islands.
        int[] offsets={1,-1,w,-w};
        for(byte pass=1;pass<=7;pass++)
            for(int i=w;i<pixels.Length-w;i++){
                if(marked[i]!=pass||i%w==0||i%w==w-1)continue;
                foreach(int delta in offsets){
                    int n=i+delta;
                    if(marked[n]!=0)continue;
                    pixels[n]=pixels[i];marked[n]=(byte)(pass+1);
                }
            }
        texture.SetPixels32(pixels);
        File.WriteAllBytes(file,texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }
    static Color Coat(Vector3 p,Vector3 data,Color c){
        float x=p.x,f=-p.y,z=p.z;
        float l=.26f*c.r+.65f*c.g+.09f*c.b;
        float grain=PerlinNoise(.94f*x+.58f*z,f*.7f+.47f*z)-.5f;
        float edge=9*(PerlinNoise((x+z)*.12f,f*.08f)-.5f)+grain*4;
        float back=Ramp(62,76,z+edge+9*Sin(f*.055f)-.20f*Abs(x)+.05f*f);
        back*=Ramp(87,42,f+edge-.42f*(z-125));
        // The stripe-covered saddle narrows over the hind legs.
        back*=Ramp(100,74,Abs(x-23)+edge-15*Cos((f+90)*.05f));
        float tail=Ramp(-84,-94,x)*Ramp(56,37,z);
        tail=Max(tail,Ramp(-138,-157,f)*Ramp(49,36,z)*Ramp(-45,-65,x));
        tail=Max(tail,Ramp(-197,-226,f)*Ramp(67,48,z));
        float patch=Ramp(14,10,Vector3.Distance(p,new Vector3(-36,-177,6))+edge*.45f);
        // Local frame of the head turned toward the camera.
        float side=.865f*(x+19)+.502f*(f-216);
        float nose=.865f*(f-216)-.502f*(x+19);
        float a=Abs(side);
        float head=Ramp(119,141,z+edge+Min(0,nose+56)*.45f)*Ramp(55,111,f);
        float mask=Ramp(144,151,z+Min(18,a*.34f)+edge*.4f);
        float blaze=Ramp(186,148,z)*24+Max(0,148-z)*1.5f;
        mask*=Ramp(blaze-3,blaze+3,a+edge*.42f+Max(0,-nose-35));
        float coat=Max(Max(tail,patch),Max(back,head*mask));
        float baseValue=.865f+.073f*l+.058f*grain-.12f*Ramp(30,0,z);
        var white=new Color(1.015f*baseValue,.99f*baseValue,.945f*baseValue,1);
        float tone=.058f+.53f*Pow(l,1.83f)+grain*.16f;
        tone*=(1-.32f*tail)*(1-.83f*patch);
        var tabby=new Color(tone*1.09f,tone*.866f,tone*.667f,1);
        var fur=Color.Lerp(white,tabby,coat);
        // Preserve the lids, eyes, inner ears, nose, mouth and toe creases.
        float eye=Ramp(15,10,Vector2.Distance(new Vector2(a,z),new Vector2(24,176)))*Ramp(-34,-22,nose);
        float ear=Ramp(197,207,z)*Ramp(.03f,.12f,c.r-c.g);
        float muzzle=Ramp(22,11,a)*Ramp(-14,-6,nose)*Ramp(164,154,z);
        float toes=Ramp(190,210,f)*Ramp(50,32,z);
        var detail=Color.Lerp(new Color(c.r*.958f,c.g*.93f,c.b*.89f),new Color(c.r,c.g*.96f,c.b*.75f),eye);
        return Color.Lerp(fur,detail,Max(Max(eye,ear),Max(muzzle,toes)));
    }

    public static void Cat(){
        var mesh=AssetDatabase.LoadAssetAtPath<GameObject>(Room+"Mesh/Mackerel.fbx").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
        var data=Enumerable.Repeat(Vector3.forward,mesh.vertexCount).ToArray();
        Bake("BakedCat.png",Load("ArtSource/Rodin/Mackerel_Base.png"),mesh,data,Coat);
    }

    public static void Hair(){
        var mesh=AssetDatabase.LoadAssetAtPath<GameObject>(Hero+"Horora_Twins.fbx")
            .GetComponentsInChildren<SkinnedMeshRenderer>().Single(s=>s.name=="Twins_Body").sharedMesh;
        var p=mesh.vertices;var uv=mesh.uv;
        // Unity splits vertices at UV/material boundaries. Weld for distance only.
        var faceUV=new Dictionary<Vector3,Vector2>();
        foreach(int i in mesh.GetTriangles(1)){
            var v=p[i]*100000;
            if(v.z>1370&&-v.y>14&&Abs(v.x)<140)faceUV[p[i]]=uv[i];
        }
        var distance=new Dictionary<Vector3,float>();
        var tri=mesh.GetTriangles(0);
        foreach(int i in tri)distance[p[i]]=faceUV.ContainsKey(p[i])?0:1000;
        void Link(Vector3 a,Vector3 b){
            float da=distance[a],db=distance[b];
            if(Min(da,db)>40)return;
            float step=Vector3.Distance(a,b)*100000;
            if(da+step<db)distance[b]=da+step;
            if(db+step<da)distance[a]=db+step;
        }
        var edges=Enumerable.Range(0,tri.Length/3).Where(t=>p[tri[t*3]].z>.0131f).ToArray();
        for(int k=0;k<14;k++)
            foreach(int t in edges){
                var a=p[tri[3*t]];var b=p[tri[3*t+1]];var c=p[tri[3*t+2]];
                Link(a,b);Link(b,c);Link(c,a);
            }
        var data=new Vector3[p.Length];
        foreach(int j in tri){
            float dist=distance[p[j]];
            if(dist>=42)continue;
            var v=p[j]*100000;
            float h=v.z-1400,side=Abs(v.x);
            float px=Clamp(side*.925f*(1-.09f*Ramp(110,180,h)*Ramp(28,83,side)),0,109);
            float py=Clamp(214-(h-33)*.973f+15*Ramp(125,215,h),35+.0056f*px*px,207);
            if(!faceUV.TryGetValue(p[j],out var u)){
                if(h<98)px=Max(px,96);
                py=Max(py,45+.006f*px*px);
                u=new Vector2((496-Sign(v.x)*px)/992,1-py/1586);
            }
            float weight=Ramp(38,3,dist)*Ramp(0,14,-v.y)*Ramp(143,120,side)*Max(Ramp(100,138,h),Ramp(68,91,side)*Ramp(-37,6,h));
            data[j]=new Vector3(u.x,u.y,weight);
        }
        var face=Load(Hero+"Horora_Face.png");
        Bake("BakedHair.png",Load("ArtSource/Rodin/Horora_Color_Base.png"),mesh,data,
            (pos,d,c)=>Color.Lerp(c,face.GetPixelBilinear(d.x,d.y),d.z));
        Object.DestroyImmediate(face);
    }
}
