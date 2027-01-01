using System;
using UnityEngine;

namespace Ponyeo {
    public partial class HororaPlayer {
        // Keep the live skeleton, animation state, hand controllers, renderer
        // property blocks and the mirror's portrait material slot intact.
        sealed class Outfit {
            SkinnedMeshRenderer body;
            readonly SkinnedMeshRenderer[] choices;
            public int Selected {get;private set;}
            public int Count=>choices.Length;
            readonly SkinnedMeshRenderer uniform,detective,raincoat,trim,casualHands,ghostPunk,track,sunday,autumn;
            readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
            readonly int gripCount;
            readonly Transform leftElbow,rightElbow,root;
            readonly int liftL,liftR,stepL,stepR,strideL,strideR,rainFoldL,rainFoldR,rainLap,kneeFoldL,kneeFoldR;
            readonly Transform hipL,hipR,kneeL,kneeR;
            int trackFoldL,trackFoldR,trackHipL,trackHipR,trackKick,trackSeat;
            TrackPleats pleats;
            int drapeL,drapeR,lapFoldL,lapFoldR,strideFoldL,strideFoldR,braceContour;

            readonly Transform chest,hips,wristL,wristR,headJoint;
            readonly Vector3 headRest;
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
            readonly Vector3 toeL,toeR;
            float flying;
            public float BraceKick {get;set;}
            public bool BraceActive {get;set;}
            public float BraceTime {get;set;}
            // Samples of the track pants at the landing, push and recovery.
            // Reuse the steady hold and the same half-lift on both sides of the kick.
            static readonly (int sample,int shape)[] braceKeys={
                (24,0),(29,1),(32,2),(35,3),(41,4),(113,4),(117,5),(122,6),(127,5),
                (131,7),(135,8),(139,9),(141,10),(143,11),(146,12),(149,13),(152,14),(155,0)
            };
            readonly int[] braceFolds=new int[15];
            int lastFoldA,lastFoldB;

            void FitBraceFolds(){
                if(BraceTime==0 && lastFoldA==0 && lastFoldB==0)return;
                float sample=BraceTime*(160f/7.61f);
                int a=0,b=0;
                float blend=0;
                for(int i=1;i<braceKeys.Length;i++){
                    var from=braceKeys[i-1];
                    var to=braceKeys[i];
                    if(sample<from.sample || sample>=to.sample)continue;
                    a=from.shape;
                    b=to.shape;
                    if(a!=b)blend=Mathf.InverseLerp(from.sample,to.sample,sample);
                    break;
                }
                void Set(int id,float value){
                    if(id!=0 && braceFolds[id]>=0)track.SetBlendShapeWeight(braceFolds[id],100f*value);
                }
                if(lastFoldA!=a && lastFoldA!=b)Set(lastFoldA,0);
                if(lastFoldB!=a && lastFoldB!=b && lastFoldB!=lastFoldA)Set(lastFoldB,0);
                Set(a,1-blend);
                if(a!=b)Set(b,blend);
                lastFoldA=a;
                lastFoldB=b;
            }
            public float TuckSupport {get;set;}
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

