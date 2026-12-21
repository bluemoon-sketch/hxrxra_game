using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Rebuild the four interchangeable sections from the authored Twins prefab, in edit mode.
// Do not repartition the original FBX: scenes and their bone references stay untouched.
public static class HororaPartsBuilder {
    internal const string Output = "Assets/Game/Prefabs/Horora_Modular.prefab";
    const string Folder = "Assets/Game/Art/Rodin/Modular";

    sealed class Source {
        public readonly Mesh mesh;
        public readonly Vector3[] vertices, normals;
        public readonly Vector4[] tangents;
        public readonly Vector2[] uv, detail;
        public readonly Color32[] colors;
        public readonly BoneWeight[] weights;
        public readonly Material[] materials;
        // Split the UVs along each opening so the cap never samples the tie atlas.
        public Source(Source src,int[] rim,Vector3 center) {
            int n=rim.Length;
            vertices=new Vector3[n+1];
            normals=new Vector3[n+1];
            colors=new Color32[n+1];
            tangents=new Vector4[n+1];
            uv=new Vector2[n+1];
            detail=new Vector2[n+1];
            weights=new BoneWeight[n+1];
            for(int i=0;i<=n;i++) {
                int copy=rim[i%n];
                var p=i==n?center:src.vertices[copy];
                vertices[i]=p;
                normals[i]=(p-Vector3.forward*.01498f).normalized;
                colors[i]=new Color32(255,255,255,255);
                uv[i]=new Vector2(.954f,.691f+(p.z-.01565f)*43f);
                detail[i]=new Vector2(.875f-p.x*47f,.81f+(p.z-.01565f)*64f+(p.y-.00054f)*27f);
                weights[i]=src.weights[copy];
                if(src.tangents.Length!=0)tangents[i]=src.tangents[copy];
            }
        }
        public Source(SkinnedMeshRenderer skin) {
            mesh=skin.sharedMesh;
            vertices=mesh.vertices;
            normals=mesh.normals;
            tangents=mesh.tangents;
            uv=mesh.uv;
            detail=mesh.uv2;
            colors=mesh.colors32;
            weights=mesh.boneWeights;
            materials=skin.sharedMaterials;
            if(detail.Length!=vertices.Length || uv.Length!=vertices.Length || normals.Length!=vertices.Length ||
               weights.Length!=vertices.Length ||
               colors.Length!=vertices.Length || materials.Length!=mesh.subMeshCount)
                throw new InvalidOperationException("Unexpected mesh channels on "+skin.name);
        }
    }

    sealed class Part {
        readonly string name;
        readonly List<(Source src,int index)> points=new();
        readonly Dictionary<(Source,int),int> remap=new();
        readonly List<Material> materials=new();
        readonly List<List<int>> triangles=new();
        public int Count=>triangles.Sum(t=>t.Count)/3;
        public Part(string name) {this.name=name;}

        public void Add(Source source,Material material,int[] indices,int start) {
            int sub=materials.IndexOf(material);
            if(sub<0) {
                sub=materials.Count;
                materials.Add(material);
                triangles.Add(new List<int>());
            }
            for(int j=start;j<start+3;j++) {
                var key=(source,indices[j]);
                if(!remap.TryGetValue(key,out int local)) {
                    local=points.Count;
                    points.Add(key);
                    remap.Add(key,local);
                }
                triangles[sub].Add(local);
            }
        }

        // The original ties cover two stubs fused into the scalp. Move the
        // stubs with the bands and close only the shared rims on the head.
        public Part CloseTies(Source src,Part bands) {
            var closure=new Part("ScalpFill");
            var boundary=new HashSet<(Vector3,Vector3)>();
            void Edges(Part part,Action<int,int> visit) {
                foreach(var list in part.triangles) {
                    for(int i=0;i<list.Count;i+=3) {
                        for(int j=0;j<3;j++) {
                            var a=part.points[list[i+j]];
                            var b=part.points[list[i+(j+1)%3]];
                            if(a.src==src && b.src==src)visit(a.index,b.index);
                        }
                    }
                }
            }
            Edges(bands,(a,b)=>boundary.Add((src.vertices[a],src.vertices[b])));
            var rim=new List<(int,int)>();
            Edges(this,(a,b)=>{
                if(boundary.Contains((src.vertices[b],src.vertices[a])))rim.Add((b,a));
            });
            foreach(int side in new[]{-1,1}) {
                var edges=rim.Where(e=>src.vertices[e.Item1].x*side>0).ToArray();
                if(edges.Length<3)throw new InvalidOperationException("Missing tail seam");
                var center=Vector3.zero;
                foreach(var (a,b) in edges)center+=src.vertices[a];
                // Recess the closure under the original scalp to avoid z-fighting.
                center=center/edges.Length-new Vector3(.82f*side,.36f,.45f)*.00004f;
                var ids=edges.SelectMany(e=>new[]{e.Item1,e.Item2}).Distinct().ToArray();
                var patch=new Source(src,ids,center);
                foreach(var (a,b) in edges)
                    closure.Add(patch,src.materials[0],new[]{Array.IndexOf(ids,a),Array.IndexOf(ids,b),ids.Length},0);
            }
            return closure;
        }

