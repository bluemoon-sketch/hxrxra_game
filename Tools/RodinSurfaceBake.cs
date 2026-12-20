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

    // Carry the bangs' rose shadows and highlights around the hair ties.
    static Color Rose(float t){
        var shade=new Color(.75f,.269f,.361f);
        var pink=new Color(.987f,.581f,.637f);
        var shine=new Color(1,.824f,.825f);
        return t<.75f ? Color.Lerp(shade,pink,(t-.23f)/.52f) : Color.Lerp(pink,shine,(t-.75f)*4);
    }

    // Alternating, overlapping sweeps. The stops are the heights of the
    // roots in radians around the head, each side pulling into its own tie.
    static readonly float[] Roots={1.17f,.925f,.73f,.545f,.341f,.137f,-.078f,-.306f,-.556f,-.82f,-1.12f,-1.34f,-1.51f,-1.69f,-1.87f};
    static readonly float[] Reach={4,9,13,15,17,17,16,15,12,9,5,4,4,4,4};
    static Color BackHair(Vector3 p,Color original){
        float x=Abs(p.x),z=p.z;
        float mask=Ramp(24,58,p.y)*Ramp(1366,1393,z)*Ramp(141,111,x)*Ramp(.24f,.66f,original.r);
        if(mask<=0)return original;
        float angle=Atan2(z-1490,p.y-17);
        float baseTone=.466f+.266f*Ramp(-1.05f,.6f,angle)-.112f*Pow(x/135,2);
        float shade=0,gloss=0,grain=0;
        for(int j=0;j<Roots.Length;j++){
            float side=(j%2==0?1:-1)*p.x;
            float d=side+Reach[j];
            if(d<0)continue;
            float u=Clamp01(d/(140+Reach[j]));
            float r=Roots[j];
            float span=Reach[j]+(j==0 ? 4 : Reach[j-1]);
            // Round the bend where each parting line fans out to the tie.
            float v=Min(d,span)-Pow(Max(0,12-Abs(d-span)),2)/48;
            float rise=(j==0 ? .078f : Roots[j-1]-r)*v/span+.012f*Sin(PI*v/span);
            float f=Clamp01((d-v)/120);
            float arc=Lerp(r+rise,1.04f-j*.044f,f*(1.18f-.18f*f));
            arc+=Sin(f*PI)*(.162f-.035f*j);
            arc-=.065f*Ramp(7,10,j)*Sin(f*PI);
            float a=(angle-arc)*130;
            float soft=Ramp(0,4,d)*Ramp(1,.82f,u);
            // The bottom layers fade into short, softer wisps at the nape.
            float nape=Ramp(10,12,j);
            soft*=1-.81f*nape;
            float line=.24f*Exp(-a*a/1.05f)+.093f*Exp(-a*a/31);
            float reflected=.064f*Exp(-Pow((a+10)/8,2));
            // Sweep tapered streaks along each lock. Offset their tips
            // so adjacent sections do not read as a row of parallel ribs.
            float phase=j*2.39f;
            float g=a/(1-.48f*f)+3.3f*Sin(3.5f*u+phase);
            float brush=Ramp(0,23,d)*Ramp(.98f,.64f,u);
            float strength=.76f+.24f*Sin(7*u+phase);
            float stroke=.113f*Exp(-Pow((g-9)/3.3f,2))-.060f*Exp(-Pow((g-5)/1.65f,2));
            stroke+=.079f*Exp(-Pow((g-19+4*Sin(u*5+phase))/2.5f,2));
            stroke-=.059f*Exp(-Pow((g-25+3*Cos(6*u+phase))/1.6f,2));
            stroke+=.066f*Exp(-Pow((g-33+4*Cos(4*u+phase))/4,2))*Ramp(5,8,j);
            stroke+=.07f*Exp(-Pow((g+11+5*Sin(4*u+phase))/2.5f,2))*Ramp(6,9,j);
            grain+=stroke*brush*strength*(1-.43f*nape);
            shade=Max(shade,line*soft);
            gloss=Max(gloss,reflected*soft);
        }
        float shine=Ramp(14,5,Abs(x-56+7*Sin(4*angle)+4*Sin(26*angle)+2*Cos(51*angle)+1.3f*Sin(p.x*.16f+61*angle)));
        shine*=Ramp(-.18f,.6f,angle)*Ramp(1.56f,1.14f,angle);
        return Color.Lerp(original,Rose(baseTone-shade+gloss+grain+.192f*shine),mask);
    }

    // Sweep from the part behind the fringe towards the two ties. Match
    // both atlas islands in rest space, including the short centre crease.
    static Color Crown(float x,float y){
        float a=Abs(x),u=Clamp01(a/110);
        float root=y+58;
        float value=.695f-.115f*u*u-.102f*Exp(-Pow(root/11,2)-Pow(x/20,2));
        // Follow one broad sweep into each tie, softening the inner fold
        // before it meets the shine. Keep the fine edges at the temples.
        float sweep=y+50+.29f*a-.0089f*a*a;
        float weight=Ramp(0,16,a)*Ramp(108,67,a);
        value+=weight*(.065f*Exp(-Pow((sweep+8)/7,2))
            -.080f*Exp(-sweep*sweep/34)-.092f*Exp(-sweep*sweep/2));
        float fold=y+32-.03f*a-.0065f*a*a;
        value+=Ramp(0,12,a)*Ramp(76,26,a)*(.045f*Exp(-Pow((fold+7)/6,2))
            -.068f*Exp(-fold*fold/22)-.037f*Exp(-fold*fold/2));
        float part=x-1.8f*Sin(root/12);
        value-=.125f*Exp(-part*part/4)*Ramp(-8,8,root)*Ramp(77,25,root);
        float rear=root-59+.34f*a-.005f*a*a;
        value-=.115f*Exp(-rear*rear/8)*Ramp(81,23,a);
        value+=.061f*Exp(-Pow((rear+6)/5,2));
        float width=Ramp(-11,26,root);
        float shine=Ramp(13,5,Abs(a-54+5*Sin(.17f*root)+2*Cos(.38f*root)));
        shine=Lerp(.60f*Exp(-Pow((a-51+6*Sin(.12f*root))/12,2)),shine,width);
        return Rose(value+.143f*shine*Ramp(-44,12,root));
    }

    static Color TailShade(Vector3 p,Vector3 data,Color c){
        float z=p.z,x=Abs(p.x);
        float axisX=175+53*Ramp(1610,1440,z)+41*Ramp(1400,1160,z)+33*Ramp(1190,985,z);
        float axisY=63+32*Ramp(1570,1410,z)-17*Ramp(1340,1190,z)+9*Sin((z-1300)/88)-32*Ramp(1190,985,z);
        float a=Atan2(p.y-axisY,x-axisX);
        float mix=Ramp(870,951,z);
        return Color.Lerp(c,TailColour(z,a),mix);
    }
    static Color TailColour(float z,float a){
        float twist=.51f*Sin((z-1350)/115);
        float wave=3*(a+twist)+.19f*Sin(6*a);
        float band=1545+14*Sin(a+.5f)+5*Sin(6*a);
        float glint=Ramp(18,12,Abs(z-band)+5*Cos(7*a)+3*Sin(13*a));
        float flow=.089f*Cos(wave)-.205f*Pow(.5f-.5f*Cos(wave),24);
        float value=.678f+.092f*Cos(a+.84f)+flow+.225f*glint;
        value+=.062f*Exp(-Pow(Cos(wave-.62f)/.27f,2));
        float fall=Ramp(1555,1480,z)*Ramp(1200,1320,z);
        value-=.11f*fall*Pow(.5f+.5f*Cos(2*wave+.78f),22);
        float knot=Ramp(1560,1626,z);
        value=Lerp(value,.58f+.086f*Cos(a+.91f),knot*.91f);
        return Rose(Lerp(.647f,value,.38f+.62f*Ramp(938,1160,z)));
    }

    // The sailor collar is a separate mesh. Paint the full inset in
    // rest space so that the original navy trim cannot peek through at
    // grazing angles or break the curved seam across UV islands.
    static Color UnderCollar(Vector3 p,Color original){
        float a=Abs(p.x),z=p.z;
        float aroundNeck=Ramp(1280,1306,z)*Ramp(55,40,a);
        float area=Ramp(1219,1236,z)*Ramp(1353,1340,z)*Ramp(61,50,a)
            *Ramp(30,19,p.y-42*aroundNeck);
        if(area<=0)return original;
        float line=1271-5*Ramp(0,37,a);
        float clavicle=1276+8*Ramp(0,21,a);
        float shade=Ramp(14,54,a);
        var cotton=Color.Lerp(new Color(.977f,.927f,.93f),new Color(.903f,.834f,.844f),shade);
        var chest=Color.Lerp(new Color(1,.852f,.787f),new Color(.977f,.785f,.738f),shade);
        var neck=Color.Lerp(new Color(.891f,.637f,.58f),new Color(.857f,.565f,.524f),shade);
        chest=Color.Lerp(chest,neck,Ramp(clavicle-1.7f,clavicle+2.6f,z));
        var tone=Color.Lerp(cotton,chest,Ramp(line-1,line+1,z));
        tone=Color.Lerp(tone,new Color(.79f,.51f,.47f),.54f*Exp(-Pow((z-line)/1.08f,2)));
        // All exposed skin inside the V shares the same gradient, including
        // the pale remnants of the shirt along the sides of the neck.
        return Color.Lerp(original,tone,area);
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
            if((v.z>1020 && v.z<1280 && (-v.y>28 || side>93) && side<140) ||
               (v.z>1210 && v.z<1356 && side<69 && v.y<74)){
                data[j]=Vector3.forward;
                continue;
            }
            if((v.y>0 && h>-74) || (h>165 && side<118)){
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
            if(dist>=42){
                if(v.z>1390 && side>72 && v.y > -83)data[j]=Vector3.forward;
                continue;
            }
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
            data[j]=new Vector3(u.x,u.y,Max(weight,v.z>1390 && side>72 && v.y > -83 ? .0001f : 0));
        }
        var face=Load("ArtSource/Rodin/BeforeTrim/Horora_Face.png");
        var source=Load("ArtSource/Rodin/BeforeTrim/Horora_Color.png");
        Bake("Horora_Color.png",source,mesh,data,
            (pos,d,c)=>{
                float z=pos.z;
                if(z>1219 && z<1353)c=UnderCollar(pos,c);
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
                    c=Color.Lerp(c,Color.Lerp(new Color(.975f,.927f,.93f),new Color(.893f,.814f,.822f),shadow),panel*Max(bleed,Ramp(1215,1230,z)*Ramp(1247,1238,z)*Ramp(43,24,side)));
                    // Replace the old painted shadow with a soft one that
                    // follows the outer shoulder instead of the old UV edge.
                    float front=Ramp(4,29,depth)*Ramp(37,60,side)*Ramp(148,123,side)
                        *Ramp(1167,1210,z)*Ramp(1286,1268,z);
                    float shadeUnder=Ramp(1205,1251,z-.29f*(side-80))*Ramp(23,55,depth);
                    var cotton=Color.Lerp(new Color(.97f,.92f,.93f),new Color(.87f,.81f,.84f),shadeUnder);
                    c=Color.Lerp(c,cotton,front*Ramp(-.29f,-.12f,c.b-c.r));
                    return c;
                }
                // The exposed strip under the flyaway used to sample the
                // white garment. Continue the shadow underneath the curl.
                if(z>1400 && z<1480 && Abs(pos.x)>90 && pos.y<6 && pos.y>-22){
                    float cover=Ramp(1400,1417,z)*Ramp(1480,1464,z)*Ramp(6,1,pos.y)*Ramp(-22,-12,pos.y);
                    return Color.Lerp(c,Rose(.48f+.12f*Ramp(1410,1460,z)),cover);
                }
                float crown=Ramp(1572,1610,z)*Ramp(112,76,Abs(pos.x))*Ramp(61,19,pos.y);
                if(crown>0){
                    var ground=pos.y>=0 ? BackHair(pos,c) : c;
                    return Color.Lerp(ground,Crown(pos.x,pos.y),crown);
                }
                float temple=Ramp(72,94,Abs(pos.x))*Ramp(-79,-47,pos.y)*Ramp(70,48,pos.y)
                    *Ramp(1455,1494,z)*Ramp(1630,1596,z)*Ramp(.29f,.60f,c.r);
                if(temple>0 && c.r>.29f){
                    float sweep=(z-1510-.55f*pos.y+.003f*pos.y*pos.y)*.145f;
                    float value=.54f+.17f*Ramp(1480,1580,z)+.06f*Cos(sweep)
                        -.165f*Pow(.5f-.5f*Cos(sweep),23)-.21f*Ramp(0,46,pos.y);
                    return Color.Lerp(c,Rose(value),temple);
                }
                if(pos.y>=0&&z>=1355)return BackHair(pos,c);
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
        foreach(var skin in AssetDatabase.LoadAssetAtPath<GameObject>(Hero+"Horora_Twins.fbx")
                .GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.name.StartsWith("Tail_"))){
            var tail=skin.sharedMesh;
            Bake("Horora_Color.png",Load("Horora_Color.png"),tail,
                tail.vertices.Select(v=>v.z>.0085f?Vector3.forward:Vector3.zero).ToArray(),TailShade);
        }
        Shorts();
    }

    // Fit the opaque lining to the existing leg surface. It shares the hip
    // and thigh weights even when a fall lifts the separately rigged pleats.
    public static void Shorts(){
        var map=Load("Horora_Color.png");
        if(map.width!=2048 || map.height!=2048)throw new System.InvalidOperationException("Unexpected uniform atlas size");
        // Match the UV patch in rodin_refine.fit_shorts.
        for(int y=1542;y<1694;y++)
        for(int x=194;x<290;x++){
            float light=InverseLerp(214,269,x);
            var cotton=Color.Lerp(new Color(.055f,.055f,.060f),new Color(.132f,.132f,.141f),light);
            float height=(y-1562)*.5f;
            float edge=1-Ramp(7,9,height);
            float stitch=1-Ramp(.5f,1.7f,Abs(height-6));
            cotton*=1-.095f*edge+.07f*stitch;
            cotton.a=1;
            map.SetPixel(x,y,cotton);
        }
        File.WriteAllBytes("Horora_Color.png",map.EncodeToPNG());
        Object.DestroyImmediate(map);
    }

    // Preserve the original lower atlas and add the UV ramps used by rodin_refine.py.
    public static void Swatches(){
        var source=new Texture2D(2,2,TextureFormat.RGB24,false,true);
        source.LoadImage(File.ReadAllBytes("ArtSource/Rodin/BeforeTrim/Horora_Tailor.png"));
        var cloth=new Texture2D(256,1024,TextureFormat.RGB24,false,true);
        cloth.SetPixels(0,0,256,512,source.GetPixels());
        void Palette(int y0,params Color32[] keys){
            for(int x=0;x<256;x++){
                float u=x*(keys.Length-1)/255f;
                int i=Mathf.Min(keys.Length-2,(int)u);
                var c=Color.Lerp(keys[i],keys[i+1],u-i);
                for(int y=y0;y<y0+100;y++)cloth.SetPixel(x,y,c);
            }
        }
        Palette(512,new Color32(125,38,57,255),new Color32(190,69,93,255),new Color32(224,107,128,255),new Color32(250,147,160,255),new Color32(255,205,206,255));
        // Three hair islands above the garment palette. Their edges turn
        // with the lock so the terminator stays attached in profile.
        for(int y=616;y<1024;y++)
        for(int x=0;x<256;x++){
            int layer=Min(x/85,2);
            float s=(x+.5f-42.5f-85*layer)/35f;
            float u=Sin(Clamp(s,-1,1)*1.57079633f);
            float z=y+.5f+680;
            float t=Ramp(1390,1625,z);
            float edge=Abs(s);
            float value=.78f-.075f*u-.077f*t-.051f*Ramp(1447,1394,z);
            value-=.15f*Ramp(.42f,.91f,edge)+.20f*Ramp(.81f,.99f,edge);
            value-=.074f*Ramp(.19f,.68f,s)*Ramp(1558,1455,z);
            value+=layer==2?.028f:layer==1?-.041f:0;
            // Stagger the tips of the shine and let the narrow reflections
            // continue a little farther along the growth direction.
            float a=u+.17f*layer;
            float band=1540+layer*4+2*Cos(a*4)+1.3f*Sin(8*a);
            float half=14+3*Cos(a*6.5f)+1.8f*Sin(15*a);
            float streak=Exp(-Pow((s+.37f-.05f*Cos(t*4))/.082f,2));
            float gleam=Ramp(half+3,half-2,Abs(z-band)-6*streak)*Ramp(.88f,.56f,edge);
            value+=.21f*gleam+.061f*streak*Ramp(1420,1520,z);
            float ridge=.36f-.13f*Cos(t*3+layer);
            value-=.075f*Exp(-Pow((s-ridge)/.062f,2))*Ramp(1405,1440,z)*Ramp(1590,1543,z);
            value-=.085f*Ramp(.43f,.76f,s)*Ramp(1610,1560,z);
            value-=.115f*Exp(-Pow((s-.70f)/.055f,2))*Ramp(1400,1460,z);
            value+=.04f*Exp(-Pow((s-ridge+.08f)/.065f,2));
            // Ease the rolled edges of the high temple locks into the crown.
            // Keep the original shading across the front shine and the tips.
            float root=Ramp(1565,1598,z);
            value=Lerp(value,.691f-.020f*u+.40f*(value-.68f),root);
            cloth.SetPixel(x,y,cloth.GetPixel(RoundToInt(255*Clamp01(value)),540));
        }
        // The first 64 rows retain the ramp used on the fine lower ends.
        var locks=new Texture2D(512,1024,TextureFormat.RGB24,false,true);
        for(int j=0;j<1024;j++)
        for(int i=0;i<512;i++){
            float u=(i+.5f)/512;
            float z=850+(j+.5f)*850/1024;
            var c=j<64?cloth.GetPixel(i/2,540):TailColour(z,(u-.5f)*2*PI);
            locks.SetPixel(i,j,c);
        }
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
                // Fade the exposed underside into the neck before the
                // projection turns back onto itself behind the ear.
                float jaw=Ramp(248,293,v);
                float wrap=Ramp(82-45*jaw,116-46*jaw,a);
                var nape=Color.Lerp(new Color(.865f,.54f,.504f),new Color(.835f,.537f,.485f),Ramp(239,288,v));
                var temple=Color.Lerp(nape,Rose(.39f),Ramp(230,192,v)*Ramp(98,119,a));
                baseTone=Color.Lerp(baseTone,temple,wrap);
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
        // Match the top projection in rodin_refine.cut_mask.
        for(int y=340;y<860;y++)
            for(int x=100;x<892;x++)
                tex[y*map.width+x]=Crown((x+.5f-496)/3,(y+.5f-765)/3);
        RestoreEyeCorners(map,tex);
        FinishEyes(tex,map.width,map.height);
        map.SetPixels32(tex);
        File.WriteAllBytes("Horora_Face.png",map.EncodeToPNG());
        Object.DestroyImmediate(map);
    }
}
