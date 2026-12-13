// Offline only. Copy into Assets/Editor after importing the output of rodin_refine.py.
// Invoke Hair, Swatches and SkinAndBangs for Horora, or Cat for Mochi. Review PNGs in project root.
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
            if(v.z>1370&&-v.y>8&&Abs(v.x)<140&&uv[i].x<.33f&&uv[i].y>.78f)faceUV[p[i]]=uv[i]+new Vector2(340f/992,0);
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

            var v=p[j]*100000;
            float h=v.z-1400,side=Abs(v.x);
            if(v.z>1020 && v.z<1280 && (-v.y>28 || side>93) && side<140){
                data[j]=Vector3.forward;
                continue;
            }
            if(v.y>0 && h>-74){
                data[j]=new Vector3(uv[j].x,uv[j].y,1);
                continue;
            }
            if(h < -8 && h > -115 && -v.y>14 && side<88){
                data[j]=Vector3.forward;
                continue;
            }
            if(h < -45){
                if(h > -115 &&side < 59)data[j]=Vector3.forward;
                continue;
            }
            if(dist>=42)continue;
            float px=Clamp(side*.925f*(1-.09f*Ramp(110,180,h)*Ramp(28,83,side)),0,109);
            float py=Clamp(214-(h-33)*.973f+15*Ramp(125,215,h),35+.0056f*px*px,207);
            if(!faceUV.TryGetValue(p[j],out var u)){
                if(h<98)px=Max(px,96);
                // Continue the face projection across the cut. Roll toward a safe
                // highlight inside the painted hairline only beyond the first ring.
                float roll=Ramp(1,21,dist);
                px=Lerp(px,Min(px,96),roll);
                py=Lerp(py,Max(py,45+.0056f*px*px),roll);
                u=new Vector2((496-Sign(v.x)*px)/992,1-py/1586);
            }
            float weight=Ramp(32,0,dist)*Ramp(-1,16,-v.y)*Ramp(143,119,side)*Max(Ramp(100,138,h),Ramp(68,91,side)*Ramp(-37,6,h));
            data[j]=new Vector3(u.x,u.y,weight);
        }
        var face=Load("ArtSource/Rodin/BeforeTrim/Horora_Face.png");
        var source=Load("ArtSource/Rodin/BeforeTrim/Horora_Color.png");
        float step=4f/source.width;
        Bake("Horora_Color.png",source,mesh,data,
            (pos,d,c)=>{
                float z=pos.z;
                if(z<1285){
                    float depth=-pos.y,side=Abs(pos.x);
                    // The loops and tails stand proud of the blouse. Separate them
                    // by their depth, even along the pale inner fold of the ribbon.
                    float edge=118-13*Ramp(1164,1200,z)-4*Ramp(57,75,side)+2*Ramp(1162,1142,z)*Ramp(37,49,side);
                    if(z>1040 && z<1225 && depth>(side<29 ? 110 : edge)){
                        float fold=Ramp(1150,1190,z)*Ramp(35,8,side);
                        var red=Color.Lerp(new Color(.65f,.17f,.245f),new Color(.48f,.08f,.13f),fold);
                        return Color.Lerp(c,red,Max(Ramp(.27f,.46f,c.g),Ramp(.51f,.25f,c.r-c.g)*Ramp(.17f,.39f,c.r)));
                    }
                    float seam=Ramp(88,104,side)*Ramp(1075,1115,z)*Ramp(1265,1235,z)*Ramp(60,34,depth);
                    float occlusion=Ramp(1110,1210,z)*Ramp(77,15,Abs(pos.y-15));
                    c=Color.Lerp(c,Color.Lerp(new Color(.884f,.797f,.80f),new Color(.831f,.729f,.74f),occlusion),seam);
                    float panel=Ramp(1034,1064,z)*Ramp(1260,1244,z)*Ramp(105,78,side)*Ramp(33,54,depth);
                    float bleed=Max(Ramp(.1f,.26f,c.r-c.g),Ramp(.87f,.59f,c.g));
                    float shadow=Ramp(1095,1160,z)*Ramp(1238,1190,z);
                    return Color.Lerp(c,Color.Lerp(new Color(.975f,.927f,.93f),new Color(.893f,.814f,.822f),shadow),panel*Max(bleed,Ramp(1215,1230,z)*Ramp(1247,1238,z)*Ramp(43,24,side)));
                }
                // Restrict the contrast lift to the combed hair behind the head.
                if(pos.y>8 && z>1355){
                    float u=d.x,v=d.y;
                    float blur=(source.GetPixelBilinear(u+step,v).g+source.GetPixelBilinear(u-step,v).g
                        +source.GetPixelBilinear(u,v+step).g+source.GetPixelBilinear(u,v-step).g)*.25f;
                    float avg=(source.GetPixelBilinear(u+step*.36f,v).g+source.GetPixelBilinear(u-step*.36f,v).g
                        +source.GetPixelBilinear(u,v+step*.36f).g+source.GetPixelBilinear(u,v-step*.36f).g)*.25f;
                    float contrast=Clamp(((c.g+avg)*.5f-blur)*1.3f+(avg-c.g)*.64f,-.105f,.018f);
                    float mask=Ramp(22,70,pos.y)*Ramp(125,90,Abs(pos.x))*Ramp(1374,1401,z)*Ramp(.16f,.34f,c.g)*Ramp(.18f,.31f,c.r-c.g);
                    return c+new Color(.9f*contrast,contrast,.92f*contrast,0)*mask;
                }
                if(pos.y>=0&&z>=1355)return c;
                if(pos.y>-14&&z>=1355 && z<1410)return c;
                if(z<1400){
                    // Remove the baked-in navy smear on the side of the neck.
                    float neck=Ramp(1311,1323,z)*Ramp(1351,1341,z)*Ramp(39,32,Abs(pos.x))*Ramp(40,24,pos.y)*.89f;
                    float neckTone=Ramp(1322,1350,z);
                    var baseNeck=Color.Lerp(new Color(.83f,.545f,.49f),new Color(.86f,.585f,.526f),neckTone);
                    c=Color.Lerp(c,baseNeck,neck*Ramp(.89f,.52f,c.r));
                    float rim=Ramp(1331,1347,z)*Ramp(1379,1363,z)*Ramp(11,25,-pos.y)*Ramp(62,43,Abs(pos.x));
                    return Color.Lerp(c,new Color(.8f,.515f,.47f),rim);
                }
                var shade=face.GetPixelBilinear(d.x,d.y);
                // The far side of the reference contains a dark hair tie and
                // background. Fade to a continuation of the pink crown there.
                float x=Abs(pos.x);
                float roll=Ramp(92,113,x)*Ramp(1493,1537,z);
                float band=Ramp(25,5,Abs(z-1550-.29f*pos.y));
                var rose=Color.Lerp(new Color(.96f,.545f,.61f),new Color(1,.706f,.73f),band);
                float fringe=Max(roll*Ramp(.998f,.87f,d.z),Ramp(.46f,.29f,shade.g)*Ramp(88,104,x)*Ramp(1480,1515,z));
                return Color.Lerp(c,Color.Lerp(shade,rose,fringe),d.z);
            });
        Object.DestroyImmediate(face);
    }

    // Preserve the original lower atlas and add the UV ramps used by rodin_refine.py.
    public static void Swatches(){
        var source=new Texture2D(2,2,TextureFormat.RGB24,false,true);
        source.LoadImage(File.ReadAllBytes("ArtSource/Rodin/BeforeTrim/Horora_Tailor.png"));
        var cloth=new Texture2D(256,1024,TextureFormat.RGB24,false,true);
        cloth.SetPixels(0,0,256,512,source.GetPixels());
        void Ramp(int y0,params Color32[] keys){
            for(int x=0;x<256;x++){
                float u=x*(keys.Length-1)/255f;
                int i=Mathf.Min(keys.Length-2,(int)u);
                var c=Color.Lerp(keys[i],keys[i+1],u-i);
                for(int y=y0;y<y0+100;y++)cloth.SetPixel(x,y,c);
            }
        }
        Ramp(512,new Color32(125,38,57,255),new Color32(190,69,93,255),new Color32(224,107,128,255),new Color32(250,147,160,255),new Color32(255,205,206,255));
        var locks=new Texture2D(256,64,TextureFormat.RGB24,false,true);
        for(int i=0;i<64;i++)locks.SetPixels(0,i,256,1,cloth.GetPixels(0,540,256,1));
        locks.Apply();File.WriteAllBytes("Horora_Locks.png",locks.EncodeToPNG());
        cloth.Apply();File.WriteAllBytes("Horora_Tailor.png",cloth.EncodeToPNG());
        Object.DestroyImmediate(source);
        Object.DestroyImmediate(cloth);
        Object.DestroyImmediate(locks);
    }

    // Match the previous portrait projection in texture space. The new cheek
    // compresses the outer whites and straightens the sweep of the lashes.
    static void RestoreEyeCorners(Texture2D map,Color32[] tex){
        map.SetPixels32(tex);
        for(int v=187;v<240;v++)
        for(int x=-100;x<100;x++){
            float a=Abs(x+.5f);
            if(a<51)continue;
            float y=v+.5f;
            float w=Ramp(187,199,y)*Ramp(240,229,y)*Ramp(100,92,a);
            float u=a-.143f*Max(0,a-52)-.065f*Max(0,a-69);
            float bend=Pow(Max(0,a-66)/26,1.66f);
            float dy=bend*Clamp(7.75f+(y-214)*.245f,3,12);
            Color sample=map.GetPixelBilinear((496+Sign(x)*u)/992,1-(y-dy)/1586);
            int i=(map.height-1-v)*map.width+496+x;
            tex[i]=Color.Lerp(tex[i],sample,w);
        }
    }

    // Portrait coordinates in texels from the centre line and top of the atlas.
    static void FinishEyes(Color32[] tex,int width,int height){
        var ink=new Color(.224f,.098f,.117f);
        for(int row=185;row<249;row++)
        for(int x=-94;x<94;x++){
            var p=new Vector2(Abs(x+.5f),row+.5f);
            int i=(height-1-row)*width+width/2+x;
            // One small beauty mark under Horora's left eye (positive rig X).
            if(x>0 && row>=237){
                var delta=p-new Vector2(67.5f,245.5f);
                // A soft subpixel rim keeps the mark round in close shots.
                float r2=delta.x*delta.x+1.21f*delta.y*delta.y;
                tex[i]=Color.Lerp(tex[i],new Color(.285f,.115f,.13f),Exp(-.92f*r2));
            }
            if(row>221||p.x<33)continue;
            float cover=0;
            void Stroke(Vector2 start,Vector2 bend,Vector2 end,float radius,float tip){
                for(int j=0;j<=48;j++){
                    float t=j/48f;
                    Vector2 q=(1-t)*(1-t)*start+2*t*(1-t)*bend+t*t*end;
                    float d=Vector2.Distance(p,q)-Lerp(radius,tip,t);
                    cover=Max(cover,Ramp(.65f,-.65f,d));
                }
            }
            // Keep the upper lash band continuous across the old fringe mask.
            Stroke(new(37,199),new(49,192),new(64,199),1.03f,3.65f);
            Stroke(new(44,197),new(53,197),new(63,199),.6f,2.35f);
            Stroke(new(64,199),new(77,204),new(86,220),3.65f,.6f);
            Stroke(new(55,196),new(60.5f,193.5f),new(64,188),1.93f,0);
            Stroke(new(64,199),new(71,198),new(75,193),2.3f,0);
            Stroke(new(72,204),new(77,204),new(81,200.5f),1.88f,0);
            tex[i]=Color.Lerp(tex[i],ink,cover);
        }
    }

    // Keep the face in the original UV frame for MirrorGrin. The fringe and
    // crown get their own island 340 texels to the left, with ample padding.
    public static void SkinAndBangs(){
        var map=Load("ArtSource/Rodin/BeforeTrim/Horora_Face.png");
        if(map.width!=992||map.height!=1586)throw new IOException("Wrong portrait atlas size");
        var tex=map.GetPixels32();
        var clean=(Color32[])tex.Clone();
        for(int v=0;v<350;v++){
            int off=(map.height-1-v)*map.width;
            System.Array.Copy(tex,off+340,tex,off,320);
            for(int x=-138;x<138;x++){
                float a=Abs(x+.5f);
                int i=off+496+x;
                Color original=tex[i];
                float blush=Exp(-Pow((v-244)/15f,2)-Pow((a-54)/23f,2));
                Color baseTone=Color.Lerp(new Color(.996f,.858f,.804f),new Color(.991f,.688f,.635f),blush*.85f);
                float shadow=Ramp(72,124,a)*.17f+Ramp(100,121,a)*Ramp(240,283,v)*.17f+Ramp(284,318,v)*.08f+Ramp(216,168,v)*.05f;
                baseTone*=1-shadow; baseTone.a=1;
                // Isolate the lids and lashes from the painted fringe.
                float brow=Ramp(188,193,v)*Ramp(25,34,a)*Ramp(69,63,a);
                float corner=Ramp(198,211,v)*Ramp(220,213,v)*Ramp(47,62,a)*Ramp(86,82,a);
                float inner=Max(Ramp(209,214,v),Ramp(195,205,v)*Ramp(18,27,a));
                float width=69+10*Ramp(201,210,v)-13*Ramp(216,233,v)-15*Ramp(235,254,v)-19*Ramp(254,289,v);
                float center=inner*Ramp(width+3,width-1,a)*Ramp(301,286,v);
                float skin=Max(center,Max(corner,brow*Ramp(223,212,v)));
                // The new eyebrows are two independent, head-bound curves.
                // The painted brow tails have different centres on each side.
                float mid=x<0?159.65f+.0095f*Pow(a-44.5f,2):159f+.0098f*Pow(a-41,2);
                if(a>21&&a<89&&Abs(v-mid)<3.6f){
                    int hi=RoundToInt(mid+3.7f),lo=RoundToInt(mid-3.7f);
                    var over=Color.Lerp(clean[(map.height-1-lo)*map.width+496+x],clean[(map.height-1-hi)*map.width+496+x],(v-lo)/(float)(hi-lo));
                    float m=Ramp(3.5f,1.8f,Abs(v-mid))*Ramp(21,26,a)*Ramp(89,83,a);
                    tex[i-340]=Color.Lerp(original,over,m);
                }
                tex[i]=Color.Lerp(baseTone,original,skin);
            }
        }
        for(int row=366;row<394;row++)
            for(int column=10;column<112;column++)
                tex[(map.height-1-row)*map.width+column]=Color.Lerp(new Color(.28f,.087f,.106f),new Color(.73f,.33f,.39f),column/112f);
        RestoreEyeCorners(map,tex);
        FinishEyes(tex,map.width,map.height);
        map.SetPixels32(tex);
        File.WriteAllBytes("Horora_Face.png",map.EncodeToPNG());
        Object.DestroyImmediate(map);
    }
}
