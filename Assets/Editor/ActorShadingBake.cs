using System.IO;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

// Authoring data for ActorToon.hlsl. No runtime mesh reads or texture generation.
public static class ActorShadingBake {
    const string Folder = "Assets/Game/Art/ActorShading/";
    const int Size = 512;

    public static void Bind(Material material,string face=null) {
        material.SetTexture("_ActorLUT",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"ActorLightLUT.png"));
        if(face!=null)
            material.SetTexture("_FaceMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+face+"FaceMap.png"));
    }

    [MenuItem("Horora/Character/Bake face maps and light ramps")]
    public static void Bake() {
        Directory.CreateDirectory(Folder);
        BakeLut();
        Portrait("Horora", .51f, .215f, .18f, .46f, .10f);
        Portrait("Ponyeo", .47f, .226f, .13f, .37f, .06f);
        Portrait("Sujin", .49f, .246f, .16f, .32f, .15f);

        // Bind-space facial ellipses in metres. The centre is at eye level.
        const string ward = "Art/Hospital/Monsters/";
        const string upper = ward+"UpperWard/";
        const string beds = "Resources/LandingPatients/";
        Atlas(ward+"WardPatient", new Face(.076f,1.90f,.565f,.146f,.189f, .16f,-14));
        Atlas(ward+"Crawler", new Face(.018f,.236f,.371f,.111f,.146f, .122f));
        Atlas(ward+"Matron", new Face(.004f,1.859f,.104f,.137f,.18f,.133f));
        Atlas(ward+"Warden", new Face(0,3.02f,.449f,.202f,.274f,.20f),
            new Face(-.335f,2.965f,.325f,.177f,.232f,.19f,0,-28),
            new Face(.335f,2.965f,.325f,.177f,.232f,.19f,0,28));
        Atlas(upper+"Internist", new Face(.422f,1.867f,.357f,.151f,.15f,.136f,32,32));
        Atlas(upper+"Surgeon", new Face(-.168f,2.16f,.567f,.181f,.202f,.16f,-20));
        Atlas(upper+"IVPatient", new Face(-.055f,1.677f,.054f,.114f,.154f,.106f,22));
        Atlas(upper+"CastPatient", new Face(-.153f,1.598f,.312f,.14f,.155f,.13f,-25,33));
        Atlas(upper+"OxygenPatient", new Face(.054f,1.469f,.532f,.147f,.167f,.134f,15));
        Atlas(upper+"SpiderPatient", new Face(.019f,1.47f,.496f,.123f,.161f,.124f,0,-23));
        Atlas(beds+"Clutch", new Face(.008f,1.789f,.058f,.117f,.15f,.13f));
        Atlas(beds+"Suture", new Face(-.017f,1.596f,.031f,.112f,.136f,.13f));
        Atlas(beds+"Ribs", new Face(.013f,1.759f,.065f,.106f,.122f,.115f));
        Atlas(beds+"Jaw", new Face(0,1.673f,.061f,.119f,.132f,.14f));
        Atlas("Resources/Spiderling", new Face(.018f,.127f,.218f,.094f,.084f,.101f));
        Atlas("Resources/Flashback/Room/Mesh/Mackerel", new Face(.028f,.162f,.161f,.064f,.06f,.054f,0,15));
    }

    static float Ease(float a,float b,float x) => SmoothStep(0,1,InverseLerp(a,b,x));
    static float Oval(float x,float y) => 1-Ease(.50f,1,x*x+y*y);

    // RG are light thresholds from opposite sides, B protects the eyes,
    // A is coverage. Lower thresholds stay lit longer as a head turns.
    static Color Features(float x,float y,float spacing,float width,float height,float fringe,float nose) {
        float u=Abs(x);
        float eye=Oval((u-spacing)/width,y/height);
        float cheek=Oval((u-.44f)/.42f,(y-.29f)/.27f);
        float bridge=Oval(x/.105f,(y-.185f)/.19f);
        float brow=Ease(fringe-.13f,fringe+.04f,-y+.105f*u+.04f*Sin(10*x));
        float contour=.31f+.27f*u*u+.16f*Ease(.46f,.91f,y)+.40f*brow
                      -.086f*cheek-.09f*bridge-.16f*eye;
        float turn=x*.425f+nose*Sign(x)*Oval(u/.21f,(y-.28f)/.103f);
        return new Color(Clamp01(contour-turn),Clamp01(contour+turn),eye,1);
    }

