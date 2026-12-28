using UnityEngine;
using UnityEditor;
using System;
using System.Linq;
using System.Collections.Generic;
using Ponyeo;
using static UnityEngine.Mathf;

// Generate editable legacy clips and a skinned copy. Source FBXs and their import settings stay intact.
public sealed class WardRig {
    public static readonly string[] Species={"WardPatient","Crawler","Matron","Warden"};
    const string Folder="Assets/Game/Art/Hospital/Monsters";
    enum Joint { Hip,Chest,Head, ShoulderR,ElbowR,WristR,ThighR,KneeR,FootR,
                                  ShoulderL,ElbowL,WristL,ThighL,KneeL,FootL }
    readonly Transform[] bones=new Transform[15];
    readonly Vector3[] rest=new Vector3[15];
    readonly Vector3[] direction=new Vector3[15];
    readonly List<AnimationClip> motions=new();
    readonly GameObject root;
    readonly int species;
    readonly float offset;
    string Prefix=>Folder+"/"+Species[species];
    static float Ease(float start,float end,float t)=>SmoothStep(0,1,InverseLerp(start,end,t));

    WardRig(int index){
        species=index;
        root=new GameObject(Species[index]);
        offset=index==0?.26f:index==2?.07f:index==3?.18f:0;
        void Bone(int i,int parent,float x,float y,float z){
            var t=new GameObject(((Joint)i).ToString()).transform;
            bones[i]=t;
            t.SetParent(parent<0?root.transform:bones[parent],false);
            rest[i]=new Vector3(x,y,z+offset);
            t.position=rest[i];
        }
        // Joint centres in metres, measured in each model's own bind pose.
        switch(index){
            case 0: Bone(0,-1,.014f,1.02f,-.28f); Bone(1,0,0,1.25f,-.31f); Bone(2,1,0,1.84f,.008f); break;
            case 1: Bone(0,-1,0,.61f,-.29f); Bone(1,0,0,.69f,-.05f); Bone(2,1,0,.54f,.24f); break;
            case 2: Bone(0,-1,0,.97f,-.02f); Bone(1,0,0,1.12f,0); Bone(2,1,0,1.68f,0); break;
            case 3: Bone(0,-1,0,1.47f,-.13f); Bone(1,0,0,1.74f,-.16f); Bone(2,1,0,2.67f,.08f); break;
        }
        for(int s=-1;s<=1;s+=2){
            int a=s==1?3:9;
            switch(index){
                case 0:
                    Bone(a,1,s*.263f+.012f,1.766f,-.19f); Bone(a+1,a,s*.423f+.012f,1.31f,-.21f); Bone(a+2,a+1,s*.476f,.895f,-.088f);
                    Bone(a+3,0,s*.134f+.014f,1.02f,-.262f); Bone(a+4,a+3,s*.161f+.016f,.65f,-.154f); Bone(a+5,a+4,s*.22f+.02f,.135f,-.27f); break;
                case 1:
                    Bone(a,1,s*.17f,.71f,.12f); Bone(a+1,a,s*.439f,.565f,.165f); Bone(a+2,a+1,s*.422f,.202f,.365f);
                    Bone(a+3,0,s*.14f,.58f,-.25f); Bone(a+4,a+3,s*.31f,.355f,-.26f); Bone(a+5,a+4,s*.43f,.114f,-.42f); break;
                case 2:
                    Bone(a,1,s*.204f,1.54f,-.02f); Bone(a+1,a,s*.355f,1.25f,-.041f); Bone(a+2,a+1,s*.516f,1.029f,.065f);
                    Bone(a+3,0,s*.117f,.97f,-.01f); Bone(a+4,a+3,s*.13f,.54f,.011f); Bone(a+5,a+4,s*.16f,.13f,-.08f); break;
                default:
                    Bone(a,1,s*.488f,2.475f,-.148f); Bone(a+1,a,s*.941f,1.906f,-.133f); Bone(a+2,a+1,s*1.208f,1.42f,.148f);
                    Bone(a+3,0,s*.259f,1.47f,-.145f); Bone(a+4,a+3,s*.315f,.855f,.025f); Bone(a+5,a+4,s*.378f,.199f,-.241f); break;
            }
        }
    }

