using UnityEngine;
using UnityEditor;
using System.IO;
using static UnityEngine.Mathf;

public sealed partial class UpperWardRig {
    // Generate a separate linear detail layer in bind space so the stains follow
    // the skin, across UV islands and through all poses. The base art stays intact.
    static Color32 Stain(Vector3 p,Kind patient){
        bool cast=patient==Kind.CastPatient,iv=patient==Kind.IVPatient;
        float x=p.x,y=p.y,z=p.z;
        float Noise(float f)=>PerlinNoise(37+(x+.71f*z)*f,11+(y-.38f*z)*f);
        float coarse=Noise(8), mid=Noise(31), fine=Noise(115), grit=Noise(291);
        float ragged=.61f*(mid-.5f)+.47f*(fine-.5f)+.37f*(grit-.5f);
        float Ramp(float v)=>SmoothStep(0,1,Clamp01(v));
        float Patch(float a,float b,float c,float w,float h,float d){
            float u=(x-a)/w,v=(y-b)/h,r=(z-c)/d;
            return Clamp01(1.15f-.72f*(u*u+v*v+r*r));
        }
        if(patient==Kind.SpiderPatient){
            // The gown continues over the horizontal abdomen. Break up the
            // projection there and carry heavier grime along the hanging edge.
            float grain=PerlinNoise(17+z*58,5+(x-y*.8f)*58);
            float weave=ragged+.51f*(grain-.5f);
            float gown=Ramp((.41f-Abs(x))*13)*Ramp((1.36f-y)*16)*Ramp((y-.37f)*9);
            float edge=gown*Ramp((.73f-y)*5);
            float cheek=Max(Patch(-.087f,1.477f,.574f,.036f,.067f,.06f),
                Max(.61f*Patch(.043f,1.424f,.588f,.047f,.042f,.04f),
                    .54f*Patch(.016f,1.537f,.59f,.071f,.06f,.06f)));
            float grime=Clamp01(.19f+.4f*coarse+weave+.32f*edge);
            Color shade=Color.Lerp(Color.white,new Color(.39f,.262f,.17f),
                grime*(.4f+.56f*gown+.45f*cheek));
            float muck=Max(Max(Patch(.095f,1.19f,.293f,.106f,.14f,.10f),
                               Patch(-.052f,1.105f,.538f,.091f,.15f,.084f)),
                           Max(Patch(.204f,.877f,-.07f,.124f,.18f,.21f),
                               Patch(-.17f,.773f,-.418f,.126f,.12f,.193f)));
            float mottling=Max(muck,cheek*.79f)+.44f*edge+weave+.51f*(coarse-.5f);
            var earth=Color.Lerp(new Color(.24f,.187f,.15f),new Color(.31f,.171f,.083f),gown);
            shade*=Color.Lerp(Color.white,earth,Ramp((mottling-.19f)*1.9f));
            float soot=Ramp((mottling-.72f)*2.9f);
            float flecks=Ramp((grit+.35f*grain+.24f*mid-1.07f)*14);
            shade*=Color.Lerp(Color.white,new Color(.044f,.037f,.034f),
                Max(soot,flecks*(.29f+.48f*gown)));
            // A little dried blood at the lip and below the neckline.
            float rust=Max(Patch(-.009f,1.43f,.607f,.009f,.033f,.026f),
                           Patch(.035f,1.173f,.537f,.027f,.042f,.049f));
            shade*=Color.Lerp(Color.white,new Color(.28f,.066f,.044f),rust*Ramp((rust+weave-.43f)*3));
            return new Color(shade.r*.5f,shade.g*.5f,shade.b*.5f,1);
        }
        float cloth=Ramp((y-.53f)*15)*Ramp((.32f-Abs(x))*19)*Ramp((.48f-z)*13);
        float extremity=Max(Ramp((.24f-y)*6),Ramp((Abs(x)-.27f)*10)*Ramp((.75f-y)*3));
        float hem=cloth*Ramp((.78f-y)*5);
        float hose=cast||iv?0:Ramp((z-.49f)*15)*Ramp((1.3f-y)*9);
        if(iv){
            cloth=Ramp((.15f-Abs(x))*30)*Ramp((y-.48f)*17)*Ramp((1.51f-y)*18);
            extremity=Max(extremity,Max(Ramp((y-1.95f)*13),Ramp((-x-.13f)*36)*Ramp((1.21f-y)*5)));
        }
        if(cast){
            cloth=Max(cloth,Ramp((-x-.12f)*17)*Ramp((z-.02f)*8));
            hem=Max(hem,cloth*Ramp((.69f-y)*3));
        }
        float soil=Clamp01(.17f+.54f*coarse+ragged+.52f*hem+.43f*extremity);
        Color tint=Color.Lerp(Color.white,new Color(.32f,.227f,.135f),soil*(.58f+.37f*cloth));
        float bruise=Ramp((coarse+.55f*mid+.54f*ragged-.68f)*2.5f)*(1-cloth);
        tint*=Color.Lerp(Color.white,new Color(.34f,.26f,.45f),bruise);
        float pool=Max(Patch(-.135f,1.23f,.218f,.10f,.18f,.24f),
            Patch(.145f,.83f,.17f,.084f,.125f,.142f));
        pool=Max(pool,Max(Patch(.13f,1.35f,-.07f,.143f,.14f,.23f),
            Patch(-.115f,.71f,-.14f,.13f,.11f,.15f)));
        pool=Max(pool,Max(Patch(.112f,1.26f,.644f,.08f,.095f,.11f),
            Patch(-.021f,1.49f,.535f,.064f,.075f,.143f)));
        pool=Max(pool,Max(Patch(-.356f,.8f,.268f,.076f,.11f,.12f),
            Patch(.408f,1.02f,.237f,.076f,.13f,.15f)));
        float dripX=x+.013f*(mid-.5f)+.008f*Sin(y*31)+.005f*(fine-.5f);
        float Drip(float u,float top,float bottom,float w){
            float k=InverseLerp(bottom,top,y);
            return Ramp((y-bottom)*90)*Ramp((top-y)*28)*Ramp((w*(.36f+k)-Abs(dripX-u))*440);
        }
        float run=z>0?Max(Drip(-.14f,1.26f,.70f,.014f),Drip(-.092f,1.22f,.92f,.009f)):
            Max(Drip(.123f,1.38f,.72f,.012f),Drip(.07f,1.31f,.99f,.008f));
        if(cast){
            // Seepage through the eye wrap and the torn ridges of the plaster.
            float band=Abs(Sin(21*y+4*x+2*z+.85f*mid));
            pool=Max(Patch(-.219f,1.537f,.376f,.082f,.048f,.097f),
                Patch(-.115f,1.488f,.36f,.055f,.057f,.087f));
            pool=Max(pool,Max(Patch(.19f,1.33f,.076f,.095f,.16f,.117f),
                Patch(.029f,.87f,.22f,.105f,.17f,.16f)));
            pool=Max(pool,Max(Patch(-.29f,.86f,.28f,.19f,.32f,.24f)*(.66f+.55f*band),
                Patch(-.235f,.32f,.405f,.182f,.226f,.18f)*(.65f+.58f*band)));
            pool=Max(pool,Max(Patch(.018f,1.14f,-.13f,.18f,.18f,.13f),Patch(.295f,.50f,.17f,.09f,.071f,.14f)));
            run=z>0?Max(Drip(-.215f,1.55f,1.302f,.012f),Drip(.042f,.846f,.55f,.015f)):
                Max(Drip(.023f,1.17f,.63f,.013f),Drip(-.053f,1.12f,.89f,.009f));
        }else if(iv){
            // A sickly mouth, a stained feeding line and old punctures along the forearm.
            float throat=Patch(.01f,1.48f,.112f,.084f,.174f,.12f);
            pool=Max(Patch(-.045f,1.24f,.126f,.075f,.185f,.12f),throat);
            pool=Max(pool,Max(Patch(.094f,1.81f,-.006f,.063f,.116f,.08f),
                Patch(-.171f,1.025f,.102f,.053f,.10f,.083f)));
            pool=Max(pool,Max(Patch(.093f,.673f,.068f,.089f,.152f,.099f),
                Patch(.051f,1.258f,-.092f,.115f,.165f,.107f)));
            pool=Max(pool,Max(Patch(.275f,1.762f,0,.09f,.072f,.08f),
                Patch(-.082f,.39f,-.025f,.063f,.11f,.095f)));
            run=z>0?Max(Drip(-.043f,1.50f,.68f,.012f),Drip(.013f,1.55f,.95f,.017f)):
                Max(Drip(.068f,1.27f,.61f,.01f),Drip(.022f,1.19f,.85f,.014f));
            tint*=Color.Lerp(Color.white,new Color(.48f,.56f,.19f),throat);
        }
        // Narrow broken lacerations and dark rims in the mottled skin.
        float ridge=Abs(Sin(39*y+17*x+11*z+2.3f*coarse+.68f*mid+.38f*fine));
        float wound=Ramp((.22f-ridge)*8)*Ramp((coarse+.58f*mid-.89f)*6)*(1-.9f*cloth);
        pool=Max(pool,wound);
        tint*=Color.Lerp(Color.white,new Color(.43f,.23f,.29f),Ramp((.43f-ridge)*3)*bruise);
        float stain=Max(run*cloth,pool+.84f*ragged);
        float dots=Ramp((fine+.42f*grit+.16f*mid+.18f*pool-1.12f)*14);
        float blood=Max(dots,Max(Ramp((stain-.32f)*3.6f),extremity*Ramp((mid+ragged-.39f)*4)));
        tint*=Color.Lerp(Color.white,new Color(.52f,.091f,.046f),Clamp01(blood+.52f*pool));
        float crust=Max(Ramp((stain-.60f)*4),Max(Ramp((soil+ragged-.96f)*4),hose*Ramp((mid+.4f*grit-.73f)*4)));
        tint*=Color.Lerp(Color.white,new Color(.14f,.092f,.088f),crust);
        // Carbon-black discharge, independent of the rust-coloured wound layer.
        // A washed halo around each stain lets the fabric show between dense runs.
        float front=Ramp((z+.01f)*14);
        float u0=iv?.064f:cast?-.085f:.082f;
        float u1=iv?-.083f:cast?.152f:-.114f;
        float upper=iv?1.408f:cast?1.16f:1.075f;
        float inkFront=Max(Patch(u0,upper,iv?.135f:.19f,.087f,.124f,.15f),
            Patch(u1,.68f,iv?.085f:.14f,.058f,.074f,.136f));
        float inkBack=Max(Patch(u1,1.36f,iv?-.076f:-.12f,.107f,.137f,.166f),
            Patch(u0,.91f,-.135f,.07f,.079f,.108f));
        float source=Lerp(inkBack,inkFront,front);
        float trails=Lerp(Max(Drip(u1,1.41f,.72f,.011f),Drip(u1+.041f,1.36f,1.076f,.006f)),
            Max(Drip(u0,upper+.04f,.59f,.009f),Drip(u0-.027f,upper,upper-.23f,.005f)),front);
        float specks=Ramp((Noise(64)+.19f*grit+.13f*mid+.16f*source-.973f)*24);
        float blot=source+ragged*1.24f;
        float ink=Max(trails,Max(specks,Ramp((blot-.39f)*4)));
        float fabric=cloth;
        if(cast)fabric=Max(fabric,Patch(-.24f,.63f,.33f,.22f,.63f,.23f));
        if(iv)fabric=Max(fabric,Patch(.012f,1.405f,.088f,.14f,.115f,.135f));
        tint*=Color.Lerp(Color.white,new Color(.031f,.029f,.036f),
            fabric*Clamp01(ink+.43f*Ramp((blot-.13f)*2.1f)+hem*mid*.5f));
        return new Color(tint.r*.5f,tint.g*.5f,tint.b*.5f,1);
    }

