using System;
using UnityEngine;

namespace Ponyeo {
    public partial class HororaPlayer {
        // Keep the live skeleton, animation state, hand controllers, renderer
        // property blocks and the mirror's portrait material slot intact.
        sealed class Outfit {
            SkinnedMeshRenderer body;
            readonly SkinnedMeshRenderer uniform,detective,raincoat,trim,casualHands;
            readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
            readonly int gripCount;
            readonly Transform leftElbow,rightElbow,root;
            readonly int liftL,liftR,stepL,stepR,strideL,strideR,rainFoldL,rainFoldR,rainLap,kneeFoldL,kneeFoldR;
            readonly Transform hipL,hipR,kneeL,kneeR;

            readonly Transform chest,hips,wristL,wristR;
            readonly Matrix4x4 chestSpace,hipSpace;
            readonly int sleeveL,sleeveR;
            readonly int trailL,trailR,flareL,flareR,archL,archR;

            // Evaluate in the frame of the animated chest, even during spins and falls.
            void Drape(Transform elbow,Transform wrist,int sleeve,int lift,int trail,int flare,int arch,float dt){
                Vector3 e=chestSpace.MultiplyPoint3x4(chest.InverseTransformPoint(elbow.position));
                Vector3 w=chestSpace.MultiplyPoint3x4(chest.InverseTransformPoint(wrist.position));
                float Ramp(float lo,float hi,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,value));
                // Follow the final arm pose, including flashlight aim and IK.
                var upper=(elbow.position-elbow.parent.position).normalized;
                var lower=(wrist.position-elbow.position).normalized;
                body.SetBlendShapeWeight(sleeve,100*Ramp(.85f,-.28f,Vector3.Dot(upper,lower)));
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
                // A vertical forearm needs the same clearance even when
                // the shoulder rises on a footfall.
                float upright=Ramp(.136f,.207f,w.z-e.z);
                float vertical=upright*Ramp(.025f,-.094f,w.y);
                bent=Mathf.Max(bent,vertical*Ramp(1.285f,1.177f,e.z));
                // Estimate how far the sleeve reaches through the front lip.
                // A low wrist can pass underneath, even on a long stride.
                float forward=0;
                for(int i=0;i<=4;i++){
                    var v=Vector3.Lerp(e,w,i*.25f);
                    float depth=-v.y+.33f*(Mathf.Abs(v.x)-.20f);
                    float through=Mathf.InverseLerp(.077f,.202f,depth);
                    float high=Mathf.InverseLerp(.918f,1.200f,v.z);
                    forward=Mathf.Max(forward,Mathf.Min(through,high));
                }
                // Steep sleeves can catch on the inside of the binding
                // even after the wrist has passed above it.
                float highElbow=Ramp(1.045f,1.138f,e.z);
                float reachLimit=Ramp(.120f,.162f,-e.y);
                float press=.86f*forward+.24f*reachLimit
                            +upright*Ramp(.242f,.160f,-w.y)*.135f;
                // At a full reach the elbow itself displaces the cloth,
                // irrespective of whether the hand points up or down.
                float underClasp=upright*Ramp(.233f,.191f,Mathf.Abs(e.x));
                float extended=Ramp(.275f,.321f,-w.y)*Ramp(.91f,1.08f,w.z);
                float sweep=Ramp(.11f,.14f,-e.y)*Ramp(.04f,-.07f,w.z-e.z);
                float limit=Mathf.Max(highElbow,Mathf.Max(underClasp,reachLimit));
                float contact=bent*Mathf.Clamp01(Mathf.Max(press,Mathf.Max(limit,Mathf.Max(sweep,extended))));
                float rearContact=Ramp(.094f,.142f,e.y);
                float clearance=Mathf.Max(rearContact,Mathf.Max(Ramp(.080f,.109f,-e.y),
                                Mathf.Max(Ramp(1.056f,1.15f,e.z),Ramp(.247f,.30f,Mathf.Abs(e.x)))));
                float normal=100*(1-bent)*clearance;
                // Let the binding settle after contact. A straightening arm
                // takes up this fold as the cloth rolls over the shoulder.
                if(capeReady && dt>0 && dt<=.1f){
                    float last=body.GetBlendShapeWeight(arch)*.01f;
                    contact=Mathf.Max(contact,Mathf.Min(bent,last*Mathf.Exp(-12f*dt)));
                }
                body.SetBlendShapeWeight(arch,100*contact);
                body.SetBlendShapeWeight(lift,normal*front);
                body.SetBlendShapeWeight(trail,normal*rear);
                body.SetBlendShapeWeight(flare,normal*Mathf.Max(.835f*tucked,Mathf.Max(free,up)));
            }