    BoneWeight Skin(Vector3 p){
        float x=Abs(p.x),y=p.y,z=p.z-offset;
        int a=p.x>0?3:9;
        BoneWeight Mix(int i,int j,float t)=>new BoneWeight{boneIndex0=t>.5f?j:i,boneIndex1=t>.5f?i:j,weight0=Max(t,1-t),weight1=Min(t,1-t)};
        if(species==1){
            // Anchor the hands and rear feet while the inverted neck and ribcage recoil.
            if(z>.125f&&x<.207f&&y<.62f)return Mix(1,2, Ease(.59f,.41f,y)*Ease(.125f,.235f,z));
            if(z>0&&x>.17f){
                if(y<.35f)return Mix(a+1,a+2,Ease(.35f,.13f,y));
                if(x>.34f)return Mix(a,a+1,Ease(.68f,.45f,y));
                return Mix(1,a,Ease(.17f,.34f,x));
            }
            if(y<.53f)return Mix(a+3,a+4,Ease(.53f,.21f,y));
            return Mix(0,1,Ease(-.29f,.14f,z));
        }
        float head=species switch{
            0=>Ease(-.05f,.13f,z)*Ease(1.55f,1.71f,y),
            2=>Ease(1.61f,1.73f,y),
            _=>Ease(2.56f,2.81f,y)
        };
        if(head>0)return Mix(1,2,head);
        float edge=species switch{
            0=>Lerp(.305f,.218f,InverseLerp(1.33f,1.73f,y)),
            2=>y<1.13f?.318f:Lerp(.191f,.155f,InverseLerp(1.24f,1.54f,y)),
            _=>y<1.99f?.69f:Lerp(.455f,.358f,InverseLerp(2.12f,2.52f,y))
        };
        if(x>edge && y>(species==3?.69f:.39f)){
            float w=species==3?.165f:.097f;
            float elbow=rest[a+1].y, wrist=rest[a+2].y;
            if(y<elbow-w)return Mix(a+1,a+2,Ease(wrist+w,wrist-w,y));
            if(y<elbow+w)return Mix(a,a+1,Ease(elbow+w,elbow-w,y));
            return Mix(1,a,Ease(edge,edge+w*.86f,x)*Ease(rest[a].y+w*1.55f,rest[a].y-w*.4f,y));
        }
        if(y<rest[0].y){
            float k=rest[a+4].y,f=rest[a+5].y;
            if(y<k-.086f)return Mix(a+4,a+5,Ease(f+.078f,f-.069f,y));
            if(y<k+.086f)return Mix(a+3,a+4,Ease(k+.086f,k-.086f,y));
            return Mix(0,a+3,Ease(rest[0].y,k+.08f,y)*Ease(.015f,.12f,x));
        }
        return Mix(0,1,Ease(rest[0].y,rest[1].y+(species==3?.39f:.24f),y));
    }

    // Diffuse over connected triangles, welding UV seams first. Adjacent limbs can
    // come very close in the scan, so a spatial blur would bind fingers to clothing.
    static void SmoothSkin(Vector3[] vertices,int[] triangles,BoneWeight[] weights){
        var seam=new Dictionary<Vector3,int>();
        int[] weld=new int[vertices.Length];
        for(int i=0;i<vertices.Length;i++){
            if(!seam.TryGetValue(vertices[i],out int id))seam.Add(vertices[i],id=i);
            weld[i]=id;
        }
        var edges=triangles.Select(i=>weld[i]).ToArray();
        var values=new float[vertices.Length];
        var sum=new float[values.Length];
        var counts=new float[values.Length];
        foreach(int i in edges)counts[i]+=2;
        var result=new BoneWeight[weights.Length];
        for(int bone=0;bone<15;bone++){
            for(int i=0;i<values.Length;i++){
                var w=weights[i];
                values[i]=w.boneIndex0==bone?w.weight0:w.boneIndex1==bone?w.weight1:0;
            }
            for(int pass=0;pass<10;pass++){
                Array.Clear(sum,0,sum.Length);
                for(int j=0;j<edges.Length;j+=3){
                    int a=edges[j],b=edges[j+1],c=edges[j+2];
                    sum[a]+=values[b]+values[c];sum[b]+=values[a]+values[c];sum[c]+=values[a]+values[b];
                }
                for(int i=0;i<values.Length;i++)
                    if(counts[i]>0)values[i]=Lerp(values[i],sum[i]/counts[i],.68f);
            }
            for(int i=0;i<values.Length;i++){
                float f=values[weld[i]];
                ref var w=ref result[i];
                if(f<=w.weight3)continue;
                int id=bone;
                if(f>w.weight0){(id,w.boneIndex0)=(w.boneIndex0,id);(f,w.weight0)=(w.weight0,f);}
                if(f>w.weight1){(id,w.boneIndex1)=(w.boneIndex1,id);(f,w.weight1)=(w.weight1,f);}
                if(f>w.weight2){(id,w.boneIndex2)=(w.boneIndex2,id);(f,w.weight2)=(w.weight2,f);}
                w.boneIndex3=id;w.weight3=f;
            }
        }
        for(int i=0;i<weights.Length;i++){
            var w=result[i];
            float total=w.weight0+w.weight1+w.weight2+w.weight3;
            w.weight0/=total;w.weight1/=total;w.weight2/=total;w.weight3/=total;
            weights[i]=w;
        }
    }