    [MenuItem("Horora/Hospital/Bake 2F patient stains")]
    public static void BakeStains(){
        foreach(var patient in new[]{Kind.OxygenPatient,Kind.IVPatient,Kind.CastPatient,Kind.SpiderPatient})
            BakeStains(patient);
    }
    static void BakeStains(Kind patient){
        const int size=2048;
        string file=Base+"/"+patient+"/"+patient;
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(file+".asset");
        var pts=mesh.vertices;
        var uv=mesh.uv;
        var tris=mesh.triangles;
        var data=new Color32[size*size];
        for(int i=0;i<uv.Length;i++)uv[i]=uv[i]*size-Vector2.one*.5f;
        float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        for(int i=0;i<tris.Length;i+=3){
            int a=tris[i],b=tris[i+1],c=tris[i+2];
            var lo=Vector2.Min(uv[a],Vector2.Min(uv[b],uv[c]));
            var hi=Vector2.Max(uv[a],Vector2.Max(uv[b],uv[c]));
            var ab=uv[b]-uv[a];var ac=uv[c]-uv[a];
            float area=Cross(ab,ac);
            if(Abs(area)<.00001f)continue;
            for(int y=Max(0,CeilToInt(lo.y));y<=hi.y&&y<size;y++)
            for(int x=Max(0,CeilToInt(lo.x));x<=hi.x&&x<size;x++){
                var q=new Vector2(x,y)-uv[a];
                float u=Cross(q,ac)/area,v=Cross(ab,q)/area;
                if(u>=0&&v>=0&&u+v<=1)data[y*size+x]=Stain(pts[a]*(1-u-v)+pts[b]*u+pts[c]*v,patient);
            }
        }
        // Bleed edges into atlas gutters to avoid pale lines at lower mip levels.
        var next=new Color32[data.Length];
        for(int pass=0;pass<6;pass++){
            for(int i=0;i<data.Length;i++){
                Color32 pixel=data[i];
                if(pixel.a==0&&i>=size&&i<data.Length-size){
                    pixel=data[i-1];
                    if(pixel.a==0)pixel=data[i+1];
                    if(pixel.a==0)pixel=data[i-size];
                    if(pixel.a==0)pixel=data[i+size];
                }
                next[i]=pixel;
            }
            (data,next)=(next,data);
        }
        for(int i=0;i<data.Length;i++)if(data[i].a==0)data[i]=new Color32(128,128,128,255);
        var texture=new Texture2D(size,size,TextureFormat.RGB24,false,true);
        texture.SetPixels32(data);texture.Apply();
        string path=file+"_Grime.png";
        File.WriteAllBytes(path,texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture=false;
        importer.textureCompression=TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        var material=AssetDatabase.LoadAssetAtPath<Material>(file+".mat");
        material.SetTexture("_DetailAlbedoMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        material.EnableKeyword("_DETAIL_MULX2");
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
    }
}
