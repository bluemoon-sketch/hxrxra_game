using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// Work on the skinned copy in metres. Keep the Rodin source and animation rig intact.
static class CrawlerFaceBake {
    // Sculpt in bind space. UV3 stores the scan position, or (band + signed
    // width, root-to-tip, variation) for the enamel and nail surfaces.
    static Mesh Finish(Vector3[] v,Vector3[] n,Vector2[] uv,Vector4[] tan,BoneWeight[] weights,List<int> faces){
        var pos=new List<Vector3>(v);
        var norms=new List<Vector3>(n);
        var coords=new List<Vector2>(uv);
        var tangents=new List<Vector4>(tan);
        var skin=new List<BoneWeight>(weights);
        var detail=new List<Vector3>(v);
        const int sides=14;
        float Rounded(float f)=>Sign(f)*Pow(Abs(f),.71f);
        void Crown(Vector3 start,Vector3 end,Vector3 width,Vector3 depth,int joint,float seed,bool nail,bool canine=false){
            int first=pos.Count;
            var axis=end-start;
            bool reverse=Vector3.Dot(Vector3.Cross(width,depth),axis)<0;
            float[] rings={0,.18f,.36f,.57f,.75f,.88f,.96f,1};
            for(int r=0;r<rings.Length;r++){
                float h=rings[r];
                float bulge=Sin(h*PI);
                float w=nail?Pow(1-h,.66f)*(1+.42f*bulge):.78f+.22f*bulge;
                if(!nail)w*=canine?1-Pow(h,3):1-Pow(h,32);
                float d=nail?w:(.68f+.32f*bulge)*(1-Pow(h,6));
                // One shared pole closes each tip.
                for(int j=0;j<(r==rings.Length-1?1:sides);j++){
                    float a=j*2*PI/sides;
                    float u=Rounded(Cos(a)),b=Rounded(Sin(a));
                    float skew=nail?0:(.04f*u*Sin(seed)+.017f*Cos(3*a+seed))*h*w;
                    var point=start+axis*(h+skew)+width*(u*w)+depth*(b*d+bulge*(nail?1.05f:.18f));
                    pos.Add(point*.001f);
                    norms.Add(Vector3.zero);
                    skin.Add(new BoneWeight{boneIndex0=joint,weight0=1});
                    coords.Add(Vector2.zero);
                    detail.Add(new Vector3((nail?6:3)+u*w,h,seed));
                    tangents.Add(Vector4.zero);
                }
            }
            void Face(int a,int b,int c){
                if(reverse)(b,c)=(c,b);
                faces.Add(a);faces.Add(b);faces.Add(c);
                var normal=Vector3.Cross(pos[b]-pos[a],pos[c]-pos[a]).normalized;
                norms[a]+=normal;norms[b]+=normal;norms[c]+=normal;
            }
            for(int r=0;r<rings.Length-1;r++)for(int j=0;j<sides;j++){
                int a=first+r*sides+j,b=first+r*sides+(j+1)%sides;
                if(r==rings.Length-2)Face(a,b,pos.Count-1);
                else{Face(a,b,a+sides);Face(b,b+sides,a+sides);}
            }
            for(int i=first;i<pos.Count;i++){
                var normal=norms[i].normalized;
                norms[i]=normal;
                var tangent=Vector3.Cross(normal,axis).normalized;
                if(tangent.sqrMagnitude<.5f)tangent=width.normalized;
                tangents[i]=new Vector4(tangent.x,tangent.y,tangent.z,1);
            }
        }
        // Measurements in mm. Recede around the jaw and stagger the biting edges.
        float[] centers={5.2f,14.9f,23.7f,31.4f};
        float[] radii={5.55f,4.7f,4.53f,3.88f};
        for(int side=-1;side<=1;side+=2){
            for(int i=0;i<centers.Length;i++){
                float x=centers[i]*side;
                float curve=x*x/1500;
                float seed=i*4.3f+side*1.8f;
                var width=new Vector3(1,0,-.023f*x)*radii[i];
                var depth=new Vector3(.023f*x,0,1).normalized;
                float tip=(i==2?254:260)+Sin(seed)*1.8f+curve*1.5f;
                Crown(new Vector3(5+x,289-9*curve,473-24*curve),
                      new Vector3(5+x*.98f+Sin(seed),tip,480-22*curve),width,depth*4.6f,2,seed,false,i==2);
                Crown(new Vector3(5+x,214+6*curve,457-20*curve),
                      new Vector3(5+x*.96f,241+4*curve+Cos(seed)*2,472-23*curve),width*.94f,depth*3.8f,2,seed+3,false,i==2);
            }
            // Match each nail to its own distal phalanx. Keep the pads on the floor.
            void Nail(Vector3 root,Vector3 tip,float radius){
                if(side<0){root.x-=4;tip.x-=4;}
                root.x*=side;tip.x*=side;
                var across=Vector3.Cross(Vector3.up,tip-root).normalized;
                var outward=Vector3.Cross(tip-root,across).normalized;
                // Ease the scan's original stub under the arched plate.
                var axis=(tip-root).normalized;
                for(int i=0;i<v.Length;i++){
                    var delta=v[i]*1000-root;
                    if(delta.sqrMagnitude>3600)continue;
                    float along=Vector3.Dot(delta,axis);
                    float edge=Abs(Vector3.Dot(delta,across));
                    float press=Clamp01((along-3)/17)*Clamp01((radius+6-edge)/7);
                    float height=Vector3.Dot(delta,outward);
                    if(height>0)pos[i]-=outward*(height*press*.00074f);
                }
                Crown(root,tip,across*radius,outward*7.5f,side>0?5:11,root.x*.07f,true);
            }
            Nail(new Vector3(459,32,503),new Vector3(482,5,545),11);
            Nail(new Vector3(550,34,480),new Vector3(581,6,515),11);
            Nail(new Vector3(599,32,417),new Vector3(637,6,444),10);
            Nail(new Vector3(583,29,332),new Vector3(621,5,330),9);
            Nail(new Vector3(295,112,379),new Vector3(268,75,390),9);
        }
        var result=new Mesh();
        result.SetVertices(pos);result.SetNormals(norms);result.SetTangents(tangents);
        result.SetUVs(0,coords);result.SetUVs(3,detail);
        result.boneWeights=skin.ToArray();
        result.SetTriangles(faces,0);
        return result;
    }