    static T Store<T>(T data,string path) where T:UnityEngine.Object {
        var saved=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!saved){AssetDatabase.CreateAsset(data,path);return data;}
        EditorUtility.CopySerialized(data,saved);
        if(saved is Mesh skin&&data is Mesh source)skin.boneWeights=source.boneWeights;
        EditorUtility.SetDirty(saved);
        AssetDatabase.SaveAssetIfDirty(saved);
        UnityEngine.Object.DestroyImmediate(data);
        return saved;
    }
    void Bind(){
        var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Hospital/"+root.name+".fbx").GetComponentInChildren<MeshFilter>();
        var mesh=UnityEngine.Object.Instantiate(src.sharedMesh);
        mesh.name=root.name;
        var v=mesh.vertices;
        var n=mesh.normals;
        var tan=mesh.tangents;
        var weights=new BoneWeight[v.Length];
        var matrix=src.transform.localToWorldMatrix;
        for(int i=0;i<v.Length;i++){
            v[i]=matrix.MultiplyPoint3x4(v[i])+Vector3.forward*offset;
            n[i]=matrix.MultiplyVector(n[i]).normalized;
            if(i<tan.Length){
                Vector4 t=matrix.MultiplyVector(tan[i]).normalized;t.w=tan[i].w;tan[i]=t;
            }
            weights[i]=Skin(v[i]);
        }
        SmoothSkin(v,mesh.triangles,weights);
        mesh.vertices=v;mesh.normals=n;mesh.tangents=tan;
        mesh.boneWeights=weights;
        if(species==0)WardPatientBake.Refine(mesh);
        if(species==1)mesh=CrawlerFaceBake.Refine(mesh);
        mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix).ToArray();
        mesh.RecalculateBounds();
        var r=root.AddComponent<SkinnedMeshRenderer>();
        r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Hospital/"+root.name+".mat");
        if(species==0){
            // Keep the silhouette readable beyond the narrow flashlight cone.
            var cloth=new Material(r.sharedMaterial){name="PatientNight"};
            cloth.EnableKeyword("_WARD_PATIENT");
            cloth.EnableKeyword("_EMISSION");
            cloth.SetTexture("_EmissionMap",cloth.GetTexture("_BaseMap"));
            cloth.SetColor("_EmissionColor",new Color(.063f,.089f,.129f));
            cloth.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
            r.sharedMaterial=Store(cloth,Folder+"/PatientNight.mat");
            r.sharedMaterial.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(r.sharedMaterial);
            AssetDatabase.SaveAssetIfDirty(r.sharedMaterial);
        }
        r.bones=bones;r.rootBone=bones[0];r.sharedMesh=Store(mesh,Prefix+".asset");
        r.localBounds=new Bounds(Vector3.zero,Vector3.one*5);
        root.layer=10;
        var controller=root.AddComponent<CharacterController>();
        controller.height=new[]{2.05f,1.07f,2,3.18f}[species];
        controller.center=Vector3.up*(controller.height*.5f);
        controller.radius=new[]{.335f,.465f,.31f,.54f}[species];
        controller.stepOffset=.12f;controller.skinWidth=.022f;
        root.AddComponent<Animation>().playAutomatically=false;
        root.AddComponent<WardMonster>().voice=(WardVoice)species;
    }

    Vector3 shift;
    void Rotate(int i,float x,float y=0,float z=0)=>direction[i]=new Vector3(x,y,z);

    // Solve both knees in the sagittal plane. During stance the foot travels at the inverse
    // of the controller velocity. Swing has a quicker toe lift and a softer heel landing.
    void Legs(float phase,float speed,float period,bool run){
        for(int i=6;i<=12;i+=6){
            float t=Repeat(phase+(i==6?0:.5f),1);
            float contact=run?.38f:.57f;
            float stride=period*speed*contact;
            float swing=InverseLerp(contact,1,t);
            float travel=t<contact?stride*(.5f-t/contact):stride*(SmoothStep(0,1,swing)-.5f);
            float up=(run?.235f:.108f)*Sin(PI*Pow(swing,.79f));
            Vector3 thigh=rest[i+1]-rest[i],shin=rest[i+2]-rest[i+1];
            var end=thigh+shin-shift+new Vector3(0,up,travel);
            float lenA=new Vector2(thigh.y,thigh.z).magnitude,lenB=new Vector2(shin.y,shin.z).magnitude;
            float d=Min(new Vector2(end.y,end.z).magnitude,lenA+lenB-.001f);
            float angle=Atan2(end.z,-end.y);
            float upper=angle+Acos(Clamp((lenA*lenA+d*d-lenB*lenB)/(2*lenA*d),-1,1));
            float lower=angle-Acos(Clamp((lenB*lenB+d*d-lenA*lenA)/(2*lenB*d),-1,1));
            float pitch=(Atan2(thigh.z,-thigh.y)-upper)*Rad2Deg;
            float knee=(Atan2(shin.z,-shin.y)-lower)*Rad2Deg;
            Rotate(i,pitch,0,-shift.x*55);
            Rotate(i+1,knee-pitch);
            Rotate(i+2,-knee+(run?33:18)*Sin(PI*swing)*Sin(PI*swing*1.5f),0,shift.x*55);
        }
    }
    void Gait(float u,bool run,float period){
        float t=u*PI*2,step=Cos(t-.2f),sway=Sin(t);
        if(species==1){
            // Alternating diagonal pairs. The forearms pull while the hind legs push.
            shift=new Vector3(.031f*sway,-.028f+.027f*Cos(2*t),.026f*Sin(2*t));
            Rotate(1,5*Cos(t*2),11*step,7*sway);
            Rotate(2,-6*Sin(t*2),-9*step,-4*sway);
            for(int a=3;a<=9;a+=6){
                float side=a==3?1:-1,wave=side*step,lift=Max(0,side*sway);
                Rotate(a,-12*lift,-side*wave*27,side*10*lift);
                Rotate(a+1,-(run?36:22)*wave-12*lift,0,-side*16*lift);
                Rotate(a+2,25*wave+10*lift);
                Rotate(a+3,(run?31:22)*wave,side*10*wave);
                Rotate(a+4,17*Max(0,-side*sway)-11*wave);
            }
            return;
        }
        shift=new Vector3((run?.023f:.042f)*sway,run?-.061f-.049f*Cos(2*t-2.2f):-.045f-.031f*Cos(2*t-.24f),0);
        Legs(u,run?2.58f:.92f,period,run);
        Rotate(1,(run?14:2)+3*Cos(t*2-.6f),step*(run?14:8),-4*sway);
        Rotate(2,(run?-20:-4)+5*Sin(t*2),-step*10,6*Cos(t-1));
        for(int a=3;a<=9;a+=6){
            int s=a==3?1:-1;
            float wave=s*Cos(t-.47f);
            float gather=species==3?-24:species==2?-21:0;
            Rotate(a,(run?-27:-4)+(run?36:19)*wave,s*3,s*(gather==0?(run?12:3):gather));
            Rotate(a+1,(run?-34:-7)+(run?19:7)*s*Cos(t-.8f),0,-s*4);
            Rotate(a+2,11+10*s*Cos(t-1.38f),s*7);
        }
    }
    // Impact, delayed extremities, then a smaller counter-motion on the way back.
    static float Pulse(float t,float peak,float end)=>Ease(0,peak,t)*(1-Ease(peak,end,t));
    void React(int hit,float u){
        int s=hit==0?1:hit==1?-1:0;
        bool crush=s==0;
        float snap=Pulse(u,.16f,.64f),weight=Pulse(u,.31f,1),rebound=Pulse(u-.43f,.28f,.57f);
        float lag=Pulse(u-.07f,.26f,.83f)-.26f*rebound;
        float twist=s*(snap-.34f*rebound);
        switch(species){
            case 0:
                shift=new Vector3(-s*.065f*weight,-(crush?.194f:.072f)*weight,-.117f*weight);
                Legs(0,0,0,false);
                Rotate(1,crush?32*weight-24*snap:-14*snap+6*rebound,29*twist,16*twist);
                Rotate(2,crush?34*lag-35*snap:-24*snap+13*lag,24*twist,-17*s*lag);
                break;
            case 1:
                Rotate(1,(crush?-25:-13)*snap+9*rebound,26*twist,18*twist);
                Rotate(2,-36*snap+20*rebound,-28*s*lag,14*twist);
                break;
            case 2:
                Rotate(1,crush?35*weight-16*snap:-11*snap,35*twist,12*twist-6*s*lag);
                Rotate(2,-28*snap+17*lag,-19*s*lag,26*twist);
                break;
            default:
                Rotate(1,crush?-22*snap+20*weight:-10*snap,17*twist,10*twist);
                Rotate(2,crush?30*weight-20*snap:-15*lag,27*twist,9*twist);
                break;
        }
        for(int a=3;a<=9;a+=6){
            int side=a==3?1:-1;
            float lifted=side==s?1:.37f;
            if(species==1){
                Rotate(a,12*lag,-side*6*weight,-side*(crush?18:10)*weight);
                Rotate(a+1,9*snap,0,side*23*weight);
                Rotate(a+2,-12*lag);
            }else{
                float guard=species==2?1:0;
                Rotate(a,(crush?29:39*side*s)*lag-guard*34*weight,side*9*weight,side*(crush?29:38*lifted)*lag);
                Rotate(a+1,-(13+lifted*21+guard*43)*weight,0,-side*guard*20*weight);
                Rotate(a+2,18*lag-15*rebound,0,side*13*lag);
            }
        }
    }
    void Swing(float u){
        float draw=Pulse(u,.32f,.50f),reach=Pulse(u-.31f,.195f,.69f);
        float follow=Pulse(u-.46f,.165f,.54f),flick=Pulse(u-.35f,.19f,.52f);
        switch(species){
            case 0:
                shift=new Vector3(.061f*draw-.053f*reach,-.073f*draw-.115f*reach,.177f*reach-.062f*draw);
                Legs(0,0,0,false);
                Rotate(1,-13*draw+19*reach,39*draw-37*reach-11*follow,10*draw-7*follow);
                Rotate(2,-14*reach,-32*draw+21*reach,11*draw);
                Rotate(3,-64*draw-79*reach+21*follow,8*draw-16*follow,46*draw+6*reach);
                Rotate(4,-43*draw-12*reach-17*follow,0,-9*reach);
                Rotate(5,22*draw-32*flick,0,-15*flick);
                Rotate(9,-33*draw+28*reach,0,-16*reach);
                Rotate(10,-22*draw+10*follow);
                break;
            case 1: // Rear up on the hind legs, then spring forward with both claws.
                Rotate(1,-26*draw+12*reach,7*draw);
                Rotate(2,-23*draw-27*flick,0,12*follow);
                for(int a=3;a<=9;a+=6){
                    int s=a==3?1:-1;
                    Rotate(a,-25*draw-47*reach,-s*26*reach,s*12*draw);
                    Rotate(a+1,31*draw-34*reach,0,s*13*follow);
                    Rotate(a+2,21*follow-19*flick);
                }
                break;
            case 2: // A high, single-arm chop.
                Rotate(1,-9*draw+24*reach,-24*draw+29*reach,9*reach);
                Rotate(2,12*draw-18*reach,18*draw-17*reach);
                Rotate(9,-129*draw-99*reach+42*follow,9*reach,-19*draw+18*reach);
                Rotate(10,-48*draw-8*reach);
                Rotate(11,-28*flick);
                Rotate(3,-32*draw+26*reach,0,13*follow);
                Rotate(4,-40*draw-21*reach);
                break;
            default: // Wide two-handed slam with a late head drop.
                Rotate(1,-16*draw+28*reach,0,3*reach);
                Rotate(2,13*draw-8*reach+16*follow);
                for(int a=3;a<=9;a+=6){
                    int s=a==3?1:-1;
                    Rotate(a,-115*draw-92*reach+53*follow,-s*17*reach,s*(12*draw-19*reach));
                    Rotate(a+1,-28*draw-15*flick);
                    Rotate(a+2,16*draw-27*follow);
                }
                break;
        }
    }
    // Bend the knees before the torso lands. The arms take the load earlier on the way up.
    void Collapse(float u,bool rising){
        float t=rising?1-u:u;
        float buckle=Ease(.02f,.56f,t),land=Ease(.34f,.8f,t);
        float reach=Ease(.13f,.65f,t),slump=Ease(.56f,.89f,t);
        float brace=Pulse(t-.1f,.39f,.77f);
        float bounce=rising?0:Pulse(t-.79f,.07f,.21f);
        float size=rest[0].y;
        shift.z=size*(.23f*buckle-.25f*land);
        if(species==1){
            shift.z=.075f*land;
            Rotate(0,18*buckle);
            Rotate(1,-29*land-6*bounce);
            Rotate(2,-49*slump,26*slump,14*land);
            for(int a=3;a<=9;a+=6){
                int s=a==3?1:-1;
                Rotate(a,34*reach,-s*12*reach,s*12*buckle);
                Rotate(a+1,-47*land,s*9*slump,s*17*land);
                Rotate(a+2,-10*land,0,-s*13*land);
                Rotate(a+3,4*land,0,s*30*buckle);
                Rotate(a+4,-3*land,0,s*6*land);
            }
            return;
        }
        float pitch=19*buckle+69*land;
        float chest=species==0?61:species==3?75:86;
        Rotate(0,pitch);
        Rotate(1,(chest-88)*land+(rising?9:18)*brace-4*bounce);
        Rotate(2,12*brace-18*slump,36*slump,6*slump);
        for(int a=3;a<=9;a+=6){
            int s=a==3?1:-1;
            float lag=s>0?0:.055f;
            float thigh=Ease(.37f+lag,.82f,t)*(species==0?100:91);
            float shin=Ease(.04f+lag,.56f,t)*(species==0?89:species==2?86:81)+7*bounce;
            Rotate(a+3,thigh-pitch,0,s*4*land);
            Rotate(a+4,shin-thigh);
            Rotate(a+5,5*land,s*12*land);
            // The elbows flare out. Forearms swing forwards, then settle beside the head.
            float spread=species==3?14:species==2?19:38;
            Rotate(a,-(rising?42:53)*brace-(species==0?23:6)*land,s*8*reach,s*(spread+4*s)*reach);
            Rotate(a+1,-(rising?67:38)*brace-(109+4*s)*slump,0,-s*15*slump);
            Rotate(a+2,18*brace-38*slump,0,s*12*land);
        }
    }
    // Fit the actual skinned silhouette to the floor once at bake time.
    void GroundPose(Mesh sample,float weight){
        for(int i=0;i<bones.Length;i++)bones[i].localRotation=Quaternion.Euler(direction[i]);
        bones[0].localPosition=rest[0]+shift;
        root.GetComponent<SkinnedMeshRenderer>().BakeMesh(sample);
        sample.RecalculateBounds();
        shift.y-=weight*sample.bounds.min.y;
    }
    // Keep the Warden's full standing size outside the low double doors.
    void LowPassage(string name,float u,float period){
        bool moving=name=="DuckWalk";
        float t=2*PI*u,step=moving?Cos(t):0;
        float reach=name=="DuckAttack"?Pulse(u-.31f,.195f,.69f):0;
        shift=new Vector3(0,-.456f-.023f*Cos(2*t),-.19f);
        Legs(moving?u:0,moving?.9f:0,period,false);
        Rotate(1,53+2*Sin(2*t),3*step,0);
        Rotate(2,-38+3*Cos(2*t),-3*step);
        for(int a=3;a<=9;a+=6){
            int side=a==3?1:-1;
            direction[a+3].z-=side*4;
            direction[a+5].z+=side*4;
            Rotate(a,-52+side*step*11-41*reach,-side*6*reach,-side*39);
            Rotate(a+1,-49+side*step*6-14*reach,0,side*2);
            Rotate(a+2,12-23*reach);
        }
    }
    void Clip(string name,float duration,bool loop=false,int hit=-1){
        var clip=new AnimationClip{name=name,legacy=true,frameRate=30,wrapMode=loop?WrapMode.Loop:WrapMode.ClampForever};
        int frames=RoundToInt(duration*30);
        var rotations=bones.Select(b=>new List<Quaternion>()).ToArray();
        var positions=new List<Vector3>();
        bool prone=name=="Fall"||name=="GetUp";
        var sampleMesh=prone?new Mesh():null;
        for(int frame=0;frame<=frames;frame++){
            float u=frame/(float)frames;
            if(loop&&frame==frames)u=0;
            Array.Clear(direction,0,direction.Length);shift=Vector3.zero;
            if(prone){
                Collapse(u,name=="GetUp");
                GroundPose(sampleMesh,Ease(0,.18f,name=="GetUp"?1-u:u));
            }else if(hit>=0)React(hit,u);
            else if(name=="Attack")Swing(u);
            else if(name is "DuckWalk" or "DuckAttack" or "Crouch")LowPassage(name,u,duration);
            else if(name=="Idle"){
                float wave=Sin(u*2*PI);
                Rotate(1,2.6f*wave,1.7f*wave,1.8f*wave);
                Rotate(2,-4*wave,7*Sin(u*4*PI),3*wave);
                Rotate(3,-3*wave);Rotate(9,4*wave);
            }else Gait(u,name=="Run",duration);
            positions.Add(rest[0]+shift);
            for(int i=0;i<bones.Length;i++)rotations[i].Add(Quaternion.Euler(direction[i]));
        }
        if(prone){
            UnityEngine.Object.DestroyImmediate(sampleMesh);
            bones[0].localPosition=rest[0];
            foreach(var bone in bones)bone.localRotation=Quaternion.identity;
        }
        void Curve(int index,string property,Func<int,float> sample){
            var keys=Enumerable.Range(0,frames+1).Select(j=>new Keyframe(j*duration/frames,sample(j))).ToArray();
            var curve=new AnimationCurve(keys);
            for(int i=0;i<keys.Length;i++)curve.SmoothTangents(i,0);
            clip.SetCurve(AnimationUtility.CalculateTransformPath(bones[index],root.transform),typeof(Transform),property,curve);
        }
        for(int c=0;c<3;c++)Curve(0,"localPosition."+"xyz"[c],j=>positions[j][c]);
        for(int i=prone?0:1;i<bones.Length;i++)
            for(int c=0;c<4;c++)Curve(i,"localRotation."+"xyzw"[c],j=>rotations[i][j][c]);
        clip.EnsureQuaternionContinuity();
        var settings=AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime=loop;AnimationUtility.SetAnimationClipSettings(clip,settings);
        motions.Add(Store(clip,Prefix+"/"+name+".anim"));
    }
    void Bake(){
        try{
            Bind();
            if(!AssetDatabase.IsValidFolder(Prefix))AssetDatabase.CreateFolder(Folder,root.name);
            float time=new[]{1f,.83f,.95f,1.32f}[species];
            Clip("Idle",2.4f,true);
            Clip("HitLeft",.4f*time,false,0);Clip("HitRight",.46f*time,false,1);Clip("HitHeavy",.65f*time,false,2);
            Clip("Attack",1.1f*time);
            Clip("Walk",species==1?.74f:species==3?1.48f:1.2f,true);
            Clip("Run",species==1?.44f:species==3?.81f:.666667f,true);
            if(species==3){
                Clip("DuckWalk",1.28f,true);Clip("Crouch",1.8f,true);Clip("DuckAttack",1.1f*time);
            }
            if(species==0)PatientRecoveryClips.Append(root,Prefix,motions);
            else {Clip("Fall",.8f*time);Clip("GetUp",1.2f*time);}
            var anim=root.GetComponent<Animation>();
            AnimationUtility.SetAnimationClips(anim,motions.ToArray());
            anim.clip=motions[0];
            PrefabUtility.SaveAsPrefabAsset(root,Prefix+".prefab");
        }finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    [MenuItem("Horora/Hospital/Bake monster motions")]
    public static void Generate(){
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/Game/Art/Hospital","Monsters");
        for(int i=0;i<Species.Length;i++)new WardRig(i).Bake();
        AssetDatabase.SaveAssets();
    }
    public static GameObject Spawn(string kind,Transform parent){
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+kind+".prefab");
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
    }
}