            // The two striped sleeves use rings with a common tangent. Twisting
            // the forearm must not reverse the inner stripes at a bent elbow.
            const int Spans=20;
            readonly Transform[] knitL=new Transform[Spans+1],knitR=new Transform[Spans+1];
            Transform plaid,lapL,lapR,cuffL,cuffR;
            const int TrackSpans=16;
            readonly Transform[] trackL=new Transform[TrackSpans+1],trackR=new Transform[TrackSpans+1];
            Quaternion restL,restR;
            Transform seatL,seatR;
            // Only the shorts need half-angle skinning. Keep the coat and cargo
            // seat transforms independent of these upper leg guides.
            struct HipFold {
                public Transform joint;
                public Quaternion thighBind,guideBind;
                public int hem,rise,highStep;
                public void Fit(SkinnedMeshRenderer shorts,Transform pelvis,float lift,float bend){
                    var thigh=joint.parent;
                    var rest=pelvis.rotation*thighBind;
                    joint.SetPositionAndRotation(thigh.position,Quaternion.Slerp(rest,thigh.rotation,.5f)*guideBind);
                    float folded=Mathf.SmoothStep(0,1,Mathf.InverseLerp(30,112,bend));
                    float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.585f,.855f,lift));
                    shorts.SetBlendShapeWeight(hem,100*folded);
                    shorts.SetBlendShapeWeight(rise,100*high);
                    float tucked=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.925f,1.032f,lift));
                    shorts.SetBlendShapeWeight(highStep,100*tucked);
                }
            }
            HipFold shortsL,shortsR;
            // World-space cloth cage. Row 0 is pinned to the skirt clearance
            // guides. The other rows drive the parka without moving the skeleton.
            const int Rows=4, Nodes=Panels*Rows;
            readonly Transform[] outer=new Transform[Nodes];
            readonly Vector3[] cloth=new Vector3[Nodes],speed=new Vector3[Nodes],
                goal=new Vector3[Nodes],lastGoal=new Vector3[Nodes],outward=new Vector3[Panels],
                guide=new Vector3[Nodes],previous=new Vector3[Nodes],inset=new Vector3[Nodes];
            int clothFrame=-1;
            Vector3 coatOrigin;
            float coatFit;
            Transform parkaWaist,parkaBack;

            void Stretch(int a,int b,float strength){
                if(!outer[b])return;
                var v=cloth[b]-cloth[a];
                float length=v.magnitude;
                if(length<.0001f)return;
                float rest=(guide[b]-guide[a]).magnitude;
                var move=v*(strength*(length-rest)/length);
                if(b<Panels)cloth[a]+=move;
                else {cloth[a]+=.5f*move;cloth[b]-=.5f*move;}
            }

            // Fit the side seams independently of the centre back. The skirt
            // is widest between rows 1 and 2; only the hem falls past it.
            static Vector3 CoatInset(int row,Vector3 dir,float fit){
                float back=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.54f,dir.y));
                float front=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.88f,-dir.y));
                float side=row==0?.055f:row==1?.079f:row==2?.098f:.135f;
                float depth=row==0?.058f:row==1?.064f:row==2?.085f:.114f;
                // The two raised back folds sit proud of the centre seam.
                // Take in the folds above the hem, leaving the edge free.
                float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,.86f,dir.y))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.25f,Mathf.Abs(dir.x)));
                float spine=row==0?.029f:row==1?.012f:row==2?.010f:.075f;
                depth=Mathf.Lerp(depth,spine,back)+fold*(row==0?.012f:row==1?.029f:row==2?.038f:.024f);
                if(row==1||row==2)side=Mathf.Lerp(side,row==1?.036f:.051f,back);
                // Bring the open edges towards one another without pulling
                // the snaps through the front of the pleats.
                depth=Mathf.Lerp(depth,row==3?.105f:.029f,front);
                float rear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,.97f,dir.y));
                float room=row==0?0:row==1?Mathf.Lerp(.008f,-.009f,rear):
                    row==2?Mathf.Lerp(.021f,-.012f,rear):.063f-.021f*rear;
                return Vector3.Lerp(dir*room,new Vector3(dir.x*side,dir.y*depth,0),fit);
            }

            // The skirt and legs form a moving inner surface. Limit inward
            // travel separately so the outside of a fold can still swing.
            Vector3 LimitCoat(int j,Vector3 delta,float free){
                int row=j/Panels;
                var normal=outward[j%Panels];
                float radius=(row==3?.125f:row==2?.053f:.018f)*free;
                float inside=(row==3?.020f:row==2?.005f:.002f)*free;
                delta=Vector3.ClampMagnitude(delta,radius);
                return delta+normal*Mathf.Max(0,-inside-Vector3.Dot(normal,delta));
            }

            void DrapeCoat(float dt,float sit,float low,float fit){
                float clearance=1-Mathf.Max(sit,low);
                float free=Mathf.Lerp(.33f,1,clearance);
                bool reset=clothFrame<0||Time.frameCount>clothFrame+1||dt>.12f||
                    (root.position-coatOrigin).sqrMagnitude>.45f;
                bool step=clothFrame!=Time.frameCount&&dt>0;
                // Let a raised knee make room immediately. The fabric settles
                // back gradually instead of contracting on every footfall.
                if(reset)coatFit=fit;
                else if(step)coatFit=Mathf.Min(fit,Mathf.MoveTowards(coatFit,1,dt*2.5f));
                fit=Mathf.Min(coatFit,fit);
                var space=hipSpace.inverse;
                // During a sidestep the legs turn farther than the chest. Share
                // that twist across the back without rotating the checks or legs.
                float turning=0,correction=0;
                if(parkaWaist&&parkaBack){
                    var up=root.up;
                    Vector3 Forward(Transform bone,Matrix4x4 inverseBind){
                        var axis=bone.TransformVector(inverseBind.MultiplyVector(Vector3.down));
                        return Vector3.ProjectOnPlane(axis,up);
                    }
                    float twist=Vector3.SignedAngle(Forward(hips,space),Forward(chest,chestSpace.inverse),up);
                    turning=Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,34,Mathf.Abs(twist)))*clearance;
                    correction=Mathf.Clamp(twist*.75f,-40,40)*turning;
                    parkaWaist.rotation=Quaternion.AngleAxis(correction,up)*hips.rotation;
                    parkaBack.rotation=Quaternion.AngleAxis(correction*.46f,up)*parkaBack.parent.rotation;
                    // Reduce the extra lag at the hem while reversing direction.
                    free*=1-.45f*turning;
                }
                for(int i=0;i<Panels;i++){
                    var pin=outer[i];
                    if(!pin)continue;
                    // Keep the open placket in front of the raised thigh on
                    // lateral strides. Taper the extra turn to zero at the sides.
                    var dir=radial[i];
                    float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.9f,-dir.y));
                    var follow=Quaternion.AngleAxis(correction*(1+.30f*edge),root.up);
                    pin.SetPositionAndRotation(hips.position+follow*(pin.position-hips.position),follow*pin.rotation);
                    var turn=pin.localRotation*Quaternion.Inverse(panelRest[i]);
                    Vector3 Axis(Vector3 v)=>hips.TransformVector(turn*space.MultiplyVector(v));
                    // The checked pleats hang inside the coat. Fold them in
                    // from the waistband without changing their attachment.
                    float side=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.60f,Mathf.Abs(dir.x)));
                    float fold=side*Mathf.Lerp(1,10,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,-.08f,dir.y)));
                    fold+=3.5f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,.99f,dir.y));
                    panels[i].localRotation=Quaternion.AngleAxis(-fold*fit-9*turning,axes[i])*panels[i].localRotation;
                    var normal=Axis(dir).normalized;
                    outward[i]=normal;
                    var vertical=Axis(Vector3.back).normalized;
                    float depth=pin.localScale.y/scales[i].y;
                    for(int r=0;r<Rows;r++){
                        int j=i+r*Panels;
                        if(!outer[j])continue;
                        float width=.124f+.012f*r;
                        var baseline=pin.position+vertical*((.128f+.111f*r)*depth)+normal*width;
                        // The skirt still follows the stride. Allow more room
                        // at the two rows it sweeps past during a turn.
                        float room=turning*(r==0?.008f:r==3?.020f:.033f);
                        inset[j]=Axis(CoatInset(r,dir,fit))*clearance-normal*room;
                        goal[j]=baseline-inset[j];
                        if(reset){lastGoal[j]=cloth[j]=goal[j];speed[j]=Vector3.zero;}
                    }
                }
                if(step&&!reset){
                    int count=Mathf.CeilToInt(dt*120);
                    float h=dt/count;
                    float drag=Mathf.Exp(-6.5f*h);
                    float transfer=1-Mathf.Exp(-14*h);
                    for(int k=1;k<=count;k++){
                        float u=(float)k/count;
                        for(int j=0;j<Nodes;j++){
                            if(!outer[j])continue;
                            guide[j]=Vector3.Lerp(lastGoal[j],goal[j],u);
                            if(j<Panels){cloth[j]=guide[j];continue;}
                            previous[j]=cloth[j];
                            float loose=(j/Panels)/3f;
                            var bend=(guide[j]-cloth[j])*Mathf.Lerp(260,80,loose);
                            speed[j]=speed[j]*drag+(bend+Physics.gravity)*h;
                            cloth[j]+=speed[j]*h;
                        }
                        // Keep the placket open. Alternate propagation along
                        // the hem so one side does not lead the other.
                        for(int pass=0;pass<2;pass++){
                            for(int index=Panels;index<Nodes;index++){
                                int j=pass==0?index:Nodes-1-(index-Panels);
                                if(!outer[j])continue;
                                Stretch(j,j-Panels,.72f);
                                if(j%Panels!=0)Stretch(j,j-1,.41f);
                                // Bias tension keeps adjacent folds from shearing apart.
                                if(pass==0&&j%Panels!=0)Stretch(j,j-Panels-1,.13f);
                                if(pass==1&&j%Panels!=Panels-1)Stretch(j,j-Panels+1,.13f);
                                cloth[j]=guide[j]+LimitCoat(j,cloth[j]-guide[j],free);
                            }
                        }
                        // A moving knee can push a panel several centimetres
                        // in one step. Only transfer part of that impulse.
                        for(int j=Panels;j<Nodes;j++){
                            if(!outer[j])continue;
                            var velocity=(cloth[j]-previous[j])/h;
                            speed[j]=Vector3.ClampMagnitude(Vector3.Lerp(speed[j],velocity,transfer),6);
                        }
                    }
                }
                // Apply the pinned row last. All lower bones use the original
                // pin as their common origin, including on repeated IK passes.
                for(int j=Nodes-1;j>=0;j--){
                    var link=outer[j];
                    if(!link)continue;
                    if(j<Panels){link.position-=inset[j];continue;}
                    var pin=outer[j%Panels];
                    var delta=LimitCoat(j,cloth[j]-goal[j],free);
                    link.SetPositionAndRotation(pin.position+delta-inset[j],pin.rotation);
                    link.localScale=pin.localScale;
                }
                if(step){
                    Array.Copy(goal,lastGoal,Nodes);
                    coatOrigin=root.position;clothFrame=Time.frameCount;
                }
            }


            Transform TrackBone(Transform source){
                var name=source.name;
                if(name=="ParkaBack"||name=="ParkaWaist"){
                    var joint=new GameObject(name).transform;
                    if(name=="ParkaBack"){
                        joint.SetParent(Array.Find(liveBones,b=>b.name=="Spine"),false);
                        parkaBack=joint;
                    }else{
                        joint.SetParent(hips,false);
                        parkaWaist=joint;
                    }
                    return joint;
                }
                if(name.StartsWith("Coat_",StringComparison.Ordinal)){
                    int index=int.Parse(name.Substring(5));
                    if(index>=Panels&&!outer[index%Panels]){
                        var pin=new GameObject("Parka pin").transform;
                        pin.SetParent(hips,false);
                        outer[index%Panels]=pin;
                    }
                    var hem=outer[index]?outer[index]:new GameObject(name).transform;
                    hem.SetParent(hips,false);
                    outer[index]=hem;
                    return hem;
                }
                if(name=="Yoke.L"||name=="Yoke.R"){
                    bool isLeft=name=="Yoke.L";
                    var link=new GameObject(name).transform;
                    link.SetParent(isLeft?hipL:hipR,false);
                    var fold=new HipFold{joint=link,guideBind=source.localRotation};
                    if(isLeft)shortsL=fold;else shortsR=fold;
                    return link;
                }
                if(name=="Seat.L"||name=="Seat.R"){
                    var seat=name=="Seat.L"?seatL:seatR;
                    if(seat)return seat;
                    var link=new GameObject(name).transform;
                    link.SetParent(name=="Seat.L"?hipL:hipR,false);
                    link.SetLocalPositionAndRotation(source.localPosition,source.localRotation);
                    if(name=="Seat.L")seatL=link;else seatR=link;
                    return link;
                }
                if(!name.StartsWith("Bend",StringComparison.Ordinal))
                    return Array.Find(liveBones,b=>b.name==name);
                bool left=name.EndsWith(".L",StringComparison.Ordinal);
                int i=int.Parse(name.Substring(4,2));
                var existing=(left?trackL:trackR)[i];
                if(existing)return existing;
                var ring=new GameObject(name).transform;
                ring.SetParent(left?leftElbow.parent:rightElbow.parent,false);
                (left?trackL:trackR)[i]=ring;
                if(i==0){
                    var rest=source.parent.localRotation*source.localRotation;
                    if(left)restL=rest;else restR=rest;
                }
                return ring;
            }

            // Both tops have a double layer at the underarm. Drive only the
            // fabric from the final chest-relative arm direction, after IK.
            readonly struct Underarm {
                readonly int left,right,tuckLeft,tuckRight,cuffLeft,cuffRight;
                public Underarm(Mesh mesh,bool shortSleeves){
                    left=mesh.GetBlendShapeIndex("GussetL");
                    right=mesh.GetBlendShapeIndex("GussetR");
                    tuckLeft=mesh.GetBlendShapeIndex("TuckL");
                    tuckRight=mesh.GetBlendShapeIndex("TuckR");
                    cuffLeft=shortSleeves?mesh.GetBlendShapeIndex("RelaxCuffL"):-1;
                    cuffRight=shortSleeves?mesh.GetBlendShapeIndex("RelaxCuffR"):-1;
                    if(left<0||right<0||tuckLeft<0||tuckRight<0||(shortSleeves&&(cuffLeft<0||cuffRight<0)))
                        throw new InvalidOperationException(mesh.name+" missing underarm shapes");
                }

                public void Apply(SkinnedMeshRenderer skin,Vector3 arm,Transform elbow,Transform wrist,bool isLeft){
                    // Fade out when the upper arm opens away from the body.
                    float side=Mathf.Abs(arm.x);
                    float down=100*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,.56f,side));
                    float close=Mathf.InverseLerp(.50f,.284f,side);
                    skin.SetBlendShapeWeight(isLeft?left:right,down*(1-close));
                    skin.SetBlendShapeWeight(isLeft?tuckLeft:tuckRight,down*close);
                    if(cuffLeft>=0){
                        float angle=Vector3.Angle(elbow.position-elbow.parent.position,wrist.position-elbow.position);
                        float relax=Mathf.SmoothStep(1,0,Mathf.InverseLerp(45,62,angle));
                        skin.SetBlendShapeWeight(isLeft?cuffLeft:cuffRight,down*relax);
                    }
                }
            }
            Underarm trackUnderarm,sundayUnderarm;
            CombatSleeves trackCombat,sundayCombat;
            Vector3 ChestArm(Transform elbow){
                var axis=chest.InverseTransformVector(elbow.position-elbow.parent.position);
                return chestSpace.MultiplyVector(axis).normalized;
            }

            // Same quadratic elbow path as the garment rig. Use the chest-relative
            // T bind so rotating the hand never winds the sleeve around the arm.
            static void TrackSleeve(Transform[] rings,Transform elbow,Transform hand,Quaternion rest){
                var upper=elbow.parent;
                var center=elbow.position;
                var a=(center-upper.position).normalized;
                var b=(hand.position-center).normalized;
                var basis=upper.parent.rotation*rest;
                var start=Quaternion.FromToRotation(basis*Vector3.up,a)*basis;
                var arc=Quaternion.FromToRotation(a,b);
                const float span=.137f;
                float bend=Vector3.Angle(a,b);
                float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(108,147,bend));
                float tuck=Mathf.SmoothStep(0,1,Mathf.InverseLerp(113,139,bend));
                for(int i=0;i<=TrackSpans;i++){
                    float u=(float)i/TrackSpans,t=1-u;
                    var point=center+span*(b*(u*u)-a*(t*t));
                    // Compress the fabric around the crease. Keep the cuff and
                    // the shoulder seam at full size even for a folded arm.
                    float core=Mathf.SmoothStep(0,1,Mathf.Min(t,u)/.19f);
                    float width=1-.45f*fold*core-.33f*tuck*(1-core)*(u<.5f?1:0);
                    rings[i].localScale=new Vector3(width,1,width);
                    rings[i].SetPositionAndRotation(point,Quaternion.Slerp(Quaternion.identity,arc,u)*start);
                }
            }

            Quaternion plaidRest;
            Vector3 plaidOrigin;
            Transform PunkBone(Transform source,Transform[] shared){
                string name=source.name;
                Transform link=Array.Find(shared,t=>t.name==name);
                if(link)return link;
                if(name!="Plaid" && !name.StartsWith("Lap.",StringComparison.Ordinal)
                   && !name.StartsWith("Cuff.",StringComparison.Ordinal)
                   && !name.StartsWith("Knit",StringComparison.Ordinal))return null;
                link=new GameObject(name).transform;
                link.SetParent(Array.Find(liveBones,t=>t.name==source.parent.name),false);
                link.SetLocalPositionAndRotation(source.localPosition,source.localRotation);
                if(name=="Plaid"){
                    plaid=link;plaidRest=link.localRotation;plaidOrigin=link.localPosition;
                }else if(name=="Lap.L")lapL=link;
                else if(name=="Lap.R")lapR=link;
                else if(name=="Cuff.L")cuffL=link;
                else if(name=="Cuff.R")cuffR=link;
                else{
                    int i=int.Parse(name.Substring(6));
                    (name[4]=='L'?knitL:knitR)[i]=link;
                }
                return link;
            }
            static void Sleeve(Transform[] rings,Transform elbow,Transform wrist,Transform cuff){
                var center=elbow.position;
                var a=(center-elbow.parent.position).normalized;
                var b=(wrist.position-center).normalized;
                var axis=Vector3.Cross(a,b);
                float angle=Mathf.Atan2(axis.magnitude,Vector3.Dot(a,b));
                float bunch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.52f,2.13f,angle));
                cuff.position=elbow.parent.position-a*(.052f*bunch);
                const float span=.115f;
                // The striped knit is 41 mm in radius. Keep enough
                // inside radius to separate the bands at a flashlight bend.
                float arc=Mathf.Clamp(.070f*Mathf.Tan(.5f*angle),.068f,span);
                var from=center-a*arc;
                var start=Quaternion.LookRotation(Vector3.Cross(elbow.parent.right,a),a);
                float radius=arc/Mathf.Tan(.5f*Mathf.Max(.001f,angle));
                var normal=Vector3.Cross(axis.normalized,a);
                float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(122,148,angle*Mathf.Rad2Deg));
                for(int i=0;i<=Spans;i++){
                    float d=span*(2f*i/Spans-1);
                    float u=Mathf.InverseLerp(-arc,arc,d);
                    float theta=angle*u;
                    Vector3 at=d<=-arc?center+d*a:d>=arc?center+d*b:angle<.001f?Vector3.Lerp(from,center+b*arc,u):
                        from+radius*(Mathf.Sin(theta)*a+(1-Mathf.Cos(theta))*normal);
                    // Shorten only the concealed end on open elbows.
                    if(i<4)at+=a*((.018f*(1-bunch)-.012f*fold)*(1-i*.25f));
                    float width=1-.36f*fold*Mathf.SmoothStep(0,1,(Spans-i)/5f);
                    if(i<4)width*=Mathf.SmoothStep(.34f,1,i*.25f);
                    rings[i].localScale=new Vector3(width,1,width);
                    var spin=Quaternion.AngleAxis(theta*Mathf.Rad2Deg,axis);
                    rings[i].SetPositionAndRotation(at,spin*start);
                }
            }

            // Swivel the bent knees about the hip-to-ankle axes as the
            // baggy trouser legs pass each other. Leave the footprints intact.
            public void RunningStride(float weight){
                var across=(hipR.position-hipL.position).normalized;
                float width=Vector3.Dot(kneeR.position-kneeL.position,across);
                float gap=Mathf.Clamp((.212f-width)*.5f,0,.032f)*weight;
                if(gap<=0)return;
                void Open(Transform hip,Transform knee,Transform foot,float side){
                    var axis=(foot.position-hip.position).normalized;
                    var bend=Vector3.ProjectOnPlane(knee.position-hip.position,axis);
                    float radius=bend.magnitude;
                    if(radius<.001f)return;
                    var aim=bend+across*(side*gap);
                    var swivel=Quaternion.FromToRotation(bend,Vector3.ProjectOnPlane(aim,axis));
                    var boot=foot.rotation;
                    hip.rotation=Quaternion.RotateTowards(Quaternion.identity,swivel,10*weight)*hip.rotation;
                    foot.rotation=boot;
                }
                Open(hipL,kneeL,footL,-1);
                Open(hipR,kneeR,footR,1);
            }

            // Called after the clip is sampled, before the ultimate turns the entire rig.
            // The knee tracks forward in the same plane as the hip and ankle.
            public void FlyingKick(float phase,float weight){
                float Ramp(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,phase));
                float Pitch(Vector3 v){
                    v=root.InverseTransformDirection(v);
                    return Mathf.Atan2(v.y,v.z)*Mathf.Rad2Deg;
                }
                var leg=new HororaTumble.Limb(hipR,kneeR,footR);
                var boot=leg.FootPosition(root);
                var toe=footR.TransformVector(toeR);
                float air=Ramp(.13f,.32f)*(1-Ramp(.70f,.85f));
                // Account for the length of the sole as the toe rolls off the floor.
                float sole=.09f+.17f*Mathf.Max(0,-Vector3.Dot(toe.normalized,root.up));
                if(boot.y<sole){
                    boot.y=sole;
                    leg.Reach(root,boot,new Vector3(.04f,0,1),weight,true);
                }
                if(air<=0)return;
                flying=air*weight;
                // Open the knee sooner, leaving the original contact at .49 intact.
                float open=Ramp(.24f,.39f)*(1-Ramp(.39f,.475f))+Ramp(.535f,.61f)*(1-Ramp(.61f,.74f));
                boot+=new Vector3(0,-.038f,.103f)*open;
                var axis=boot-root.InverseTransformPoint(hipR.position);
                var pole=Vector3.Cross(axis,Vector3.right).normalized+Vector3.right*.045f;
                leg.Reach(root,boot,pole,flying,true);

                // Lead with the heel. Point the trailing toe only while it is clear of the ground.
                float heel=Mathf.Clamp(Pitch(footR.position-kneeR.position)+74,-32,65);
                footR.rotation=Quaternion.AngleAxis((Pitch(toe)-heel)*flying,root.right)*footR.rotation;
                float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.31f,root.InverseTransformPoint(footL.position).y));
                float toeDown=60;
                if(body==track){
                    // Keep the trailing ankle relaxed relative to the shin while airborne.
                    float shin=Pitch(footL.position-kneeL.position);
                    toeDown=Mathf.Clamp(-shin-99,28,51);
                }
                float trail=Pitch(footL.TransformVector(toeL))+toeDown;
                footL.rotation=Quaternion.AngleAxis(trail*lift*flying,root.right)*footL.rotation;
            }

            // Fold the upper jogger leg and cargo pouch below the belt on high steps.
            void FitCargo(Transform knee,Transform support){
                var local=hipSpace.MultiplyPoint3x4(hips.InverseTransformPoint(knee.position));
                float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.667f,.914f,local.z));
                var ankle=knee==kneeL?footL:footR;
                float bend=Vector3.Angle(knee.position-knee.parent.position,ankle.position-knee.position);
                var shift=new Vector3(0,-.017f,-.071f)*rise;
                if(body==track){
                    // Shape each knee at its hinge, independently of hip height.
                    float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(32,106,bend));
                    int shape=knee==kneeL?trackFoldL:trackFoldR;
                    if(shape>=0)body.SetBlendShapeWeight(shape,90*fold);
                    shift.z-=.012f*fold;
                    // Restore the cloth lost between the waist and the rotating thigh.
                    // Fade out before the leg presses against the jacket in a deep tuck.
                    float gather=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.555f,.70f,local.z))
                                *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.835f,1.01f,local.z)));
                    float clear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.875f,1.015f,local.z));
                    int hipShape=knee==kneeL?trackHipL:trackHipR;
                    float extend=knee==kneeR?rise*flying:0;
                    // Support the thigh through the recoil without lifting it into a crouched sleeve.
                    float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.741f,.89f,local.z));
                    float lift=Mathf.Lerp(.045f*(1-clear),.045f+high*(.061f-.037f*clear),TuckSupport);
                    shift.z+=lift*rise*(1-extend);
                    float slide=-.056f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.085f,1.19f,local.z));
                    shift.y+=Mathf.Lerp(slide,.015f*clear*rise*(1-extend),TuckSupport);
                    // The posterior seam follows the hip. Ease it off as the seat meets the floor.
                    float seatHeight=root.InverseTransformPoint(knee.parent.position).y;
                    float room=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.105f,.24f,seatHeight));
                    float load=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.63f,.95f,local.z))*(1-extend);
                    float drape=load*Mathf.Lerp(.18f,1.12f,TuckSupport)*Mathf.Lerp(.16f,1,room);
                    // The raised pocket needs clearance at the very top of a tuck.
                    float ease=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.915f,1.005f,local.z));
                    float lap=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.875f,local.z))
                             *Mathf.Lerp(.61f,1,TuckSupport)*(1-extend)*(1-ease);
                    // As the legs open on landing, fill the fold next to the belt.
                    lap+=.46f*TuckSupport*(1-room)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,.76f,local.z))*rise;
                    // Support the thigh along its axis as the knee rises. A tucked knee
                    // needs clearance under the jacket unless it opens to the side.
                    float gap=Vector3.Distance(root.InverseTransformPoint(chest.position),root.InverseTransformPoint(knee.position));
                    float spread=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.31f,Mathf.Abs(local.x)));
                    float clearance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.345f,.38f,gap));
                    float hinge=Mathf.Lerp(clearance,1,spread)*(1-TuckSupport)*(1-extend)*high;
                    shift.z+=hinge*(.045f+.028f*clear+.013f*spread);
                    shift.y+=hinge*(.025f-.014f*spread);
                    lap+=hinge*(.44f+.29f*clear-.33f*ease);
                    drape+=hinge*.76f*room;
                    // Carry the cloth forward from the waistband when the thigh swings forward.
                    // Crossfade into the seated folds before the leg reaches the torso.
                    float stride=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.095f,.255f,-local.y))
                                *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,.81f,local.z)));
                    int crease=knee==kneeL?strideFoldL:strideFoldR;
                    if(crease>=0)body.SetBlendShapeWeight(crease,100*stride);
                    // One bilateral fold at the peak of the push. Clear it on the next pose.
                    if(knee==kneeR&&braceContour>=0)body.SetBlendShapeWeight(braceContour,100*BraceKick);
                    if(BraceKick>0){
                        // Tuck the supporting leg under the raised leg through the push.
                        bool raised=knee==kneeR;
                        shift.z+=BraceKick*(raised?.014f:.045f);
                        shift.y+=BraceKick*(raised?.006f:-.007f);
                        drape*=1-.53f*BraceKick;
                    }
                    int back=knee==kneeL?drapeL:drapeR,front=knee==kneeL?lapFoldL:lapFoldR;
                    if(back>=0)body.SetBlendShapeWeight(back,100*drape);
                    if(front>=0)body.SetBlendShapeWeight(front,100*lap);
                    if(hipShape>=0)body.SetBlendShapeWeight(hipShape,100*gather*(1-extend)*(1+.26f*rise));
                    if(knee==kneeR){
                        shift+=new Vector3(0,.040f,.079f)*extend;
                        if(trackSeat>=0)body.SetBlendShapeWeight(trackSeat,100*extend);
                        if(trackKick>=0)body.SetBlendShapeWeight(trackKick,100*extend*(1-.65f*clear));
                    }
                }else if(body==sunday){
                    var fold=knee==kneeL?shortsL:shortsR;
                    fold.Fit(body,hips,local.z,bend);
                    return;
                }
                var offset=hipSpace.inverse.MultiplyVector(shift);
                support.position=knee.parent.position+hips.TransformVector(offset);
            }

            // Move the elbow outside the chest before the attack samples the grip.
            // The hand can still cross the body once the forearm is in front.
            public void ClearSwing(bool crowbar=false){
                var bind=chestSpace*chest.worldToLocalMatrix;
                var upper=rightElbow.parent;
                var joint=bind.MultiplyPoint3x4(rightElbow.position);
                float room=Mathf.SmoothStep(TrackSleeves?.248f:.220f,TrackSleeves?.197f:.172f,Mathf.InverseLerp(.10f,.23f,-joint.y));
                // At shoulder height the swing already clears the torso.
                room*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.15f,1.24f,joint.z));
                if(crowbar&&TrackSuit){
                    // Let the forearm cross the chest without pulling the upper
                    // sleeve through the shoulder during the return swing.
                    float corner=Mathf.Max(0,.125f-joint.x);
                    room=Mathf.Max(room,joint.x+corner*corner/(corner+.025f));
                }
                if(joint.x>=room)return;
                var target=wristR.position;
                var forearmRotation=rightElbow.rotation;
                var grip=wristR.rotation;
                var direction=rightElbow.position-upper.position;
                var lateral=bind.inverse.MultiplyVector(Vector3.right).normalized;
                float side=room-bind.MultiplyPoint3x4(upper.position).x;
                var along=Vector3.ProjectOnPlane(direction,lateral).normalized;
                var goal=along*Mathf.Sqrt(Mathf.Max(0,direction.sqrMagnitude-side*side))+lateral*side;
                upper.rotation=Quaternion.FromToRotation(direction,goal)*upper.rotation;
                rightElbow.rotation=forearmRotation;
                float cross=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.23f,-joint.y));
                target=Vector3.Lerp(wristR.position,target,cross);
                var forearm=wristR.position-rightElbow.position;
                rightElbow.rotation=Quaternion.FromToRotation(forearm,target-rightElbow.position)*rightElbow.rotation;
                wristR.rotation=grip;
            }

            // The elbow can swivel about the shoulder-to-wrist line without
            // moving a hand off the keyboard, a prop or a combat target.
            Vector3 shoulderL,shoulderR;
            bool shouldersAdjusted;

            // Remove last frame's jacket offset before animation, IK or an outfit swap.
            public void RestoreShoulders(){
                if(!shouldersAdjusted)return;
                leftElbow.parent.localPosition=shoulderL;
                rightElbow.parent.localPosition=shoulderR;
                shouldersAdjusted=false;
            }

            void RestArms(float weight){
                if(body==track){
                    var left=leftElbow.parent;
                    var right=rightElbow.parent;
                    shoulderL=left.localPosition;
                    shoulderR=right.localPosition;
                    shouldersAdjusted=true;
                    left.position+=root.TransformDirection(.014f,-.011f,0)*weight;
                    right.position+=root.TransformDirection(-.014f,-.011f,0)*weight;
                }
                // Leave room for the gathered sleeve, then hang the wrist under
                // the elbow. Preserve the sampled roll and breathing motion.
                float spread=body==track?.64f:.615f;
                void Rest(Transform elbow,Transform wrist,float side){
                    var shoulder=elbow.parent;
                    var upper=elbow.position-shoulder.position;
                    var lower=wrist.position-elbow.position;
                    var a=root.TransformDirection(side*spread,-1,-.145f);
                    var b=root.TransformDirection(-side*.068f,-1,.32f);
                    var fore=elbow.rotation;
                    shoulder.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(upper,a),weight)*shoulder.rotation;
                    elbow.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(lower,b),weight)*fore;
                }
                Rest(leftElbow,wristL,-1);
                Rest(rightElbow,wristR,1);
                // The free left grip already faces the thigh. Turn the right palm inward too.
                wristR.rotation=Quaternion.AngleAxis(26*weight,rightElbow.position-wristR.position)*wristR.rotation;
            }

            void ClearElbow(Transform elbow,Transform wrist,float side,bool loose){
                var shoulder=elbow.parent;
                var bind=chestSpace*chest.worldToLocalMatrix;
                var local=bind.MultiplyPoint3x4(elbow.position);
                float room=TrackSleeves?.248f:.222f;
                float falloff=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.084f,.224f,Mathf.Abs(local.y)));
                float gap=(room-side*local.x)*falloff;
                gap*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.18f,1.26f,local.z));
                if(gap<.0001f)return;
                var outside=bind.inverse.MultiplyVector(Vector3.right*side).normalized;
                var aim=wrist.position-shoulder.position;
                var reach=elbow.position-shoulder.position;
                var grip=wrist.rotation;
                if(loose){
                    var forearm=elbow.rotation;
                    var turn=Quaternion.FromToRotation(reach,reach+outside*Mathf.Min(.06f,gap*1.12f));
                    shoulder.rotation=turn*shoulder.rotation;
                    elbow.rotation=forearm;
                }else{
                    var pole=Vector3.ProjectOnPlane(reach,aim);
                    var target=Vector3.ProjectOnPlane(outside,aim);
                    if(pole.sqrMagnitude<.000025f||target.sqrMagnitude<.01f)return;
                    float radius=pole.magnitude*target.magnitude;
                    float before=Vector3.Dot(pole,target)/radius;
                    float after=Mathf.Min(1,before+gap/radius);
                    float swivel=Mathf.Acos(Mathf.Clamp(before,-1,1))-Mathf.Acos(Mathf.Clamp(after,-1,1));
                    float sideOfPlane=Vector3.Dot(aim.normalized,Vector3.Cross(pole,target))/radius;
                    float turn=Mathf.Min(32,swivel*Mathf.Rad2Deg)*Mathf.Clamp(5*sideOfPlane,-1,1);
                    shoulder.rotation=Quaternion.AngleAxis(turn,aim)*shoulder.rotation;
                }
                wrist.rotation=grip;
            }

            void FitPunk(bool freeArm,float pickup){
                // The legacy clips key Head position. Reapply the shorter neck
                // after sampling, always from rest so the offset cannot accumulate.
                headJoint.localPosition=headRest*.8f;
                var local=hipSpace*hips.worldToLocalMatrix;
                var world=local.inverse;
                Vector3 At(Transform bone)=>local.MultiplyPoint3x4(bone.position);
                float Ease(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
                float hipHeight=root.InverseTransformPoint(hips.position).y;
                // A kick raises just one side of the hem, unlike sitting down.
                float Kick(Vector3 knee)=>Mathf.Max(Ease(.70f,.80f,hipHeight)*Ease(.805f,1.025f,knee.z),Ease(.88f,1.03f,knee.z));
                // A bent thigh flattens the fabric under the waistband.
                void Seat(Transform knee,Transform lap){
                    float amount=Ease(.742f,.924f,At(knee).z);
                    lap.position=knee.parent.position+world.MultiplyVector(Vector3.back*(.068f*amount+.020f*Kick(At(knee))));
                }
                Seat(kneeL,lapL);Seat(kneeR,lapR);
                var right=At(kneeR);
                float step=Ease(.067f,.30f,-right.y);
                float sit=Ease(.608f,.823f,Mathf.Max(right.z,At(kneeL).z));
                float side=Ease(.12f,.20f,right.x)*(1-sit);
                // Keep the pinned side cloth on a single hinge so the checks
                // cannot stretch between pleats as the legs move apart.
                var space=hipSpace.inverse;
                var turn=Quaternion.AngleAxis(52*sit+15*side,Vector3.forward);
                var spread=Quaternion.AngleAxis(-12*sit-19*side-4*step,Vector3.up);
                var swing=Quaternion.AngleAxis(-36*step*(1-sit)-10*sit,Vector3.right);
                var pivot=new Vector3(0,-.08f,.962f);
                var at=turn*hipSpace.MultiplyPoint3x4(plaidOrigin);
                at=pivot+spread*(swing*(at-pivot))+new Vector3(.015f*sit,0,0);
                var rotation=spread*swing*turn;
                float low=Ease(.53f,.24f,hipHeight);
                if(low>0){
                    float high=Ease(.10f,.235f,root.InverseTransformPoint(kneeR.position).y-hipHeight);
                    var roll=pickup>0
                        ?Quaternion.AngleAxis(56,Vector3.right)*Quaternion.AngleAxis(-58,Vector3.up)
                        :Quaternion.AngleAxis(-67-20*high,Vector3.right)*Quaternion.AngleAxis(-13-17*high,Vector3.up);
                    var targetPivot=new Vector3(.028f,-.085f,.946f);
                    var upright=root.worldToLocalMatrix*world;
                    var target=Quaternion.Inverse(upright.rotation)*Quaternion.Euler(-90,0,0)*roll;
                    rotation=Quaternion.Slerp(rotation,target,low);
                    at=Vector3.Lerp(at,targetPivot+target*(hipSpace.MultiplyPoint3x4(plaidOrigin)-pivot),low);
                }
                plaid.localPosition=space.MultiplyPoint3x4(at);
                var basis=space.rotation;
                plaid.localRotation=basis*rotation*Quaternion.Inverse(basis)*plaidRest;
                var hand=At(wristR);
                // In the phone sequence the hand hangs beside the skirt
                // between taps. Release it as it lifts toward the screen.
                float relaxed=Ease(.987f,.874f,hand.z)*Ease(.27f,.136f,Mathf.Abs(hand.y));
                if(freeArm||relaxed>0){
                    // Keep the free hand beside the check panel during locomotion.
                    var arm=rightElbow.parent;
                    var shoulder=At(arm);
                    var delta=hand-shoulder;
                    float reach=Ease(1.12f,.94f,hand.z)*Ease(-.455f,-.30f,hand.y);
                    float width=.294f+.026f*step+.060f*sit;
                    float offset=Mathf.Max(0,width-hand.x)*reach*(freeArm?1:relaxed);
                    if(offset>0){
                        var goal=delta;
                        goal.x=Mathf.Min(delta.x+offset,delta.magnitude*.78f);
                        var yz=new Vector2(delta.y,delta.z).magnitude;
                        float ratio=Mathf.Sqrt(Mathf.Max(0,delta.sqrMagnitude-goal.x*goal.x))/Mathf.Max(.0001f,yz);
                        goal.y*=ratio;goal.z*=ratio;
                        var adjust=Quaternion.FromToRotation(world.MultiplyVector(delta),world.MultiplyVector(goal));
                        arm.rotation=adjust*arm.rotation;
                    }
                }
                ClearElbow(leftElbow,wristL,-1,false);
                ClearElbow(rightElbow,wristR,1,false);
                Sleeve(knitL,leftElbow,wristL,cuffL);
                Sleeve(knitR,rightElbow,wristR,cuffR);
                FitSkirt(sit,low,Ease(.24f,.17f,hipHeight),Kick(At(kneeL)),Kick(right),pickup);
            }

            void FitAutumn(float pickup,float dt){
                float height=root.InverseTransformPoint(hips.position).y;
                float Knee(Transform knee)=>hipSpace.MultiplyPoint3x4(hips.InverseTransformPoint(knee.position)).z;
                float Ease(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
                float Kick(float z)=>Mathf.Max(Ease(.70f,.80f,height)*Ease(.805f,1.025f,z),Ease(.88f,1.03f,z));
                float a=Knee(kneeL),b=Knee(kneeR);
                var space=hipSpace.inverse;
                float sit=Ease(.608f,.823f,Mathf.Max(a,b)), low=Ease(.55f,.27f,height);
                void Leg(Transform knee,Transform guide,float z){
                    float drop=.074f*Ease(.728f,.907f,z)+.026f*Kick(z);
                    guide.position=knee.parent.position+hips.TransformVector(space.MultiplyVector(Vector3.back*drop));
                }
                Leg(kneeL,seatL,a);Leg(kneeR,seatR,b);
                FitSkirt(sit,low,Ease(.24f,.17f,height),Kick(a),Kick(b),pickup);
                float drape=Ease(.0f,.70f,sit);
                // Keep the placket open until the rising knees clear both edges.
                float part=Ease(.59f,.704f,Mathf.Max(a,b));
                body.SetBlendShapeWeight(0,100*part);
                body.SetBlendShapeWeight(1,100*drape*Ease(.59f,.33f,height));
                // Match each inner fold with a longer outer panel. The front
                // edges part over the lap. Gather the train just above the floor.
                for(int i=0;i<Panels;i++){
                    var tail=outer[i];
                    if(!tail)continue;
                    var pleat=panels[i];
                    var dir=radial[i];
                    float front=Ease(.8f,-.66f,dir.y);
                    var extra=new Vector3(.026f*dir.x,.012f-.032f*low*front,.008f);
                    tail.localPosition=Vector3.Lerp(pleat.localPosition,origins[i]+space.MultiplyVector(extra),drape);
                    tail.localRotation=Quaternion.Slerp(pleat.localRotation,Quaternion.AngleAxis(-16*front,space.MultiplyVector(Vector3.right))*panelRest[i],drape);
                    var scale=Vector3.Lerp(pleat.localScale,scales[i],drape);
                    float down=-Vector3.Dot(root.up,tail.up);
                    if(down>.05f){
                        float h=root.InverseTransformPoint(tail.position).y;
                        // Reserve room for the thickness of the fold and free hem travel.
                        scale.y=Mathf.Min(scale.y,Mathf.Max(.15f,(h-.066f)/(.48f*down)));
                    }
                    scale.y*=1-.43f*low*front;
                    tail.localScale=scale;
                }
                float footHeight=root.InverseTransformPoint(footL.position).y;
                footHeight=Mathf.Max(footHeight,root.InverseTransformPoint(footR.position).y);
                float fit=Ease(.73f,.535f,Mathf.Max(a,b))*Ease(.245f,.105f,footHeight)*Ease(.61f,.79f,height);
                DrapeCoat(dt,sit,low,fit);
                var local=hipSpace*hips.worldToLocalMatrix;
                var hand=local.MultiplyPoint3x4(wristR.position);
                float relaxed=Ease(1.04f,.931f,hand.z)*Ease(.34f,.15f,Mathf.Abs(hand.y));
                if(relaxed>0){
                    var arm=rightElbow.parent;
                    float width=.335f+.07f*sit;
                    var reach=wristR.position-arm.position;
                    var away=local.inverse.MultiplyVector(Vector3.right).normalized;
                    var target=reach+away*Mathf.Max(0,width-hand.x)*relaxed;
                    arm.rotation=Quaternion.FromToRotation(reach,target)*arm.rotation;
                }
            }

            void FitSkirt(float seated=0,float low=0,float grounded=0,float kickL=0,float kickR=0,float pickup=0){
                Vector3 Local(Transform bone)=>hipSpace.MultiplyPoint3x4(hips.InverseTransformPoint(bone.position));
                Vector3 a=Local(kneeL),b=Local(kneeR),shoeA=Local(footL),shoeB=Local(footR);
                Vector3 up=hipSpace.inverse.MultiplyVector(Vector3.forward);
                float Ramp(float lo,float hi,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,v));
                float airborne=flying*Ramp(.72f,.87f,b.z);
                float thighPitch=Mathf.Atan2(b.z-.87f,-b.y)*Mathf.Rad2Deg;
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
                    Vector3 offset=up*lift;
                    var rotation=Quaternion.AngleAxis(angle,axes[i]);
                    Vector3 scale=scales[i];
                    float tuck=1-.54f*Ramp(56,95,angle);
                    scale.x*=tuck;
                    scale.z*=tuck;
                    scale.y*=1-.52f*Ramp(52,100,angle)-.285f*Ramp(96,122,angle);
                    if(seated>0){
                        // The short plaid skirt rests across both thighs together.
                        // Leave the side seams down instead of lifting the entire hem.
                        var dir=radial[i];
                        float front=Ramp(-.78f,.54f,-dir.y);
                        float outer=1-Mathf.Abs(dir.y);
                        float settle=(7*low+13*grounded*front*Ramp(.841f,.779f,Mathf.Max(a.z,b.z)))*Ramp(.89f,.82f,Mathf.Max(a.z,b.z));
                        float kneeLift=Mathf.Max(kickR*Ramp(-.80f,0,dir.x),kickL*Ramp(-.80f,0,-dir.x));
                        float rear=pickup*Ramp(.05f,.6f,dir.y);
                        // Only the panels over the raised thigh should ride up.
                        float foldAngle=(-75+settle-36*kneeLift)*front+16*rear;
                        if(airborne>0){
                            float overLeg=Ramp(-.74f,-.02f,dir.x);
                            float sweep=(78+thighPitch)*Mathf.Lerp(.14f,1,overLeg);
                            foldAngle=Mathf.Lerp(foldAngle,-sweep*front,airborne);
                        }
                        var fold=Quaternion.AngleAxis(foldAngle,hipSpace.inverse.MultiplyVector(Vector3.right));
                        float rise=.012f+.029f*Ramp(.84f,.93f,Mathf.Max(a.z,b.z));
                        // Allow for the tights beneath the front pleats on landing.
                        if(LongCoat)rise+=.008f*grounded;
                        var shift=new Vector3(.04f*dir.x*outer,0,rise*front);
                        rotation=Quaternion.Slerp(rotation,fold,seated);
                        offset=Vector3.Lerp(offset,hipSpace.inverse.MultiplyVector(shift),seated);
                        var seatedScale=scales[i];
                        seatedScale.y*=1-(.215f+.20f*kneeLift)*front-.30f*rear;
                        scale=Vector3.Lerp(scale,seatedScale,seated);
                    }
                    panels[i].localPosition=origins[i]+offset;
                    panels[i].localScale=scale;
                    panels[i].localRotation=rotation*panelRest[i];
                    if(low>0){
                        var panel=panels[i];
                        float anchor=root.InverseTransformPoint(panel.position).y;
                        float drop=-Vector3.Dot(root.up,panel.up)*.28f*scale.y;
                        float clearance=.035f+.012f*Ramp(.55f,.85f,radial[i].y);
                        if(drop>anchor-clearance)
                            scale.y*=Mathf.Clamp((anchor-clearance)/Mathf.Max(drop,.001f),.22f,1);
                        panel.localScale=scale;
                    }
                }
            }

            public bool WearingRaincoat=>body==raincoat;
            public void Fit(float dt=0,float pickup=0,bool freeArm=false,float resting=0,bool armed=false){
                // The hand controllers retain the original Skin_L as their
                // target, including the phone shading set after arm IK.
                if(casualHands.enabled){
                    for(int i=0;i<gripCount;i++)casualHands.SetBlendShapeWeight(i,trim.GetBlendShapeWeight(i));
                    trim.GetPropertyBlock(properties);
                    casualHands.SetPropertyBlock(properties);
                }
                if(!WearingRaincoat){
                    if(body==ghostPunk)FitPunk(freeArm,pickup);
                    if(TrackSleeves){
                        headJoint.localPosition=headRest*.8f;
                        ClearElbow(leftElbow,wristL,-1,false);
                        ClearElbow(rightElbow,wristR,1,freeArm);
                        if(resting>0)RestArms(resting);
                        if(body==autumn)FitAutumn(pickup,dt);
                        else {FitCargo(kneeL,seatL);FitCargo(kneeR,seatR);}
                        TrackSleeve(trackL,leftElbow,wristL,restL);
                        TrackSleeve(trackR,rightElbow,wristR,restR);
                        if(TrackSuit){
                            var seams=body==track?trackUnderarm:sundayUnderarm;
                            var upperL=ChestArm(leftElbow);
                            var upperR=ChestArm(rightElbow);
                            seams.Apply(body,upperL,leftElbow,wristL,true);
                            seams.Apply(body,upperR,rightElbow,wristR,false);
                            var folds=body==track?trackCombat:sundayCombat;
                            folds.Apply(armed,upperL,ChestArm(wristL),upperR,ChestArm(wristR));
                        }
                    }
                    if(body==track && track){
                        FitBraceFolds();
                        pleats.Apply(BraceActive);
                    }
                    BraceActive=false;
                    flying=BraceTime=BraceKick=TuckSupport=0;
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

            public Outfit(Transform visual,Transform model,Transform rainModel,HororaHead head){
                uniform=body=visual.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
                trim=visual.Find("Skin_L").GetComponent<SkinnedMeshRenderer>();
                var forest=head?head.forest:model.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>().sharedMesh;
                var casualTrim=head?head.hands:Match(rainModel,trim);
                var rain=head?head.rain:Match(rainModel,body);
                var bones=liveBones=body.bones;
                Transform Bone(string name)=>Array.Find(bones,b=>b.name==name);
                footL=Bone("Foot.L");footR=Bone("Foot.R");
                chest=Bone("Chest");hips=Bone("Hips");
                headJoint=Bone("Head");
                if(headJoint)headRest=headJoint.localPosition;
                wristL=Bone("Hand.L");wristR=Bone("Hand.R");
                var bind=uniform.sharedMesh.bindposes;
                toeL=bind[Array.IndexOf(bones,footL)].MultiplyVector(Vector3.down).normalized;
                toeR=bind[Array.IndexOf(bones,footR)].MultiplyVector(Vector3.down).normalized;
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
                // Keep the renderer identities stable for room lighting, outlines and
                // cutscene property blocks. Each slot binds its final mesh only once.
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
                var collar=new[]{normal[0],normal[1]};
                detective=Bind(body,"Forest",forest,skirtBones,collar);
                raincoat=Bind(body,"Rain",rain,liveBones,collar);
                casualHands=Bind(trim,"Casual hands",casualTrim,trim.bones,trim.sharedMaterials);
                Defer(detective,"Forest","Blouse","Cape","Skirt","Boot");
                Defer(raincoat,"Rain","Hosiery","Coat","Pleats","Wellie","CameraBag");
                if(head){
                    var neck=visual.Find("HororaHead").GetComponent<SkinnedMeshRenderer>().sharedMaterial;
                    var punk=Resources.Load<GameObject>("GhostPunk/GhostPunk");
                    if(punk){
                        var source=punk.transform.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
                        var mapped=Array.ConvertAll(source.bones,b=>PunkBone(b,skirtBones));
                        var names=new[]{"Tee","Ink","Ivory","Skirt","Drape","Belt","Silver","Inset","Boot","Tights"};
                        var materials=new Material[names.Length+1];
                        materials[0]=neck;
                        for(int i=0;i<names.Length;i++)
                            materials[i+1]=Resources.Load<Material>("GhostPunk/"+names[i]);
                        if(!Array.Exists(mapped,b=>!b) && !Array.Exists(materials,m=>!m)
                            && source.sharedMesh.subMeshCount==materials.Length)
                            ghostPunk=Bind(body,"Ghost Punk",source.sharedMesh,mapped,materials);
                        else Debug.LogError("Ghost Punk rig or material mismatch",visual);
                    }
                    SkinnedMeshRenderer Jacket(string folder,string label,params string[] names){
                        var skin=Bind(uniform,label,null,Array.Empty<Transform>(),new[]{neck});
                        Defer(skin,folder,names);
                        return skin;
                    }
                    track=Jacket("MidnightTrack","Midnight Track","Jacket","Charm","Cargo","Pocket","Sneaker","Trim");
                    sunday=Jacket("PearSunday","Pear Sunday","Pear","Jersey","Socks","Runner");
                    autumn=Jacket("AutumnWalk","Autumn Walk","Parka","Knit","Checks","Boot","Pendant","Tights");
                }
                choices=Array.FindAll(new[]{uniform,ghostPunk,detective,raincoat,track,sunday,autumn},skin=>skin);
                variants.SetActive(true);
            }

            // The head asset already contains the Forest and Rain meshes. The three
            // jackets also need an FBX. Do not pull those dependencies into Awake.
            sealed class Garment {
                public string folder;
                public string[] names;
                public ResourceRequest model;
                public ResourceRequest[] materials;

                public void Request(bool needsMesh){
                    if(materials!=null)return;
                    if(needsMesh)model=Resources.LoadAsync<GameObject>(folder+"/"+folder);
                    materials=Array.ConvertAll(names,name=>Resources.LoadAsync<Material>(folder+"/"+name));
                }

                public bool Ready {
                    get{
                        if(model!=null&&!model.isDone)return false;
                        foreach(var request in materials)if(!request.isDone)return false;
                        return true;
                    }
                }
            }

            readonly System.Collections.Generic.Dictionary<SkinnedMeshRenderer,Garment> deferred=new();
            void Defer(SkinnedMeshRenderer skin,string folder,params string[] names){
                deferred.Add(skin,new Garment{folder=folder,names=names});
            }

            void BindGarment(SkinnedMeshRenderer skin,Garment garment){
                var slots=skin.sharedMaterials;
                int start=slots.Length;
                Array.Resize(ref slots,start+garment.names.Length+(skin==sunday?1:0));
                if(skin==sunday)slots[^1]=trim.sharedMaterial;
                for(int i=0;i<garment.names.Length;i++)slots[start+i]=garment.materials[i].asset as Material;
                if(Array.Exists(slots,m=>!m))throw new InvalidOperationException(skin.name+" material missing");
                if(garment.model!=null){
                    var prefab=garment.model.asset as GameObject;
                    if(!prefab)throw new InvalidOperationException(skin.name+" model missing");
                    var source=prefab.transform.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
                    var mapped=Array.ConvertAll(source.bones,b=>b.name.StartsWith("Pleat_",StringComparison.Ordinal)
                        ?panels[int.Parse(b.name.Substring(6))]:TrackBone(b));
                    if(Array.Exists(mapped,b=>!b)||Array.Exists(trackL,b=>!b)||Array.Exists(trackR,b=>!b)
                        ||(skin==sunday ? !shortsL.joint||!shortsR.joint : !seatL||!seatR)
                        ||(skin!=track&&skin!=sunday&&source.sharedMesh.blendShapeCount!=2))
                        throw new InvalidOperationException(skin.name+" rig mismatch");
                    skin.sharedMesh=source.sharedMesh;
                    skin.bones=mapped;
                    skin.localBounds=uniform.localBounds;
                }
                if(skin.sharedMesh.subMeshCount!=slots.Length)throw new InvalidOperationException(skin.name+" material mismatch");
                skin.sharedMaterials=slots;
                if(skin==track){
                    trackFoldL=track.sharedMesh.GetBlendShapeIndex("KneeL");
                    trackFoldR=track.sharedMesh.GetBlendShapeIndex("KneeR");
                    trackHipL=track.sharedMesh.GetBlendShapeIndex("HipL");
                    trackHipR=track.sharedMesh.GetBlendShapeIndex("HipR");
                    drapeL=track.sharedMesh.GetBlendShapeIndex("DrapeL");
                    drapeR=track.sharedMesh.GetBlendShapeIndex("DrapeR");
                    lapFoldL=track.sharedMesh.GetBlendShapeIndex("LapL");
                    lapFoldR=track.sharedMesh.GetBlendShapeIndex("LapR");
                    trackSeat=track.sharedMesh.GetBlendShapeIndex("SeatR");
                    trackKick=track.sharedMesh.GetBlendShapeIndex("KickR");
                    strideFoldL=track.sharedMesh.GetBlendShapeIndex("StrideL");
                    strideFoldR=track.sharedMesh.GetBlendShapeIndex("StrideR");
                    braceContour=track.sharedMesh.GetBlendShapeIndex("BraceContour");
                    pleats=new TrackPleats(track);
                    trackUnderarm=new Underarm(track.sharedMesh,false);
                    trackCombat=new CombatSleeves(track,"MidnightTrack");
                    for(int i=1;i<braceFolds.Length;i++){
                        braceFolds[i]=track.sharedMesh.GetBlendShapeIndex("BraceLining"+i.ToString("00"));
                        if(braceFolds[i]<0)Debug.LogError("Missing track brace fold "+i,track);
                    }
                    if(braceContour<0||strideFoldL<0||strideFoldR<0||trackHipL<0||trackHipR<0||trackKick<0||trackSeat<0||drapeL<0||drapeR<0||lapFoldL<0||lapFoldR<0)Debug.LogError("Missing track hip folds",track);
                    if(trackFoldL<0||trackFoldR<0)Debug.LogError("Missing track knee folds",track);
                }

                if(skin==sunday){
                    sundayUnderarm=new Underarm(sunday.sharedMesh,true);
                    sundayCombat=new CombatSleeves(sunday,"PearSunday");
                    var bones=liveBones;
                    var bind=uniform.sharedMesh.bindposes;
                    void SetFold(ref HipFold fold,Transform thigh,string side){
                        fold.thighBind=bind[Array.IndexOf(bones,hips)].rotation*bind[Array.IndexOf(bones,thigh)].inverse.rotation;
                        fold.hem=sunday.sharedMesh.GetBlendShapeIndex("Hem"+side);
                        fold.rise=sunday.sharedMesh.GetBlendShapeIndex("Rise"+side);
                        fold.highStep=sunday.sharedMesh.GetBlendShapeIndex("High"+side);
                        if(fold.hem<0||fold.rise<0||fold.highStep<0)throw new InvalidOperationException("Missing shorts fold "+side);
                    }
                    SetFold(ref shortsL,hipL,"L");
                    SetFold(ref shortsR,hipR,"R");
                }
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
            public bool PearSunday=>body==sunday;
            public bool MidnightTrack=>body==track;
            public bool FittedLegs=>body==ghostPunk||MidnightTrack;
            public bool LongCoat=>body==autumn;
            public bool FoldAtHip=>FlaredSkirt||body==sunday;
            public float LapClearance=>LongCoat?32:body==sunday?19:0;
            public bool FlaredSkirt=>body==ghostPunk||body==autumn;
            public bool TrackSuit=>body==track||body==sunday;
            public bool TrackSleeves=>TrackSuit||body==autumn;
            public void WearDefault(){
                if(ghostPunk && body==uniform)Toggle();
            }
            // Navigation follows the latest input even when an earlier load is
            // outstanding. Only the currently requested slot may replace the body.
            public int Requested {get;private set;}
            public void Toggle()=>Select(Requested+1);
            public void Select(int index){
                Requested=(index%Count+Count)%Count;
                if(Requested==Selected)return;
                var skin=choices[Requested];
                if(deferred.TryGetValue(skin,out var garment)){
                    garment.Request(!skin.sharedMesh);
                    return;
                }
                FinishSelection();
            }

            public void FinishSelection(){
                if(Requested==Selected)return;
                var skin=choices[Requested];
                if(deferred.TryGetValue(skin,out var garment)){
                    if(!garment.Ready)return;
                    try{
                        BindGarment(skin,garment);
                        deferred.Remove(skin);
                        // Keep the large track mesh upload and first skinned draw on separate frames.
                        if(skin==track)return;
                    }catch(Exception e){
                        Requested=Selected;
                        Debug.LogException(e,skin);
                        return;
                    }
                }
                capeReady=false;
                clothFrame=-1;
                if(body==ghostPunk||TrackSleeves)headJoint.localPosition=headRest;
                body.enabled=false;
                Selected=Requested;
                body=skin;
                trim.enabled=body==uniform;
                casualHands.enabled=body!=uniform;
                body.enabled=true;
                Fit();
            }
        }

        Outfit outfit;
        internal SkinnedMeshRenderer OutfitBody=>outfit?.ActiveBody;
        internal bool InPearSunday=>outfit!=null&&outfit.PearSunday;
        internal void SupportTrackThighs(float weight){
            if(InMidnightTrack)outfit.TuckSupport=weight;
        }
        internal void SupportBraceKick(float weight,float seconds){
            if(!InMidnightTrack)return;
            outfit.BraceKick=weight;
            outfit.BraceActive=true;
            outfit.BraceTime=seconds;
        }
        internal bool InMidnightTrack=>outfit!=null&&outfit.MidnightTrack;
        internal bool UsesLegFit=>outfit!=null&&outfit.FittedLegs;
        internal bool InRaincoat=>outfit!=null&&outfit.WearingRaincoat;
        internal bool FoldAtHip=>outfit!=null&&outfit.FoldAtHip;
        internal bool InAutumnWalk=>outfit!=null&&outfit.LongCoat;
        internal float OutfitLeanRelief=>outfit?.LapClearance??0;
        internal bool InGhostPunk=>outfit!=null&&outfit.FlaredSkirt;
        internal bool InTrackSuit=>outfit!=null&&outfit.TrackSuit;
        internal bool InLayeredSleeves=>InGhostPunk||(outfit!=null&&outfit.TrackSleeves);
        internal float RainPickupBend=>InRaincoat&&tour?tour.PawnCrouch:0;
        internal void FitOutfit(){
            bool free=(!tour||(!tour.InSequence&&!tour.HoldingMobile))&&(!Busy||Stepping);
            if(UsesLegFit&&!ultimate&&locomotion=="FlyKick"&&animationPlayer["FlyKick"] is { enabled:true } kick)
                outfit.FlyingKick(kick.normalizedTime,kick.weight);
            else if(InMidnightTrack&&!ultimate&&locomotion=="Run"&&animationPlayer["Run"] is { enabled:true } run)
                outfit.RunningStride(run.weight);
            float resting=0;
            if(InTrackSuit && tour && tour.RoomIdle && !TorchEquipped && Tool==0 && !Busy &&
               animationPlayer && animationPlayer["Idle"] is { enabled:true } idle)
                resting=Mathf.SmoothStep(0,1,idle.weight);
            outfit?.Fit(Time.deltaTime,InGhostPunk&&tour?tour.PawnCrouch:RainPickupBend,free,resting,Tool==1&&TorchEquipped);
            // Dialogue may skip PoseEquipment for many frames. Always derive
            // the prop from the final grip, never accumulate shoulder deltas.
            if(!InLayeredSleeves||Tool==0)return;
            var held=Tool==1?crowbar:cutters;
            if(held&&held.gameObject.activeInHierarchy)PlaceToolAtGrip(Tool);
        }

        void InitializeOutfits(){
            if(outfit==null){
                var model=Resources.Load<GameObject>("Forest/Forest");
                var rainModel=fittedHead?null:Resources.Load<GameObject>("Rain/Rain");
                if(!model||(!fittedHead&&!rainModel)||!visual||!visual.Find("Twins_Body")||!visual.Find("Skin_L"))return;
                outfit=new Outfit(visual,model.transform,rainModel?rainModel.transform:null,fittedHead);
                gameObject.AddComponent<HororaOutfit>().player=this;
            }
        }

        internal int OutfitIndex=>outfit?.Requested??0;
        internal bool ChangingOutfit=>outfit!=null&&outfit.Requested!=outfit.Selected;
        internal int OutfitCount=>outfit?.Count??0;
        internal void SelectOutfit(int index)=>outfit?.Select(index);

        internal void ToggleOutfit(){
            InitializeOutfits();
            outfit?.Toggle();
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