            // A strip of hinged masses along the cape. The shoulders are
            // pinned in Blender. All collision tests use chest bind metres.
            const int CapeCount=17;
            sealed class CapePanel {
                public Transform bone,hem;
                public Quaternion hemRest;
                public Vector3 hemAxis;
                public float tip,tipSpeed;
                public Quaternion rest;
                public Vector3 pivot,outward,axis,origin,slide;
                public float swing,speed,torque,minimum;
                public Vector3 previous,velocity;
            }
            readonly CapePanel[] cape=new CapePanel[CapeCount];
            bool capeReady;

            void BindCape(int i,Transform source,Transform bone){
                var pivot=chestSpace.MultiplyPoint3x4(source.localPosition);
                var radial=new Vector3(pivot.x,pivot.y,0).normalized;
                var space=chestSpace.inverse;
                cape[i]=new CapePanel {
                    bone=bone,rest=bone.localRotation,pivot=pivot,outward=radial,
                    origin=bone.localPosition,
                    slide=space.MultiplyVector(Vector3.left*Mathf.Sign(pivot.x))*
                          Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.5f,6.6f,Mathf.Abs(i-8))),
                    axis=Vector3.Cross(space.MultiplyVector(Vector3.back),
                                       space.MultiplyVector(radial)).normalized
                };
            }

            // Project a contact onto the hinge's arc. Only the torso and
            // the two sleeves enter this solver. Hair has no contact proxies.
            static float Clearance(Vector3 point,Vector3 tangent,Vector3 a,Vector3 b,float radius){
                var ab=b-a;
                var t=Mathf.Clamp01(Vector3.Dot(point-a,ab)/Mathf.Max(.00001f,ab.sqrMagnitude));
                var d=point-(a+t*ab);
                if(d.sqrMagnitude>=radius*radius)return 0;
                float along=Vector3.Dot(d,tangent);
                return Mathf.Sqrt(Mathf.Max(0,radius*radius-d.sqrMagnitude+along*along))-along;
            }

            void SwingCape(float dt){
                var local=chestSpace*chest.worldToLocalMatrix;
                var world=local.inverse;
                Vector3 At(Transform t)=>local.MultiplyPoint3x4(t.position);
                var waist=At(hips);
                var shoulderL=At(leftElbow.parent);
                var shoulderR=At(rightElbow.parent);
                var elbowL=At(leftElbow);
                var elbowR=At(rightElbow);
                var handL=At(wristL);
                var handR=At(wristR);
                // Reset inertia across outfit changes, teleports and long stalls.
                bool reset=!capeReady||dt>.10f;
                if(dt<=0 && !reset)return;
                float step=Mathf.Clamp(dt,.001f,.1f);
                var gravity=local.MultiplyVector(Physics.gravity);
                foreach(var p in cape){
                    var r=p.outward;
                    var anchor=world.MultiplyPoint3x4(p.pivot);
                    var delta=anchor-p.previous;
                    p.previous=anchor;
                    if(reset || delta.sqrMagnitude>.25f){
                        p.velocity=Vector3.zero;
                        p.torque=0;
                        p.swing=p.speed=p.tip=p.tipSpeed=0;
                    }else{
                        var old=p.velocity;
                        p.velocity=Vector3.Lerp(old,delta/step,1-Mathf.Exp(-16*step));
                        // Air drag and lag behind the moving shoulder.
                        var drag=-p.velocity*(1.92f*p.velocity.magnitude);
                        var accel=local.MultiplyVector(drag-.30f*(p.velocity-old)/step);
                        float drive=Vector3.Dot(accel+gravity,r);
                        p.torque=Mathf.Clamp(drive,-9,32)*3.25f;
                    }

                    // Sample torso and arm contact at mid-height and hem.
                    float radius=.218f+.052f*r.x*r.x;
                    float angle=-.12f;
                    for(int j=0;j<3;j++){
                        float f=.54f+.23f*j;
                        float span=radius-Vector3.Dot(p.pivot,r);
                        var rest=r*span+Vector3.back*.211f;
                        var tangent=(r*.211f+Vector3.forward*span).normalized;
                        float length=f*rest.magnitude;
                        var point=p.pivot+rest*f+tangent*(length*angle);
                        float push=Clearance(point,tangent,new Vector3(0,0,1.21f),waist,.128f);
                        void Sleeve(Vector3 shoulder,Vector3 elbow,Vector3 hand){
                            push=Mathf.Max(push,Clearance(point,tangent,shoulder,elbow,.078f));
                            push=Mathf.Max(push,Clearance(point,tangent,elbow,hand,.074f));
                        }
                        Sleeve(shoulderL,elbowL,handL);
                        Sleeve(shoulderR,elbowR,handR);
                        angle+=push/length;
                    }
                    p.minimum=Mathf.Min(angle,.28f);
                }
                capeReady=true;
                // Semi-implicit springs, substepped for low frame rates.
                int steps=Mathf.CeilToInt(step*120);
                float h=step/steps;
                for(int s=0;s<steps;s++){
                    for(int i=0;i<CapeCount;i++){
                        var p=cape[i];
                        float bend=0,hemBend=0;
                        if(i>0){
                            bend+=cape[i-1].swing-p.swing;
                            hemBend+=cape[i-1].tip-p.tip;
                        }
                        if(i+1<CapeCount){
                            bend+=cape[i+1].swing-p.swing;
                            hemBend+=cape[i+1].tip-p.tip;
                        }
                        // Solve both rows in chest space. The free hem has
                        // lower stiffness and trails a change of direction.
                        p.speed+=h*(p.torque-201*p.swing-16*p.speed+295*bend);
                        p.tipSpeed+=h*(.52f*p.torque+131*(p.swing-p.tip)-12*p.tipSpeed+184*hemBend);
                    }
                    foreach(var p in cape){
                        float a=p.swing+h*p.speed;
                        p.swing=Mathf.Clamp(a,p.minimum,.44f);
                        if(a!=p.swing)p.speed=0;
                        float tip=p.tip+h*p.tipSpeed;
                        p.tip=Mathf.Clamp(tip,Mathf.Max(p.minimum,p.swing-.28f),p.swing+.33f);
                        if(tip!=p.tip)p.tipSpeed=0;
                    }
                }
                // A vertical forearm tucked in against the chest can pinch the
                // front binding. Let it slip sideways rather than lifting it higher.
                float Slip(Vector3 elbow,Vector3 hand){
                    float gap=Mathf.Min(Mathf.Abs(elbow.x),Mathf.Abs(hand.x));
                    float upright=Mathf.InverseLerp(.130f,.205f,hand.z-elbow.z);
                    float front=Mathf.InverseLerp(-.05f,-.125f,hand.y);
                    return Mathf.Clamp(.188f-gap,0,.036f)*upright*front;
                }
                float slipL=Slip(elbowL,handL),slipR=Slip(elbowR,handR);
                foreach(var p in cape){
                    if(p.slide!=Vector3.zero)p.bone.localPosition=p.origin+p.slide*(p.pivot.x<0?slipL:slipR);
                    // Keep the embroidery at the front close to the clasp.
                    float free=Mathf.Lerp(.31f,1,Mathf.InverseLerp(-1,.35f,p.outward.y));
                    p.bone.localRotation=Quaternion.AngleAxis(p.swing*free*Mathf.Rad2Deg,p.axis)*p.rest;
                    p.hem.localRotation=Quaternion.AngleAxis((p.tip-p.swing)*free*Mathf.Rad2Deg,p.hemAxis)*p.hemRest;
                }
            }

            // Each pleat follows the angular span of both legs. The fold at
            // the centre is shared, even when the knees cross the midline.
            const int Panels=24;
            readonly Transform[] liveBones;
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
                    if(b.name.StartsWith("Hem_",StringComparison.Ordinal))continue;
                    if(b.name.StartsWith("Cape_",StringComparison.Ordinal)){
                        var hinge=new GameObject(b.name).transform;
                        hinge.SetParent(chest,false);
                        hinge.SetLocalPositionAndRotation(b.localPosition,b.localRotation);
                        result[j]=hinge;
                        BindCape(int.Parse(b.name.Substring(5)),b,hinge);
                        continue;
                    }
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
                if(Array.Exists(cape,p=>p==null))throw new InvalidOperationException("Missing cape supports");
                // Import order may put a child ahead of its support.
                for(int j=0;j<source.Length;j++){
                    var b=source[j];
                    if(!b.name.StartsWith("Hem_",StringComparison.Ordinal))continue;
                    var p=cape[int.Parse(b.name.Substring(4))];
                    var hem=new GameObject(b.name).transform;
                    hem.SetParent(p.bone,false);
                    hem.SetLocalPositionAndRotation(b.localPosition,b.localRotation);
                    hem.localScale=b.localScale;
                    p.hem=result[j]=hem;
                    p.hemRest=b.localRotation;
                    p.hemAxis=Quaternion.Inverse(p.rest)*p.axis;
                }
                if(Array.Exists(cape,p=>!p.hem))throw new InvalidOperationException("Missing cape hem");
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

            public bool WearingRaincoat=>body==raincoat;
            public void Fit(float dt=0,float pickup=0){
                // The hand controllers retain the original Skin_L as their
                // target, including the phone shading set after arm IK.
                if(casualHands.enabled){
                    for(int i=0;i<gripCount;i++)casualHands.SetBlendShapeWeight(i,trim.GetBlendShapeWeight(i));
                    trim.GetPropertyBlock(properties);
                    casualHands.SetPropertyBlock(properties);
                }
                if(!WearingRaincoat){
                    if(body==detective){
                        Drape(leftElbow,wristL,sleeveL,liftL,trailL,flareL,archL,dt);
                        Drape(rightElbow,wristR,sleeveR,liftR,trailR,flareR,archR,dt);
                        FitSkirt();
                        SwingCape(dt);
                    }
                    return;
                }
                // Both knees support the same panel while reaching down.
                // Don't stack walking and high-kick folds on this low crouch.
                if(pickup>0){
                    body.SetBlendShapeWeight(rainLap,57*pickup);
                    body.SetBlendShapeWeight(stepL,0);
                    body.SetBlendShapeWeight(stepR,0);
                    body.SetBlendShapeWeight(strideL,0);
                    body.SetBlendShapeWeight(strideR,0);
                    body.SetBlendShapeWeight(rainFoldL,0);
                    body.SetBlendShapeWeight(rainFoldR,0);
                    body.SetBlendShapeWeight(kneeFoldL,28*pickup);
                    body.SetBlendShapeWeight(kneeFoldR,6*pickup);
                    return;
                }
                float Elevation(Transform hip,Transform knee)=>
                    Mathf.InverseLerp(-.935f,.215f,Vector3.Dot((knee.position-hip.position).normalized,root.up));
                float left=Elevation(hipL,kneeL),right=Elevation(hipR,kneeR);
                float lap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.96f,Mathf.Min(left,right)));
                body.SetBlendShapeWeight(rainLap,100*lap);
                float Fold(Transform hip,Transform knee){
                    float slope=Vector3.Dot((knee.position-hip.position).normalized,root.up);
                    return 100*lap*Mathf.InverseLerp(.13f,.75f,slope);
                }
                body.SetBlendShapeWeight(kneeFoldL,Fold(hipL,kneeL));
                body.SetBlendShapeWeight(kneeFoldR,Fold(hipR,kneeR));
                void Step(Transform hip,Transform knee,float elevation,int index,int gather,int stride){
                    Vector3 leg=(knee.position-hip.position).normalized;
                    float forward=Mathf.Clamp01(2*Vector3.Dot(leg,root.forward));
                    body.SetBlendShapeWeight(index,100*elevation*forward*(1-lap));
                    Vector3 local=hipSpace.MultiplyPoint3x4(hips.InverseTransformPoint(knee.position));
                    float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.195f,-local.y));
                    float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.747f,.96f,local.z));
                    body.SetBlendShapeWeight(stride,100*travel*(1-fold)*(1-lap));
                    // Gather the hem only near the top of a kick, clear of the walk cycle.
                    float high=Mathf.InverseLerp(.52f,.95f,elevation);
                    body.SetBlendShapeWeight(gather,100*Mathf.SmoothStep(0,1,high)*forward*(1-lap));
                }
                Step(hipL,kneeL,left,stepL,rainFoldL,strideL);
                Step(hipR,kneeR,right,stepR,rainFoldR,strideR);
            }

            public Outfit(Transform visual,Transform model,Transform rainModel){
                uniform=body=visual.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
                trim=visual.Find("Skin_L").GetComponent<SkinnedMeshRenderer>();
                var forest=model.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>().sharedMesh;
                // Both costumes export the same hands. Use the copy with the original rig.
                var casualTrim=Match(rainModel,trim);
                var rain=Match(rainModel,body);
                var bones=liveBones=body.bones;
                Transform Bone(string name)=>Array.Find(bones,b=>b.name==name);
                footL=Bone("Foot.L");footR=Bone("Foot.R");
                chest=Bone("Chest");hips=Bone("Hips");
                wristL=Bone("Hand.L");wristR=Bone("Hand.R");
                var bind=uniform.sharedMesh.bindposes;
                chestSpace=Matrix4x4.Scale(Vector3.one*100)*bind[Array.IndexOf(bones,chest)].inverse;
                hipSpace=Matrix4x4.Scale(Vector3.one*100)*bind[Array.IndexOf(bones,hips)].inverse;
                var skirtBones=BindPanels(model);
                leftElbow=Bone("Forearm.L");rightElbow=Bone("Forearm.R");
                hipL=Bone("Thigh.L");hipR=Bone("Thigh.R");
                kneeL=Bone("Shin.L");kneeR=Bone("Shin.R");
                strideL=rain.GetBlendShapeIndex("StrideL");
                strideR=rain.GetBlendShapeIndex("StrideR");
                stepL=rain.GetBlendShapeIndex("StepL");
                stepR=rain.GetBlendShapeIndex("StepR");
                rainFoldL=rain.GetBlendShapeIndex("GatherL");
                rainFoldR=rain.GetBlendShapeIndex("GatherR");
                rainLap=rain.GetBlendShapeIndex("Lap");
                kneeFoldL=rain.GetBlendShapeIndex("KneeL");
                kneeFoldR=rain.GetBlendShapeIndex("KneeR");
                if(strideL<0||strideR<0||kneeFoldL<0||kneeFoldR<0||rainLap<0||rainFoldL<0||rainFoldR<0||stepL<0||stepR<0)throw new InvalidOperationException("Missing hem folds");
                root=visual.parent;
                sleeveL=forest.GetBlendShapeIndex("SleeveL");
                sleeveR=forest.GetBlendShapeIndex("SleeveR");
                if(sleeveL<0||sleeveR<0)throw new InvalidOperationException("Missing elbow folds");
                liftL=forest.GetBlendShapeIndex("LiftL");
                liftR=forest.GetBlendShapeIndex("LiftR");
                trailL=forest.GetBlendShapeIndex("TrailL");
                trailR=forest.GetBlendShapeIndex("TrailR");
                flareL=forest.GetBlendShapeIndex("FlareL");
                flareR=forest.GetBlendShapeIndex("FlareR");
                archL=forest.GetBlendShapeIndex("ArchL");
                archR=forest.GetBlendShapeIndex("ArchR");
                if(archL<0||archR<0||liftL<0||liftR<0||trailL<0||trailR<0||flareL<0||flareR<0)throw new InvalidOperationException("Missing cape folds");
                gripCount=trim.sharedMesh.blendShapeCount;
                var normal=body.sharedMaterials;
                var forestMaterials=new Material[]{normal[0],normal[1],
                    Resources.Load<Material>("Forest/Blouse"),Resources.Load<Material>("Forest/Cape"),
                    Resources.Load<Material>("Forest/Skirt"),Resources.Load<Material>("Forest/Boot")};
                var rainMaterials=new Material[]{normal[0],normal[1],
                    Resources.Load<Material>("Rain/Hosiery"),Resources.Load<Material>("Rain/Coat"),
                    Resources.Load<Material>("Rain/Pleats"),Resources.Load<Material>("Rain/Wellie"),
                    Resources.Load<Material>("Rain/CameraBag")};
                if(rain.subMeshCount!=rainMaterials.Length || Array.Exists(rainMaterials,m=>!m))
                    throw new InvalidOperationException("Raincoat material mismatch");
                if(forest.subMeshCount!=forestMaterials.Length || Array.Exists(forestMaterials,m=>!m))
                    throw new InvalidOperationException("Forest clothing material mismatch");

                // Bind each vertex layout only once, before its first render.
                // A second camera can still be using the previous skinning buffer.
                var variants=new GameObject("Outfits");
                variants.SetActive(false);
                variants.transform.SetParent(visual,false);
                SkinnedMeshRenderer Bind(SkinnedMeshRenderer source,string label,Mesh mesh,Transform[] rig,Material[] materials){
                    var skin=UnityEngine.Object.Instantiate(source,variants.transform,false);
                    skin.name=label;
                    skin.enabled=false;
                    skin.sharedMesh=mesh;
                    skin.bones=rig;
                    skin.sharedMaterials=materials;
                    skin.localBounds=source.localBounds;
                    source.GetPropertyBlock(properties);
                    skin.SetPropertyBlock(properties);
                    return skin;
                }
                detective=Bind(body,"Forest",forest,skirtBones,forestMaterials);
                raincoat=Bind(body,"Rain",rain,liveBones,rainMaterials);
                casualHands=Bind(trim,"Casual hands",casualTrim,trim.bones,trim.sharedMaterials);
                variants.SetActive(true);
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

            public SkinnedMeshRenderer ActiveBody=>body;
            public void Toggle(){
                capeReady=false;
                var next=body==uniform?detective:body==detective?raincoat:uniform;
                body.enabled=false;
                body=next;
                trim.enabled=body==uniform;
                casualHands.enabled=body!=uniform;
                body.enabled=true;
                Fit();
            }
        }

        Outfit outfit;
        internal SkinnedMeshRenderer OutfitBody=>outfit?.ActiveBody;
        internal bool InRaincoat=>outfit!=null&&outfit.WearingRaincoat;
        internal float RainPickupBend=>InRaincoat&&tour?tour.PawnCrouch:0;
        internal void FitOutfit()=>outfit?.Fit(Time.deltaTime,RainPickupBend);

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