    static void Portrait(string name,float spacing,float width,float height,float fringe,float nose) {
        const int n=256;
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++) {
            float u=(x+.5f)*2/n-1, v=1-(y+.5f)*2/n;
            pixels[y*n+x]=Features(u,v,spacing,width,height,fringe,nose);
        }
        Save(name+"FaceMap",pixels,n,n);
    }

    readonly struct Face {
        readonly Matrix4x4 local;
        public Face(float x,float y,float z,float w,float h,float depth,float roll=0,float yaw=0) {
            local=Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.Euler(0,yaw,roll),new Vector3(w,h,depth)).inverse;
        }
        public Color Sample(Vector3 point) {
            var p=local.MultiplyPoint3x4(point);
            float mask=(1-Ease(.64f,1.38f,p.x*p.x+p.y*p.y))*Ease(-.44f,.39f,p.z)*(1-Ease(1.35f,1.94f,p.z));
            if(mask<=0)return Color.clear;
            Color c=Features(p.x,-p.y,.41f,.25f,.167f,.45f,.12f);
            c.a=mask;
            return c;
        }
    }

    // Rasterise the front of each head into the existing, often fragmented UV0.
    static void Atlas(string path,params Face[] faces) {
        string name=Path.GetFileName(path);
        bool cat=name=="Mackerel";
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/"+path+(cat?".fbx":".prefab"));
        var skin=prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var mesh=skin.sharedMesh;
        var vertices=mesh.vertices;
        var uv=mesh.uv;
        var triangles=mesh.triangles;
        var data=new Color[vertices.Length];
        for(int i=0;i<vertices.Length;i++) {
            Vector3 point=cat?skin.transform.TransformPoint(vertices[i]):vertices[i];
            foreach(var face in faces) {
                Color c=face.Sample(point);
                if(c.a>data[i].a)data[i]=c;
            }
            uv[i]=uv[i]*Size-Vector2.one*.5f;
        }
        var pixels=new Color32[Size*Size];
        for(int i=0;i<triangles.Length;i+=3) {
            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
            if(data[a].a+data[b].a+data[c].a<=0)continue;
            var lo=Vector2.Min(uv[a],Vector2.Min(uv[b],uv[c]));
            var hi=Vector2.Max(uv[a],Vector2.Max(uv[b],uv[c]));
            var u=uv[b]-uv[a];var v=uv[c]-uv[a];
            float det=u.x*v.y-u.y*v.x;
            if(Abs(det)<.00001f)continue;
            for(int y=Max(0,CeilToInt(lo.y));y<=Min(Size-1,FloorToInt(hi.y));y++)
            for(int x=Max(0,CeilToInt(lo.x));x<=Min(Size-1,FloorToInt(hi.x));x++) {
                var q=new Vector2(x,y)-uv[a];
                float s=(q.x*v.y-q.y*v.x)/det,t=(u.x*q.y-u.y*q.x)/det;
                if(s<0||t<0||s+t>1)continue;
                Color sample=data[a]*(1-s-t)+data[b]*s+data[c]*t;
                int index=y*Size+x;
                if(sample.a*255>pixels[index].a)pixels[index]=sample;
            }
        }
        if(!System.Array.Exists(pixels,p=>p.a>0))
            throw new System.InvalidOperationException("No face coverage for "+path+". Check the bind pose and UVs.");
        // Extrude one texel across UV seams, keeping disjoint islands separate.
        var padded=(Color32[])pixels.Clone();
        for(int i=Size;i<pixels.Length-Size;i++) {
            if(pixels[i].a!=0||i%Size==0||i%Size==Size-1)continue;
            foreach(int j in Neighbours)if(pixels[i+j].a>padded[i].a)padded[i]=pixels[i+j];
        }
        Save(name+"FaceMap",padded,Size,Size);
    }
    static readonly int[] Neighbours={-1,1,-Size,Size};

    // Each pair is a warm and a cool ramp, in linear RGB. Alpha stores
    // the strength of the specular lobe at that point on the ramp.
    static void BakeLut() {
        var pixels=new Color32[256*16];
        void Row(int id,Color shadow,Color mid,float split,float feather,float spec) {
            for(int i=0;i<256;i++) {
                float x=i/255f;
                Color c=Color.Lerp(shadow,mid,Ease(split-feather,split+feather,x));
                c=Color.Lerp(c,Color.white,Ease(.79f-feather,.79f+feather,x));
                c.a=spec*Ease(split-.04f,.84f,x);
                pixels[id*256+i]=c;
            }
        }
        Row(0,new Color(.74f,.43f,.45f),new Color(.98f,.81f,.76f),.41f,.045f,.08f); // face
        Row(1,new Color(.62f,.39f,.57f),new Color(.93f,.75f,.85f),.45f,.04f,.09f);
        Row(2,new Color(.43f,.22f,.34f),new Color(.91f,.66f,.71f),.50f,.020f,.95f); // hair
        Row(3,new Color(.32f,.20f,.45f),new Color(.76f,.61f,.87f),.53f,.022f,.82f);
        Row(4,new Color(.34f,.29f,.44f),new Color(.85f,.76f,.78f),.51f,.026f,.32f); // cloth
        Row(5,new Color(.24f,.29f,.51f),new Color(.68f,.69f,.88f),.55f,.025f,.28f);
        Row(6,new Color(.73f,.43f,.43f),new Color(.98f,.79f,.75f),.46f,.055f,.14f); // skin
        Row(7,new Color(.61f,.37f,.52f),new Color(.91f,.73f,.85f),.48f,.056f,.11f);
        Row(8,new Color(.16f,.099f,.14f),new Color(.66f,.54f,.55f),.51f,.042f,.69f); // ward
        Row(9,new Color(.081f,.10f,.19f),new Color(.47f,.54f,.71f),.55f,.035f,.81f);
        Row(10,new Color(.33f,.16f,.17f),new Color(.86f,.65f,.60f),.45f,.061f,.51f); // ward face
        Row(11,new Color(.18f,.18f,.34f),new Color(.71f,.68f,.87f),.48f,.055f,.53f);
        Row(12,new Color(.47f,.29f,.34f),new Color(.81f,.69f,.77f),.51f,.047f,.20f); // apparition
        Row(13,new Color(.23f,.33f,.53f),new Color(.64f,.81f,.88f),.54f,.046f,.24f);
        Row(14,new Color(.69f,.47f,.52f),new Color(.94f,.84f,.82f),.41f,.32f,0); // fingers
        Row(15,new Color(.62f,.44f,.57f),new Color(.89f,.79f,.87f),.43f,.31f,0);
        Save("ActorLightLUT",pixels,256,16);
    }

    static void Save(string name,Color32[] pixels,int w,int h) {
        string path=Folder+name+".png";
        var texture=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        try {
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
        } finally { Object.DestroyImmediate(texture); }
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture=false;
        importer.alphaIsTransparency=false;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled=w==h;
        importer.filterMode=FilterMode.Bilinear;
        importer.wrapMode=TextureWrapMode.Clamp;
        importer.SaveAndReimport();
    }
}
