using System;
using UnityEngine;

namespace Ponyeo {
    public partial class HororaPlayer {
        // Keep the live skeleton, animation state, hand controllers, renderer
        // property blocks and the mirror's portrait material slot intact.
        sealed class Outfit {
            readonly SkinnedMeshRenderer body,trim;
            readonly Mesh uniform,uniformTrim,forest,casualTrim,rain;
            readonly Material[] normal,detective,raincoat;
            readonly float[] grips;
            readonly Transform leftElbow,rightElbow,root;
            readonly int liftL,liftR,stepL,stepR,rainFoldL,rainFoldR;
            readonly Transform hipL,hipR,kneeL,kneeR;

            readonly Transform chest,hips,wristL,wristR;
            readonly Matrix4x4 chestSpace,hipSpace;
            readonly int trailL,trailR,flareL,flareR,archL,archR;

            // Evaluate in the frame of the animated chest, even during spins and falls.
            void Drape(Transform elbow,Transform wrist,int lift,int trail,int flare,int arch){
                Vector3 e=chestSpace.MultiplyPoint3x4(chest.InverseTransformPoint(elbow.position));
                Vector3 w=chestSpace.MultiplyPoint3x4(chest.InverseTransformPoint(wrist.position));
                float Ramp(float lo,float hi,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,value));
                float height=Ramp(1.035f,1.29f,e.z);
                float curl=Ramp(.86f,1.10f,w.z);
                float reach=Ramp(.012f,.185f,-e.y);
                float back=Ramp(.025f,.169f,e.y);
                float side=Ramp(.178f,.34f,Mathf.Abs(e.x));
                float up=Mathf.Max(height,Mathf.Max(reach,Mathf.Max(.84f*back,side)));
                float free=Mathf.Max(.58f*curl,.56f*side);
                float front=Mathf.Max(reach,Mathf.Max(free,height*(1-back)));
                // With a close bent wrist (torch, phone, V sign), the forearm
                // passes through the near edge even when the elbow is low.
                float tucked=curl*Ramp(1.04f,1.22f,w.z)*Ramp(-.28f,-.16f,w.y);
                front=Mathf.Max(front,.70f*tucked);
                float rear=Mathf.Max(.81f*back,Mathf.Max(.31f*side,.64f*height*(1-reach)));
                // Raised forearms leave the upper arm close to the ribs.
                // Open the hem in front of the elbow instead of pinning
                // the whole side of the cape at shoulder height.
                float bent=Ramp(.855f,1.058f,w.z)*Ramp(1.243f,1.14f,e.z)
                           *Ramp(.025f,-.068f,w.y);
                float normal=100*(1-bent);
                body.SetBlendShapeWeight(arch,100*bent);
                body.SetBlendShapeWeight(lift,normal*front);
                body.SetBlendShapeWeight(trail,normal*rear);
                body.SetBlendShapeWeight(flare,normal*Mathf.Max(.835f*tucked,Mathf.Max(free,up)));
            }

            // Each pleat follows the angular span of both legs. The fold at
            // the centre is shared, even when the knees cross the midline.
            const int Panels=24;
            readonly Transform[] liveBones,skirtBones;
            readonly Transform[] panels=new Transform[Panels];
            readonly Quaternion[] panelRest=new Quaternion[Panels];
            readonly Vector3[] axes=new Vector3[Panels],radial=new Vector3[Panels];
            readonly Vector3[] origins=new Vector3[Panels],scales=new Vector3[Panels];
            readonly Transform footL,footR;
            readonly float[] angles=new float[Panels];