    public static Mesh Refine(Mesh mesh) {
        var v=mesh.vertices;
        var n=mesh.normals;
        var weights=mesh.boneWeights;
        var indices=mesh.triangles;
        var uv=mesh.uv;
        var tan=mesh.tangents;
        var keep=new List<int>();
        var map=new int[v.Length];
        int cap=-1;
        for(int i=0;i<v.Length;i++){
            var p=v[i];
            // The baked strand and its puddle join the lip at a single narrow ring.
            if(Abs(p.x)<.09f && ((p.z>.43f&&p.y<.18f)||(p.z>.476f&&p.y<.203f))){
                if(cap<0){
                    cap=keep.Count;
                    keep.Add(i);
                    v[i]=new Vector3(-.021f,.205f,.483f);
                    weights[i]=new BoneWeight{boneIndex0=2,weight0=1};
                }
                map[i]=cap;
            }else{
                map[i]=keep.Count;
                keep.Add(i);
            }
        }
        if(cap<0)return mesh;
        var faces=new List<int>(indices.Length);
        for(int i=0;i<indices.Length;i+=3){
            int a=map[indices[i]],b=map[indices[i+1]],c=map[indices[i+2]];
            if(a==b||b==c||c==a)continue;
            faces.Add(a);faces.Add(b);faces.Add(c);
        }
        int[] tris=faces.ToArray();
        T[] Select<T>(T[] data)=>keep.ConvertAll(i=>data[i]).ToArray();
        v=Select(v);n=Select(n);
        // Share a neighbourhood across UV seams so split vertices never pull apart.
        bool Hand(Vector3 p)=>Abs(p.x)>.24f&&p.z>.22f&&p.y<.207f;
        var ids=new Dictionary<Vector3,int>();
        var adjacent=new Dictionary<int,HashSet<int>>();
        for(int i=0;i<v.Length;i++){
            var p=v[i];
            if(!ids.TryGetValue(p,out int id))ids.Add(p,id=i);
            map[i]=id;
            if(Hand(p)||(Abs(p.x-.005f)<.096f&&p.y>.18f&&p.y<.414f&&p.z>.39f))
                adjacent.TryAdd(id,new HashSet<int>());
        }
        for(int i=0;i<tris.Length;i+=3)for(int j=0;j<3;j++){
            if(!adjacent.TryGetValue(map[tris[i+j]],out var ring))continue;
            ring.Add(map[tris[i+(j+1)%3]]);
            ring.Add(map[tris[i+(j+2)%3]]);
        }
        // The original tip UV belongs to the puddle on a different atlas island.
        var rim=adjacent[cap];
        Vector2 center=Vector2.zero;
        foreach(int i in rim)center+=uv[keep[i]];
        uv[keep[cap]]=center/rim.Count;
        var original=(Vector3[])v.Clone();
        var next=new Vector3[v.Length];
        float Mask(Vector3 p)=>Hand(p)?Clamp01((.207f-p.y)*22):Clamp01((p.z-.39f)*22)*Clamp01((.414f-p.y)*32)*Clamp01((.096f-Abs(p.x-.005f))*40);
        for(int pass=0;pass<4;pass++){
            foreach(var pair in adjacent){
                int i=pair.Key;
                Vector3 mean=Vector3.zero;
                foreach(int j in pair.Value)mean+=v[j];
                var p=original[i];
                float bridge=Clamp01((.035f-Abs(p.x-.005f))*65)*Clamp01((.036f-Abs(p.y-.324f))*90);
                next[i]=Vector3.Lerp(v[i],mean/pair.Value.Count,Mask(p)*(Hand(p)?.09f:.24f+.31f*bridge));
            }
            foreach(int i in adjacent.Keys)v[i]=next[i];
        }
        foreach(int i in adjacent.Keys){
            var p=original[i];
            if(Hand(p))continue;
            float x=Abs(p.x-.005f);
            // Lift the brow away from the eye recess. Round the tip and retract the
            // angular flare at the corner of the lower lip.
            float brow=Clamp01((p.z-.47f)/.016f)*Clamp01((x-.01f)/.014f)*Clamp01((.077f-x)/.022f);
            v[i].y+=.010f*brow*Exp(-Pow((p.y-.367f)/.019f,2));
            v[i].z-=.005f*Exp(-Pow(x/.016f,2)-Pow((p.y-.312f)/.014f,2))*Clamp01((p.z-.48f)*40);
            // Pinch the open passage between the nostrils into a recessed septum.
            var d=v[i]-new Vector3(.0045f,.319f,.4965f);
            if(Abs(d.x)<.013f && Abs(d.y)<.007f && Abs(d.z)<.007f){
                float pinch=.99f*Clamp01((.013f-Abs(d.x))/.006f);
                v[i]-=new Vector3(0,d.y,d.z)*pinch;
            }
            v[i].z-=.008f*Clamp01((p.z-.475f)*60)*Clamp01((.235f-p.y)*60);
        }
        for(int i=0;i<v.Length;i++)v[i]=v[map[i]];
        var sum=new Vector3[v.Length];
        for(int i=0;i<tris.Length;i+=3){
            int a=tris[i],b=tris[i+1],c=tris[i+2];
            var normal=Vector3.Cross(v[b]-v[a],v[c]-v[a]).normalized;
            sum[map[a]]+=normal;sum[map[b]]+=normal;sum[map[c]]+=normal;
        }
        for(int i=0;i<v.Length;i++)if(adjacent.ContainsKey(map[i]))
            n[i]=Vector3.Lerp(n[i],sum[map[i]].normalized,Mask(original[i])).normalized;
        var source=mesh;
        mesh=Finish(v,n,Select(uv),Select(tan),Select(weights),faces);
        mesh.name=source.name;
        Object.DestroyImmediate(source);
        return mesh;
    }
}