        T[] Select<T>(Func<Source,T[]> read) {
            var values=new T[points.Count];
            for(int i=0;i<values.Length;i++) {
                var (src,index)=points[i];
                values[i]=read(src)[index];
            }
            return values;
        }

        void CopyShapes(Mesh target,Source src) {
            var mesh=src.mesh;
            if(!mesh || mesh.blendShapeCount==0)return;
            var dp=new Vector3[mesh.vertexCount];
            var dn=new Vector3[mesh.vertexCount];
            var dt=new Vector3[mesh.vertexCount];
            for(int s=0;s<mesh.blendShapeCount;s++) {
                // Runtime hand controllers locate the first renderer with these keys.
                // Imported frames can have tiny normal deltas even on the face.
                string key=mesh.GetBlendShapeName(s);
                if((key=="MobileGrip" || key=="RelaxedHand") && name!="Outfit_Sailor")continue;
                for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++) {
                    mesh.GetBlendShapeFrameVertices(s,f,dp,dn,dt);
                    var p=new Vector3[points.Count];
                    var n=new Vector3[points.Count];
                    var t=new Vector3[points.Count];
                    bool any=false;
                    for(int j=0;j<points.Count;j++) {
                        var (from,k)=points[j];
                        if(from!=src)continue;
                        p[j]=dp[k];n[j]=dn[k];t[j]=dt[k];
                        any |= dp[k].sqrMagnitude>0 || dn[k].sqrMagnitude>0 || dt[k].sqrMagnitude>0;
                    }
                    if(any)target.AddBlendShapeFrame(mesh.GetBlendShapeName(s),mesh.GetBlendShapeFrameWeight(s,f),p,n,t);
                }
            }
        }

        public SkinnedMeshRenderer Save(Transform parent,SkinnedMeshRenderer template,string objectName) {
            if(Count==0)throw new InvalidOperationException("Empty part "+name);
            string path=Folder+"/"+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create=!mesh;
            if(create)mesh=new Mesh { name=name };
            else {
                mesh.ClearBlendShapes();
                mesh.Clear(false);
            }
            mesh.indexFormat=points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.vertices=Select(s=>s.vertices);
            mesh.normals=Select(s=>s.normals);
            mesh.colors32=Select(s=>s.colors);
            mesh.uv=Select(s=>s.uv);
            // UV2 selects hair/ear paint. The two armhole fan centres carry
            // a stray U of .006 that spreads over the entire cloth panel.
            var detail=name=="Outfit_Sailor"?new Vector2[points.Count]:Select(s=>s.detail);
            if(name=="Head_Base") {
                // Reuse the crown projection on the old fringe underneath the new bangs.
                foreach(int j in triangles[1]) {
                    var (s,k)=points[j];
                    var p=s.vertices[k]*100000;
                    if(p.z>1498 && p.y< -46 && s.uv[k].x<.33f && s.uv[k].y>.78f && s.detail[k].x==0)
                        detail[j]=new Vector2(.125f-p.x*.00125f,.147f+(p.z-1510)*.0008f);
                }
            }
            mesh.uv2=detail;
            mesh.bindposes=template.sharedMesh.bindposes;
            mesh.boneWeights=Select(s=>s.weights);
            mesh.subMeshCount=materials.Count;
            if(points[0].src.tangents.Length!=0)mesh.tangents=Select(s=>s.tangents);
            for(int i=0;i<triangles.Count;i++)mesh.SetTriangles(triangles[i],i,false);
            mesh.RecalculateBounds();
            foreach(var src in points.Select(p=>p.src).Distinct())CopyShapes(mesh,src);
            if(create)AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);