            Transform[] BindPanels(Transform model){
                var source=model.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>().bones;
                var result=new Transform[source.Length];
                for(int j=0;j<source.Length;j++){
                    Transform b=source[j];
                    if(!b.name.StartsWith("Pleat_",StringComparison.Ordinal)){
                        result[j]=Array.Find(liveBones,t=>t.name==b.name);
                        if(!result[j])throw new InvalidOperationException("Missing outfit bone "+b.name);
                        continue;
                    }
                    int i=int.Parse(b.name.Substring(6));
                    var panel=new GameObject(b.name).transform;
                    panel.SetParent(hips,false);
                    panel.SetLocalPositionAndRotation(b.localPosition,b.localRotation);
                    panel.localScale=b.localScale;
                    panels[i]=result[j]=panel;
                    panelRest[i]=panel.localRotation;
                    origins[i]=panel.localPosition;
                    scales[i]=panel.localScale;
                    // FBX reflects X on import. Derive the rotation axis from
                    // the imported bind pose to keep either side consistent.
                    var v=hipSpace.MultiplyPoint3x4(panel.localPosition);
                    radial[i]=new Vector3(v.x/.133f,v.y/.107f,0).normalized;
                    var down=hipSpace.inverse.MultiplyVector(Vector3.back);
                    axes[i]=Vector3.Cross(down,hipSpace.inverse.MultiplyVector(radial[i])).normalized;
                }
                if(Array.Exists(panels,t=>!t))throw new InvalidOperationException("Missing pleat supports");
                return result;
            }

