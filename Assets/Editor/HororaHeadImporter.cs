using System;
using System.IO;
using System.Linq;
using Ponyeo;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;

// The .horora file is the original unpacked Tripo GLB. Process it in the editor
// so a build never needs FBX read/write, GLB parsing or a per-player mesh copy.
[ScriptedImporter(12,"horora")]
public sealed class HororaHeadImporter : ScriptedImporter {
    [Serializable] class Layout { public View[] bufferViews; }
    [Serializable] class View { public int byteOffset,byteLength; }

    public override void OnImportAsset(AssetImportContext ctx){
        T Source<T>(string path) where T:UnityEngine.Object {
            ctx.DependsOnArtifact(path);
            return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidDataException(path);
        }
        T Save<T>(string name,T item) where T:UnityEngine.Object {
            item.name=name;
            ctx.AddObjectToAsset(name,item);
            return item;
        }
        var model=Source<GameObject>("Assets/Game/Art/Rodin/Horora_Twins.fbx");
        var forest=Source<GameObject>("Assets/Game/Resources/Forest/Forest.fbx");
        var rain=Source<GameObject>("Assets/Game/Resources/Rain/Rain.fbx");
        var data=Save("HororaHead",ScriptableObject.CreateInstance<HororaHead>());
        ctx.SetMainObject(data);
        data.uniform=Save("Sailor",Costume(model));
        data.trim=Save("Trim",Costume(model,true));
        data.forest=Save("Forest",Costume(forest));
        data.rain=Save("Rain",Costume(rain));
        data.hands=Save("Hands",Costume(rain,true));

        var hair=Source<TextAsset>("Assets/Game/Art/HororaTail.bytes");
        var original=Decode(File.ReadAllBytes(ctx.assetPath),false);
        var pony=Decode(hair.bytes,true);
        data.albedo=Save("Tripo",original.texture);
        data.shader=Source<Shader>("Assets/Game/Art/HororaHead.shader");
        data.tailAlbedo=Save("TailColor",pony.texture);

        // Keep the exact positions, UVs and normals of the face, bangs and crown.
        var indices=KeepHead(original,out var sideLocks);
        int[] retained=indices.Distinct().OrderBy(i=>i).ToArray();
        int[] map=new int[original.p.Length];
        int count=retained.Length+2*pony.p.Length;
        var positions=new Vector3[count];
        var normals=new Vector3[count];
        var uv=new Vector2[count];
        var rest=new Vector4[count];
        var weights=new BoneWeight[count];
        for(int i=0;i<retained.Length;i++){
            int src=retained[i];
            map[src]=i;
            positions[i]=original.p[src];
            normals[i]=original.n[src];
            uv[i]=original.uv[src];
            var point=ToMetres(positions[i]);
            float clearance=ForeheadClearance(point);
            rest[i]=new Vector4(point.x,point.y,point.z,-ForeheadMask(point,clearance));
            weights[i]=HairWeights(point,false,sideLocks[src],clearance);
        }
        for(int i=0;i<indices.Length;i++)indices[i]=map[indices[i]];

        var locks=new int[pony.ids.Length*2];
        for(int copy=0;copy<2;copy++){
            int start=retained.Length+copy*pony.p.Length;
            float side=copy==0?1:-1;
            for(int i=0;i<pony.p.Length;i++){
                int dst=start+i;
                var v=PlaceTail(pony.p[i],side);
                rest[dst]=new Vector4(v.x,v.y,v.z,TailLight(pony.p[i]));
                positions[dst]=TailPosition(v);
                uv[dst]=pony.uv[i];
                normals[dst]=TailNormal(pony.p[i],pony.n[i],side);
                weights[dst]=CurlWeights(pony.p[i],side,HairWeights(v,true));
            }
            for(int i=0;i<pony.ids.Length;i+=3){
                int dst=copy*pony.ids.Length+i;
                locks[dst]=start+pony.ids[i];
                locks[dst+1]=start+pony.ids[i+2-copy];
                locks[dst+2]=start+pony.ids[i+1+copy];
            }
        }
        var body=model.transform.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
        // Two bind frames on Head keep the collar inset locked to the jaw.
        var strand=new[]{
            "1","_Flow01","_Flow02","_Flow03","2",
            "_FlowMid05","_Flow05","_FlowMid06","_Flow06","_FlowMid07","_Flow07","_FlowMid08","3",
            "_FlowMid09","_Flow09","_FlowMid10","4_Follow","_FlowMid11","_Flow11","_FlowMid12","4",
            "_FlowMid13","_Flow13","_FlowMid14","5_Follow","_FlowMid15","_Flow15","_FlowMid16","5"
        };
        data.joints=new[]{"Head","Head"}.Concat(strand.Select(n=>"Hair_L"+n))
            .Concat(strand.Select(n=>"Hair_R"+n)).ToArray();
        var bind=body.sharedMesh.bindposes;
        var bones=body.bones;
        var transforms=model.GetComponentsInChildren<Transform>(true);
        var poses=new Matrix4x4[HororaHead.CurlStart+HororaHead.CurlCount];
        // GLB -> metres (same uniform fit as TryOn.blend) -> FBX bind frame.
        var fit=new Matrix4x4(new Vector4(0,0,.606f,0),new Vector4(0,.606f,0,0),
            new Vector4(.606f,0,0,0),new Vector4(0,1.055f,.008f,1));
        var fbx=Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(90,0,0),Vector3.one*.01f);
        int head=Array.FindIndex(bones,b=>b.name=="Head");
        poses[0]=bind[head]*fbx*fit;
        poses[1]=bind[head]*fbx*Matrix4x4.Scale(new Vector3(.89f,1,.63f))*fit;
        // Put each joint at the centre of its actual patch of hair in head space.
        var pivots=data.fringePivots=new Vector3[HororaHead.FringeCount];
        var mass=new float[pivots.Length];
        for(int i=0;i<retained.Length;i++){
            var bw=weights[i];
            var point=poses[0].MultiplyPoint3x4(positions[i]);
            void Add(int bone,float w){
                int j=bone-HororaHead.FringeStart;
                if(j<0||w<=0)return;
                pivots[j]+=point*w;
                mass[j]+=w;
            }
            Add(bw.boneIndex0,bw.weight0);Add(bw.boneIndex1,bw.weight1);
            Add(bw.boneIndex2,bw.weight2);Add(bw.boneIndex3,bw.weight3);
        }
        for(int j=0;j<pivots.Length;j++){
            if(mass[j]<=0)throw new InvalidDataException("Unweighted fringe joint "+j);
            pivots[j]/=mass[j];
            poses[HororaHead.FringeStart+j]=Matrix4x4.Translate(-pivots[j])*poses[0];
        }
        for(int side=0;side<2;side++){
            int start=2+side*HororaHead.TailCount;
            int first=2+side*strand.Length;
            int anchor=Array.FindIndex(bones,b=>b.name==data.joints[first]);
            // Intermediate flow bones exist in the FBX but not in the body skin.
            var basis=bones[anchor].localToWorldMatrix*bind[anchor]*fbx*fit;
            for(int k=0;k<strand.Length;k++){
                string name=data.joints[first+k];
                var joint=Array.Find(transforms,b=>b.name==name);
                if(!joint)throw new InvalidDataException("Missing tail joint "+name);
                poses[start+k]=joint.worldToLocalMatrix*basis;
            }
            // Seven additional tip links extend beyond the last animation guide.
            for(int k=strand.Length;k<HororaHead.TailCount;k++)
                poses[start+k]=Matrix4x4.Translate(-HororaHead.TipStep)*poses[start+k-1];
        }
        data.curlPivots=new Vector3[HororaHead.CurlCount];
        for(int i=0;i<HororaHead.CurlCount;i++){
            int branch=i/HororaHead.CurlRows;
            var anchor=poses[HororaHead.CurlAnchor(branch)];
            var point=PlaceTail(curlPath[i%curlPath.Length],branch<2?-1:1);
            var pivot=anchor.MultiplyPoint3x4(TailPosition(point));
            data.curlPivots[i]=pivot;
            poses[HororaHead.CurlStart+i]=Matrix4x4.Translate(-pivot)*anchor;
        }
        var mesh=Save("Head",new Mesh{indexFormat=IndexFormat.UInt32});
        mesh.vertices=positions;
        mesh.normals=normals;
        mesh.uv=uv;
        mesh.SetUVs(1,rest);
        mesh.bindposes=poses;
        mesh.boneWeights=weights;
        mesh.subMeshCount=2;
        mesh.SetTriangles(indices,0);
        mesh.SetTriangles(locks,1);
        mesh.UploadMeshData(true);
        data.head=mesh;
    }

    static Vector3 ToMetres(Vector3 v)=>new Vector3(v.z*.606f,1.055f+v.y*.606f,.008f+v.x*.606f);

    // A soft cross-section gradient follows the sculpt, including the returning curl.
    // Keep it in bind space so the highlight does not crawl as the bones move.
    static float TailLight(Vector3 p){
        float radius=.029f+.022f*Smooth(.66f,.90f,p.y);
        float crown=Smooth(.75f,.89f,p.y);
        float round=Smooth(.08f,.98f,Mathf.Abs(p.x)/radius);
        return .81f+.22f*round+.05f*crown-.09f*Smooth(.94f,1,p.y);
    }

    static float Breadth(float drop)=>.68f+.13f*Smooth(.03f,.29f,drop);
    static float Thickness(float drop)=>1.27f+.62f*Smooth(.04f,.28f,drop);

    static Vector3 TailPosition(Vector3 v)=>new Vector3(v.z-.008f,v.y-1.055f,v.x)/.606f;

    // Pivot centres in the source lock, ordered along the two returning tips.
    static readonly Vector3[] curlPath={
        new Vector3(.003f,.013f,-.021f),new Vector3(.003f,.007f,-.004f),new Vector3(.002f,.004f,.014f),
        new Vector3(.003f,.043f,-.021f),new Vector3(.003f,.041f,.008f),new Vector3(.002f,.041f,.037f)
    };

    static BoneWeight CurlWeights(Vector3 p,float side,BoneWeight trunk){
        // Both prongs turn back up, so height alone would join them again.
        // Start past the last shared triangle and fade in from the trunk.
        if(p.y>.10f||p.z<=-.021f)return trunk;
        bool fine=p.y<.019f-.27f*p.z;
        float along=p.z+.021f;
        if(!fine)along-=.65f*Mathf.Max(0,p.y-.046f)*Smooth(.04f,.01f,p.z);
        if(along<=0)return trunk;
        int branch=(side<0?0:2)+(fine?0:1);
        int first=HororaHead.CurlStart+branch*HororaHead.CurlRows;
        float seam=fine?.012f:.024f;
        float blend=Smooth(0,seam,along);
        if(blend<1){
            trunk.weight0*=1-blend;
            trunk.weight1*=1-blend;
            trunk.weight2*=1-blend;
            trunk.boneIndex3=first;
            trunk.weight3=blend;
            return trunk;
        }
        float sample=Mathf.Clamp((along-seam)/(fine?.017f:.022f),0,HororaHead.CurlRows-1);
        int row=Mathf.Min((int)sample,HororaHead.CurlRows-2);
        float t=sample-row;
        return new BoneWeight{boneIndex0=first+row,weight0=1-t,boneIndex1=first+row+1,weight1=t};
    }

    static Vector3 PlaceTail(Vector3 p,float side){
        // The new Tripo front, side and back views already define the curl.
        // Only sweep past the shoulders, then let the length hang below them.
        float drop=1-p.y;
        float gather=Smooth(.04f,.36f,drop);
        float shoulder=Smooth(.13f,.49f,drop);
        float release=Smooth(.51f,.96f,drop);
        float width=.164f+.045f*gather+.055f*shoulder-.016f*release;
        float depth=-.037f-.101f*Smooth(.055f,.44f,drop)+.019f*release;
        return new Vector3(side*(width-Breadth(drop)*p.z),.770f+.856f*p.y,depth+Thickness(drop)*p.x-.27f*p.z*release);
    }

    static Vector3 TailNormal(Vector3 p,Vector3 n,float side){
        var tangent=(PlaceTail(p+Vector3.up*.001f,side)-PlaceTail(p-Vector3.up*.001f,side))/.002f;
        // Inverse transpose in the source GLB frame.
        float drop=1-p.y;
        float x=n.x/Thickness(drop),z=-side*(n.z+.27f*x*Smooth(.51f,.96f,drop))/Breadth(drop);
        return new Vector3(x,(n.y-x*tangent.z-z*tangent.x)/tangent.y,z).normalized;
    }

    sealed class Part {
        public Vector3[] p,n;
        public Vector2[] uv;
        public int[] ids;
        public Texture2D texture;
    }

    static Part Decode(byte[] glb,bool shortIndices){
        using var reader=new BinaryReader(new MemoryStream(glb));
        if(reader.ReadUInt32()!=0x46546c67 || reader.ReadUInt32()!=2)throw new InvalidDataException("Expected GLB 2");
        reader.ReadUInt32();
        int size=reader.ReadInt32();
        reader.ReadUInt32();
        var views=JsonUtility.FromJson<Layout>(System.Text.Encoding.UTF8.GetString(reader.ReadBytes(size))).bufferViews;
        byte[] Buffer(int i){
            reader.BaseStream.Position=28+size+views[i].byteOffset;
            return reader.ReadBytes(views[i].byteLength);
        }
        var texture=new Texture2D(2,2,TextureFormat.RGB24,true,false);
        if(!texture.LoadImage(Buffer(0),true))throw new InvalidDataException("Missing head albedo");
        // The head uses 32-bit indices and the single lock uses 16-bit.
        var p=Buffer(1);
        var n=Buffer(2);
        var t=Buffer(3);
        var triangles=Buffer(4);
        int count=p.Length/12, stride=shortIndices?2:4;
        if(views.Length!=5 || p.Length%12!=0 || n.Length!=4*count || t.Length!=8*count || triangles.Length%(3*stride)!=0)
            throw new InvalidDataException("Unexpected Tripo buffer layout");
        var part=new Part{texture=texture,p=new Vector3[count],n=new Vector3[count],uv=new Vector2[count],
            ids=new int[triangles.Length/stride]};
        if(shortIndices){
            for(int i=0;i<part.ids.Length;i++)part.ids[i]=BitConverter.ToUInt16(triangles,i*2);
        }else System.Buffer.BlockCopy(triangles,0,part.ids,0,triangles.Length);
        for(int i=0;i<count;i++){
            part.p[i]=new Vector3(BitConverter.ToSingle(p,i*12),BitConverter.ToSingle(p,i*12+4),BitConverter.ToSingle(p,i*12+8));
            part.n[i]=new Vector3((sbyte)n[i*4],(sbyte)n[i*4+1],(sbyte)n[i*4+2]).normalized;
            part.uv[i]=new Vector2(BitConverter.ToSingle(t,i*8),1-BitConverter.ToSingle(t,i*8+4));
        }
        return part;
    }

    static float Smooth(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

    // Below the ear the long side locks and tails are disconnected. Flood
    // across coincident UV seams so their weights cannot peel apart in motion.
    static int[] KeepHead(Part part,out byte[] sideLocks){
        var rest=Array.ConvertAll(part.p,ToMetres);
        var ids=part.ids;
        int[] parent=new int[rest.Length];
        int Root(int i){
            while(parent[i]!=i)i=parent[i]=parent[parent[i]];
            return i;
        }
        var weld=new System.Collections.Generic.Dictionary<Vector3,int>();
        for(int i=0;i<rest.Length;i++){
            if(!weld.TryGetValue(rest[i],out int j))weld[rest[i]]=j=i;
            parent[i]=j;
        }
        for(int i=0;i<ids.Length;i+=3){
            int a=ids[i],b=ids[i+1],c=ids[i+2];
            if(rest[a].y>=1.43f||rest[b].y>=1.43f||rest[c].y>=1.43f)continue;
            parent[Root(b)]=Root(a);
            parent[Root(c)]=Root(a);
        }
        // Below the temples the cheek, three separate locks and the old
        // ponytail can overlap in projection. Classify welded islands instead.
        var bounds=new Vector2[rest.Length];
        for(int i=0;i<rest.Length;i++){
            ref var span=ref bounds[Root(i)];
            span.x=Mathf.Max(span.x,Mathf.Abs(rest[i].x));
            if(span.y==0||rest[i].y<span.y)span.y=rest[i].y;
        }
        var tail=new bool[rest.Length];
        sideLocks=new byte[rest.Length];
        for(int i=0;i<rest.Length;i++){
            var span=bounds[Root(i)];
            tail[i]=span.y<1.25f;
            if(span.y>1.37f&&span.y<1.41f&&span.x>.10f)
                sideLocks[i]=(byte)(span.x<.117f?4:span.x<.128f?5:6);
        }
        // Above the ear the old tail is fused to the scalp. Cut inside
        // the overlap with the new roots while retaining the two flyaways.
        int kept=0;
        for(int i=0;i<ids.Length;i+=3){
            int a=ids[i],b=ids[i+1],c=ids[i+2];
            var v=(rest[a]+rest[b]+rest[c])/3;
            float x=Mathf.Abs(v.x);
            bool flyaway=v.y>1.598f && x>.181f;
            bool root=!flyaway && v.y>1.416f && v.y<1.621f && v.z<.033f &&
                x>.118f+.38f*Mathf.Max(v.z+.038f,0)-.005f*Smooth(1.50f,1.57f,v.y);
            if(tail[a]||tail[b]||tail[c]||root)continue;
            ids[kept++]=a;
            ids[kept++]=b;
            ids[kept++]=c;
        }
        Array.Resize(ref ids,kept);
        return ids;
    }

    // Bilinear interpolation along and across neighbouring chains. Row zero
    // is the pinned scalp. At most four influences are needed at any seam.
    static BoneWeight FringeWeights(float x,int strip,float across,float length){
        int Bone(int strand,int row){
            if(row==0)return 0;
            if(x<0&&strand!=0)strand+=HororaHead.LocksPerSide;
            return HororaHead.FringeStart+strand*HororaHead.FringeRows+row-1;
        }
        float sample=Mathf.Clamp01(length)*HororaHead.FringeRows;
        int a=Mathf.Min(Mathf.FloorToInt(sample),HororaHead.FringeRows-1);
        float t=sample-a;
        return new BoneWeight{
            boneIndex0=Bone(strip,a),weight0=(1-t)*(a==0?1:1-across),
            boneIndex1=Bone(strip,a+1),weight1=t*(1-across),
            boneIndex2=a==0?0:Bone(strip+1,a),weight2=a==0?0:(1-t)*across,
            boneIndex3=Bone(strip+1,a+1),weight3=t*across
        };
    }

    // Cross sections of the original forehead, in mm. Columns start at the
    // centre and run outwards every 10 mm. Rows start at 1.465 m, 10 mm apart.
    static readonly float[,] forehead={
        {118.0f,116.6f,114.2f,111.4f,108.8f,106.2f,102.7f,98.1f,91.8f,84f},
        {120.3f,119.4f,117.6f,115.3f,112.6f,109.5f,105.7f,100.8f,94.1f,85f},
        {122.2f,121.8f,120.4f,118.4f,115.8f,112.6f,108.5f,103.2f,95.9f,86f},
        {124.3f,124.0f,122.6f,120.5f,117.8f,114.5f,110.4f,104.8f,97.3f,87f},
        {126.1f,125.6f,124.3f,121.9f,119.1f,115.7f,111.5f,106.1f,98.7f,88f}
    };

    static float ForeheadClearance(Vector3 v){
        if(v.y<1.442f||v.y>1.565f||v.z<.085f)return 0;
        float x=Mathf.Min(9,Mathf.Abs(v.x)*100),y=Mathf.Clamp((v.y-1.465f)*100,0,4);
        int col=Mathf.Min((int)x,8),row=Mathf.Min((int)y,3);
        float Depth(int i)=>Mathf.Lerp(forehead[i,col],forehead[i,col+1],x-col);
        return v.z*1000-Mathf.Lerp(Depth(row),Depth(row+1),y-row);
    }

    static float ForeheadMask(Vector3 v,float clearance){
        if(v.y<1.467f||v.y>1.541f||v.z<.085f)return 0;
        float x=Mathf.Abs(v.x);
        return Smooth(1.467f,1.474f,v.y)*Smooth(1.541f,1.527f,v.y)
            *Smooth(.087f,.076f,x)*Smooth(-3,-1,clearance)*Smooth(2.2f,.6f,clearance);
    }

    static BoneWeight HairWeights(Vector3 v,bool tailLock,int lockId=0,float clearance=0){
        if(!tailLock&&v.y<1.50f&&v.z>.035f){
            float x=Mathf.Abs(v.x);
            // The thin return at the inner eye shares its base with the
            // broad cheek lock. Separate it gradually towards the tip.
            float inner=Smooth(.082f,.097f,v.z)*Smooth(.091f,.074f,x);
            float upper=Smooth(.088f,.11f,x)*Smooth(.036f,.059f,v.z);
            float join=Smooth(1.430f,1.407f,v.y);
            float mask=Mathf.Lerp(upper,lockId>0?1:0,join);
            if(lockId==0&&v.y<1.43f)mask*=Smooth(1.426f,1.43f,v.y);
            if(mask>0){
                float branch=lockId>0?lockId:x<.115f?4:5;
                float section=Mathf.Lerp(4+Smooth(.105f,.125f,x)+Smooth(.126f,.14f,x),branch,join);
                section=Mathf.Lerp(section,3,inner);
                int strip=Mathf.Clamp(Mathf.FloorToInt(section),3,5);
                float tip=Mathf.Lerp(1.395f,1.408f,inner);
                if(lockId==5)tip=1.389f;
                if(lockId==6)tip=1.401f;
                return FringeWeights(v.x,strip,section-strip,mask*Mathf.InverseLerp(1.50f,tip,v.y));
            }
        }
        if(!tailLock&&v.y>1.442f&&v.y<1.565f&&v.z>.09f){
            // Both faces of a lock follow the same chain. Only taper at the
            // narrow strip where the underside merges into the forehead.
            float x=Mathf.Abs(v.x);
            float inset=Mathf.Lerp(2.5f,.45f,Smooth(1.464f,1.474f,v.y));
            float loose=Smooth(1.442f,1.450f,v.y)*Smooth(1.565f,1.455f,v.y)
                *Smooth(.095f,.073f,x)*Smooth(inset,inset+1.4f,clearance);
            if(loose>0){
                int strip=x<.029f?0:1;
                float blend=strip==0?Smooth(.009f,.029f,x):Smooth(.029f,.055f,x);
                return FringeWeights(v.x,strip,blend,loose);
            }
        }
        if(v.y<1.342f && v.x*v.x+v.z*v.z<.043f*.043f){
            float collar=Smooth(1.342f,1.314f,v.y);
            return new BoneWeight{boneIndex0=0,weight0=1-collar,boneIndex1=1,weight1=collar};
        }
        float tail=tailLock?Smooth(1.535f,1.345f,v.y):0;
        if(tail<=0)return new BoneWeight{weight0=1};
        // Quadratic spline weights fade smoothly between the bind offsets.
        float segment=Mathf.Clamp(HororaHead.TailIndex(1.558f-v.y),0,HororaHead.TailCount-1);
        int k=Mathf.RoundToInt(segment);
        int joint=2+(v.x<0?0:HororaHead.TailCount)+k;
        float d=segment-k;
        float prev=k==0?0:tail*.5f*(.5f-d)*(.5f-d);
        float next=k==HororaHead.TailCount-1?0:tail*.5f*(.5f+d)*(.5f+d);
        return new BoneWeight{boneIndex0=joint,weight0=tail-(prev+next),
            boneIndex1=joint-1,weight1=prev,boneIndex2=next>0?joint+1:joint,weight2=next,
            boneIndex3=0,weight3=1-tail};
    }

    // Use the same cut as HororaPartsBuilder. Leave material slots, animation
    // channels and all garment submeshes intact, including the raised collar.
    static Mesh Costume(GameObject source,bool trim=false){
        var skin=source.transform.Find(trim?"Skin_L":"Twins_Body").GetComponent<SkinnedMeshRenderer>();
        var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);
        var v=mesh.vertices;
        var detail=mesh.uv2;
        for(int sub=0;sub<(trim?1:2);sub++){
            var ids=mesh.GetTriangles(sub);
            int kept=0;
            for(int i=0;i<ids.Length;i+=3){
                int a=ids[i],b=ids[i+1],c=ids[i+2];
                float height=(v[a].z+v[b].z+v[c].z)*(100000f/3);
                if(trim ? height>1500 || (detail.Length!=0 && detail[a].x+detail[b].x+detail[c].x>0) : height>=1334)continue;
                ids[kept++]=a;
                ids[kept++]=b;
                ids[kept++]=c;
            }
            mesh.SetTriangles(ids,0,kept,sub,false);
        }
        if(!trim){
            var atlas=mesh.uv;
            var join=new System.Collections.Generic.List<Vector3>(v.Length);
            mesh.GetUVs(3,join);
            if(join.Count==0)join.AddRange(new Vector3[v.Length]);
            foreach(int i in mesh.GetTriangles(0).Distinct()){
                var uv=atlas[i];
                if(uv.x<.36f || uv.x>.508f || uv.y<.858f || uv.y>.995f)continue;
                float mm=v[i].z*100000;
                if(mm<1290)continue;
                var tag=join[i];
                tag.z=Smooth(1291,1313,mm);
                join[i]=tag;
                // Roll the hidden upper edge of the body into the new neck.
                float inset=1-.48f*Smooth(1326,1335,mm);
                v[i].x*=inset;
                float front=Smooth(-2,-12,v[i].y*100000)*Smooth(1292,1312,mm);
                float depth=23+.26f*(mm-1325)-.011f*Mathf.Pow(v[i].x*100000,2);
                front*=1-Smooth(16,33,Mathf.Abs(v[i].x)*100000);
                v[i].y=inset*Mathf.Lerp(v[i].y,-depth/100000,front);
            }
            mesh.vertices=v;
            mesh.SetUVs(3,join);
        }
        mesh.UploadMeshData(true);
        return mesh;
    }
}