            var skin=Object.Instantiate(template,parent,false);
            skin.name=objectName;
            skin.sharedMesh=mesh;
            skin.sharedMaterials=materials.ToArray();
            // Culling uses animated root space. Keep the original conservative envelope.
            skin.localBounds=template.localBounds;
            Debug.Log($"Horora {name}: {mesh.vertexCount} vertices, {Count} triangles, {mesh.blendShapeCount} shapes");
            return skin;
        }
    }

    static void PoseTorchArm(SkinnedMeshRenderer outfit) {
        var bones=outfit.bones;
        var bind=outfit.sharedMesh.bindposes;
        int a=Array.FindIndex(bones,b=>b.name=="UpperArm.L");
        int e=Array.FindIndex(bones,b=>b.name=="Forearm.L");
        int h=Array.FindIndex(bones,b=>b.name=="Hand.L");
        // The imported idle pose holds the torch level with a twisted wrist.
        // Lift from the elbow as in SupportTorch, preserving the beam direction.
        var held=bones[h].rotation;
        var fore=bones[h].position-bones[e].position;
        var lifted=Vector3.RotateTowards(Vector3.up,fore.normalized,17*Mathf.Deg2Rad,0);
        bones[e].rotation=Quaternion.FromToRotation(fore,lifted)*bones[e].rotation;
        bones[h].rotation=held;
        Ponyeo.HororaPlayer.AlignArmRoll(bones[a],bones[e],bones[h],
            (bind[a]*bind[e].inverse).rotation,(bind[e]*bind[h].inverse).rotation);
    }

    [MenuItem("Horora/Character/Rebuild Modular Twins")]
    public static void Build() {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit mode only");
        var visual=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(HororaRodin.SourcePrefab));
        try {
            visual.name="Horora_Modular";
            Transform root=visual.transform;
            var body=root.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
            var trim=root.Find("Skin_L").GetComponent<SkinnedMeshRenderer>();
            if(!body.bones.SequenceEqual(trim.bones) || !body.sharedMesh.bindposes.SequenceEqual(trim.sharedMesh.bindposes)
               || body.transform.localToWorldMatrix!=trim.transform.localToWorldMatrix)
                throw new InvalidOperationException("The body and tailoring must use the same skin space and bone order.");
            var head=new Part("Head_Base");
            var bangs=new Part("Bangs");
            var ties=new Part("Tail_Bands");
            var suit=new Part("Outfit_Sailor");
            var main=new Source(body);
            var tailoring=new Source(trim);
            int total=0;
            foreach(var src in new[]{main,tailoring}) {
                for(int sub=0;sub<src.mesh.subMeshCount;sub++) {
                    var indices=src.mesh.GetTriangles(sub);
                    total+=indices.Length/3;
                    for(int i=0;i<indices.Length;i+=3) {
                        int a=indices[i],b=indices[i+1],c=indices[i+2];
                        // Bind-space Z is vertical, 100x FBX scale. The collar ends at
                        // 1339 mm and the narrow ring below the jaw is at 1334 mm.
                        float height=(src.vertices[a].z+src.vertices[b].z+src.vertices[c].z)*(100000f/3);
                        Vector2 tile=(src.detail[a]+src.detail[b]+src.detail[c])/3;
                        Part part;
                        if(src==main) {
                            // The three lower UV2 tiles of the portrait are the complete
                            // closed fringe locks. Brows and the scalp stay on the head.
                            bool fringe=sub==1 && tile.x>0 && tile.x<.75f && tile.y<.5f;
                            var p=(src.vertices[a]+src.vertices[b]+src.vertices[c])*(100000f/3);
                            float distance=.82f*Mathf.Abs(p.x)+.36f*p.y+.45f*(height-1498);
                            part=fringe?bangs:height>1490 && distance>143?ties:height>=1334?head:suit;
                        } else {
                            // Temple locks have painted UV2. The remaining high pieces
                            // are the dark bands and the loose arcs over the tails.
                            part=tile.x>0?head:height>1500?ties:suit;
                        }
                        part.Add(src,src.materials[sub],indices,i);
                    }
                }
            }
            if(head.Count+bangs.Count+ties.Count+suit.Count!=total)throw new InvalidOperationException("Lost triangles");
            var closure=head.CloseTies(main,ties);
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Game/Art/Rodin","Modular");
            Transform Group(string name) {
                var group=new GameObject(name);
                group.layer=body.gameObject.layer;
                group.transform.SetParent(root,false);
                return group.transform;
            }
            // Keep Twins_Body and portrait slot 1 for WashroomMirror.PrepareFace.
            var baseGroup=Group("Head_Base");
            var face=head.Save(baseGroup,body,"Twins_Body");
            var fill=closure.Save(baseGroup,body,"ScalpFill");
            if(face.sharedMaterials[1]!=main.materials[1])throw new InvalidOperationException("Missing mirror portrait");
            var fringeRenderer=bangs.Save(root,body,"Bangs");
            var tails=Group("TwinTails");
            root.Find("Tail_L").SetParent(tails,false);
            root.Find("Tail_R").SetParent(tails,false);
            ties.Save(tails,body,"Tail_Bands");
            var outfit=suit.Save(root,body,"Outfit");
            PoseTorchArm(outfit);
            foreach(string key in new[]{"MobileGrip","RelaxedHand"})
                if(outfit.sharedMesh.GetBlendShapeIndex(key)<0)throw new InvalidOperationException("Lost "+key);
            var parts=visual.AddComponent<Ponyeo.HororaParts>();
            parts.face=face;
            parts.scalpFill=fill;
            parts.bangs=fringeRenderer;
            parts.originalBangs=fringeRenderer.sharedMesh;
            parts.twinTails=tails;
            parts.outfit=outfit;
            parts.RefreshParts();
            Object.DestroyImmediate(trim.gameObject);
            Object.DestroyImmediate(body.gameObject);
            foreach(var prop in visual.GetComponentsInChildren<Renderer>())
                if(prop.name.StartsWith("Torch_",StringComparison.Ordinal))prop.enabled=false;
            if(!PrefabUtility.SaveAsPrefabAsset(visual,Output))throw new InvalidOperationException(Output);
            AssetDatabase.SaveAssets();
        } finally {Object.DestroyImmediate(visual);}
    }
}