            void FitSkirt(){
                Vector3 Local(Transform bone)=>hipSpace.MultiplyPoint3x4(hips.InverseTransformPoint(bone.position));
                Vector3 a=Local(kneeL),b=Local(kneeR),shoeA=Local(footL),shoeB=Local(footR);
                Vector3 up=hipSpace.inverse.MultiplyVector(Vector3.forward);
                float Ramp(float lo,float hi,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,v));
                float Bend(Vector3 knee,Vector3 shoe,Vector3 dir){
                    float r=Vector3.Dot(dir,knee);
                    float cross=Mathf.Abs(dir.x*knee.y-dir.y*knee.x);
                    float support=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.249f,.083f,cross));
                    float radius=.107f+.026f*dir.x*dir.x;
                    float angle=Mathf.Atan2(r-radius+.09f,.943f-knee.z)*Mathf.Rad2Deg;
                    float rear=Ramp(.13f,.36f,shoe.y)*Ramp(-.15f,.75f,dir.y)
                              *Ramp(.29f,.09f,Mathf.Abs(dir.x*shoe.y-dir.y*shoe.x));
                    float thigh=Mathf.Clamp(angle-3,0,131)*support*Ramp(.024f,.124f,r);
                    // While rolling backwards the shin crosses other pleats
                    // before the knee turns. Include that part of the leg.
                    Vector3 mid=Vector3.Lerp(knee,shoe,.47f);
                    float shin=131*Ramp(.94f,1.135f,mid.z)*Ramp(0,.102f,Vector3.Dot(dir,mid))
                               *Ramp(.246f,.089f,Mathf.Abs(dir.x*mid.y-dir.y*mid.x));
                    float folded=145*Ramp(1.176f,1.218f,knee.z)*Ramp(.30f,.14f,cross)*Ramp(-.02f,.06f,r);
                    return Mathf.Max(Mathf.Max(29*rear,thigh),Mathf.Max(shin,folded));
                }
                for(int i=0;i<Panels;i++)
                    angles[i]=Mathf.Max(Bend(a,shoeA,radial[i]),Bend(b,shoeB,radial[i]));
                for(int i=0;i<Panels;i++){
                    float angle=angles[i];
                    float near=Mathf.Max(angles[(i+1)%Panels],angles[(i+Panels-1)%Panels]);
                    angle=Mathf.Max(angle,near*.904f);
                    // Carry a high fold into the neighbouring panels, so
                    // adjacent panels cannot hinge in opposite directions.
                    for(int j=2;j<=6;j++){
                        float support=Mathf.Max(angles[(i+j)%Panels],angles[(i+Panels-j)%Panels]);
                        angle=Mathf.Max(angle,support*.904f-22*(j-1));
                    }
                    // At deep flexion the material gathers above the knee
                    // rather than projecting its entire length past the foot.
                    float lift=.079f*Ramp(37,93,angle)+.18f*Ramp(90,128,angle)+.061f*Ramp(130,145,angle)
                              +.032f*Mathf.Pow(Ramp(.5f,1,-radial[i].y),8)*Ramp(23,79,angle);
                    panels[i].localPosition=origins[i]+up*lift;
                    Vector3 scale=scales[i];
                    float tuck=1-.54f*Ramp(56,95,angle);
                    scale.x*=tuck;
                    scale.z*=tuck;
                    scale.y*=1-.52f*Ramp(52,100,angle)-.285f*Ramp(96,122,angle);
                    panels[i].localScale=scale;
                    panels[i].localRotation=Quaternion.AngleAxis(angle,axes[i])*panelRest[i];
                }
            }

            public void Fit(){
                bool wet=body.sharedMesh==rain;
                if(!wet){
                    if(body.sharedMesh==forest){
                        Drape(leftElbow,wristL,liftL,trailL,flareL,archL);
                        Drape(rightElbow,wristR,liftR,trailR,flareR,archR);
                        FitSkirt();
                    }
                    return;
                }
                void Step(Transform hip,Transform knee,int index,int gather){
                    Vector3 leg=(knee.position-hip.position).normalized;
                    float elevation=Mathf.InverseLerp(-.935f,.215f,Vector3.Dot(leg,root.up));
                    float forward=Mathf.Clamp01(2*Vector3.Dot(leg,root.forward));
                    body.SetBlendShapeWeight(index,100*elevation*forward);
                    // Gather the hem only near the top of a kick, clear of the walk cycle.
                    float high=Mathf.InverseLerp(.52f,.95f,elevation);
                    body.SetBlendShapeWeight(gather,100*Mathf.SmoothStep(0,1,high)*forward);
                }
                Step(hipL,kneeL,stepL,rainFoldL);
                Step(hipR,kneeR,stepR,rainFoldR);
            }

            public Outfit(Transform visual,Transform model,Transform rainModel){
                body=visual.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
                trim=visual.Find("Skin_L").GetComponent<SkinnedMeshRenderer>();
                uniform=body.sharedMesh;
                uniformTrim=trim.sharedMesh;
                forest=model.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>().sharedMesh;
                // Both costumes export the same hands. Use the copy with the original rig.
                casualTrim=Match(rainModel,trim);
                rain=Match(rainModel,body);
                var bones=liveBones=body.bones;
                Transform Bone(string name)=>Array.Find(bones,b=>b.name==name);
                footL=Bone("Foot.L");footR=Bone("Foot.R");
                chest=Bone("Chest");hips=Bone("Hips");
                wristL=Bone("Hand.L");wristR=Bone("Hand.R");
                var bind=uniform.bindposes;
                chestSpace=Matrix4x4.Scale(Vector3.one*100)*bind[Array.IndexOf(bones,chest)].inverse;
                hipSpace=Matrix4x4.Scale(Vector3.one*100)*bind[Array.IndexOf(bones,hips)].inverse;
                skirtBones=BindPanels(model);
                leftElbow=Bone("Forearm.L");rightElbow=Bone("Forearm.R");
                hipL=Bone("Thigh.L");hipR=Bone("Thigh.R");
                kneeL=Bone("Shin.L");kneeR=Bone("Shin.R");
                stepL=rain.GetBlendShapeIndex("StepL");
                stepR=rain.GetBlendShapeIndex("StepR");
                rainFoldL=rain.GetBlendShapeIndex("GatherL");
                rainFoldR=rain.GetBlendShapeIndex("GatherR");
                if(rainFoldL<0||rainFoldR<0||stepL<0||stepR<0)throw new InvalidOperationException("Missing hem folds");
                root=visual.parent;
                liftL=forest.GetBlendShapeIndex("LiftL");
                liftR=forest.GetBlendShapeIndex("LiftR");
                trailL=forest.GetBlendShapeIndex("TrailL");
                trailR=forest.GetBlendShapeIndex("TrailR");
                flareL=forest.GetBlendShapeIndex("FlareL");
                flareR=forest.GetBlendShapeIndex("FlareR");
                archL=forest.GetBlendShapeIndex("ArchL");
                archR=forest.GetBlendShapeIndex("ArchR");
                if(archL<0||archR<0||liftL<0||liftR<0||trailL<0||trailR<0||flareL<0||flareR<0)throw new InvalidOperationException("Missing cape folds");
                grips=new float[uniformTrim.blendShapeCount];
                normal=body.sharedMaterials;
                detective=new Material[]{normal[0],normal[1],
                    Resources.Load<Material>("Forest/Blouse"),Resources.Load<Material>("Forest/Cape"),
                    Resources.Load<Material>("Forest/Skirt"),Resources.Load<Material>("Forest/Boot")};
                raincoat=new Material[]{normal[0],normal[1],
                    Resources.Load<Material>("Rain/Hosiery"),Resources.Load<Material>("Rain/Coat"),
                    Resources.Load<Material>("Rain/Pleats"),Resources.Load<Material>("Rain/Wellie"),
                    Resources.Load<Material>("Rain/CameraBag")};
                if(rain.subMeshCount!=raincoat.Length || Array.Exists(raincoat,m=>!m))
                    throw new InvalidOperationException("Raincoat material mismatch");
                if(forest.subMeshCount!=detective.Length || Array.Exists(detective,m=>!m))
                    throw new InvalidOperationException("Forest clothing material mismatch");
            }

            static Mesh Match(Transform model,SkinnedMeshRenderer target){
                var source=model.Find(target.name).GetComponent<SkinnedMeshRenderer>();
                var a=source.bones;
                var b=target.bones;
                if(a.Length!=b.Length)throw new InvalidOperationException("Outfit rig size mismatch");
                for(int i=0;i<a.Length;i++)
                    if(a[i].name!=b[i].name)throw new InvalidOperationException("Outfit rig mismatch at "+a[i].name);
                var mesh=source.sharedMesh;
                var live=target.sharedMesh;
                if(mesh.blendShapeCount<live.blendShapeCount)throw new InvalidOperationException("Outfit grip count mismatch");
                for(int i=0;i<live.blendShapeCount;i++)
                    if(mesh.GetBlendShapeName(i)!=live.GetBlendShapeName(i))throw new InvalidOperationException("Outfit grip mismatch");
                return mesh;
            }

            public void Toggle(){
                var current=body.sharedMesh;
                bool wearForest=current==uniform;
                bool wearRain=current==forest;
                for(int i=0;i<grips.Length;i++)grips[i]=trim.GetBlendShapeWeight(i);
                body.bones=wearForest?skirtBones:liveBones;
                body.sharedMesh=wearForest?forest:wearRain?rain:uniform;
                body.sharedMaterials=wearForest?detective:wearRain?raincoat:normal;
                trim.sharedMesh=wearForest||wearRain?casualTrim:uniformTrim;
                for(int i=0;i<grips.Length;i++)trim.SetBlendShapeWeight(i,grips[i]);
                Fit();
            }
        }

        Outfit outfit;
        internal void FitOutfit()=>outfit?.Fit();

        internal void ToggleOutfit(){
            if(outfit==null){
                var model=Resources.Load<GameObject>("Forest/Forest");
                var rainModel=Resources.Load<GameObject>("Rain/Rain");
                if(!model||!rainModel||!visual||!visual.Find("Twins_Body")||!visual.Find("Skin_L"))return;
                outfit=new Outfit(visual,model.transform,rainModel.transform);
                gameObject.AddComponent<HororaOutfit>().player=this;
            }
            outfit.Toggle();
        }
    }

    // HospitalTour poses the arms in LateUpdate too. Fit the outfit after
    // the final pose, before the dressing-room mirror renders.
    [DefaultExecutionOrder(250)]
    public sealed class HororaOutfit : MonoBehaviour {
        internal HororaPlayer player;
        void LateUpdate(){
            if(player && player.isActiveAndEnabled)player.FitOutfit();
        }
    }
}
