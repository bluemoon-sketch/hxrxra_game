using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Bed space is in metres, centred on the mattress with +Z at the pillow.
    internal sealed partial class CorridorPatients {
        readonly Patient grab,oxygen,jaw,suture,ribs,scopePatient;
        readonly SkinnedMeshRenderer gripSkin,scopeSkin;
        readonly int gripShape,biteShape;
        internal Transform ScopeHead=>scopePatient.head;
        internal Vector3 Face=>grab.head.position;

        internal CorridorPatients(Transform[] beds,WardMonster[] upperActors,Transform scopeBench){
            SkinnedMeshRenderer Model(string id)=>Resources.Load<GameObject>("LandingPatients/"+id).GetComponent<SkinnedMeshRenderer>();
            var masked=Array.Find(upperActors,m=>m.upperKind==UpperKind.Oxygen);
            grab=new Patient(beds[0],Model("Clutch"),.945f);
            gripSkin=grab.root.GetComponent<SkinnedMeshRenderer>();
            gripShape=gripSkin.sharedMesh.GetBlendShapeIndex("Clutch");
            oxygen=new Patient(beds[1],masked.GetComponent<SkinnedMeshRenderer>(),.91f);
            jaw=new Patient(beds[2],Model("Jaw"),1);
            var sutured=Model("Suture");
            suture=new Patient(beds[3],sutured,1);
            ribs=new Patient(beds[4],Model("Ribs"),.96f);

            scopePatient=PlaceScopePatient(scopeBench,sutured);
            scopeSkin=scopePatient.root.GetComponent<SkinnedMeshRenderer>();
            biteShape=scopeSkin.sharedMesh.GetBlendShapeIndex("Bite");
            Sample(0,0,Vector3.zero);
            FitLinen();
        }

        const float Backrest=14.5f;
        static Patient PlaceScopePatient(Transform scopeBench,SkinnedMeshRenderer model){
            // Scope Room II has a narrower pad with its headrest at local -Z.
            var pad=new GameObject("Scope II - mattress").transform;
            pad.SetParent(scopeBench,false);
            pad.SetLocalPositionAndRotation(Vector3.up*.88f,Quaternion.Euler(0,180,0));
            var patient=new Patient(pad,model,.97f);
            patient.Lie(0,.142f,.026f,0,Backrest,0);
            PoseScopeRest(patient);
            PoseScopeIdle(patient,0,0,0);
            return patient;
        }

        static void PoseScopeRest(Patient p){
            p.chest.localRotation=Quaternion.Euler(Backrest,0,0);
            p.neck.localRotation=Quaternion.identity;
            p.head.localRotation=Quaternion.Euler(9,34,4);
        }

        static void PoseScopeIdle(Patient p,float now,float weight,float tense){
            // Vary the intervals without advancing a timer while paused. Alternate
            // a short jerk with a longer attempt to roll against the waist strap.
            float clock=now+.23f*Sin(now*1.17f)+.14f*Sin(now*.61f);
            float t=Repeat(clock,2.25f);
            float Pulse(float a,float b,float c,float d)=>
                weight*SmoothStep(0,1,InverseLerp(a,b,t))*(1-SmoothStep(0,1,InverseLerp(c,d,t)));
            float side=Repeat(clock,9)<4.5f?1:-1;
            float twitch=Pulse(.035f,.21f,.26f,.61f);
            float turn=Repeat(clock,4.5f)>=2.25f?Pulse(.22f,.59f,.81f,1.52f):0;
            float recoil=Pulse(.43f,.57f,.64f,1.12f);
            float shiver=Sin(t*36)*(twitch+.57f*recoil);
            float breath=weight*(1.45f*Sin(now*2.34f)+.42f*Sin(now*5.1f));
            float twist=side*(12*turn-4*recoil);
            p.chest.localRotation*=Quaternion.Euler(breath+7*twitch+4*turn+3*recoil,twist,side*3*turn);
            p.neck.localRotation*=Quaternion.Euler(-5*twitch+3*recoil,twist*.46f,2*shiver);
            p.head.localRotation*=Quaternion.Euler(-8*twitch+7*recoil-breath,
                side*(11*twitch-10*recoil+15*turn)+3*shiver,-8*side*turn);

            // Keep elbows down and counter-bend the shins so the ankles stay tied.
            BraceArms(p,tense);
            p.left.end.localRotation*=Quaternion.Euler(-19*twitch-14*turn,0,4*shiver);
            p.right.end.localRotation*=Quaternion.Euler(23*recoil+12*turn,0,-6*shiver);
            float l=side>0?3.6f*turn+2.4f*recoil:1.7f*twitch;
            float r=side<0?3.6f*turn+2.4f*recoil:1.7f*twitch;
            p.legL.Fold(.5f-l,15+2*l,-4,-12-l);
            p.legR.Fold(2.3f-r,12+2*r,-1,-9-r);
        }

        static void BraceArms(Patient patient,float tense){
            patient.left.Fold(-11,-13,-6,16+25*tense);
            patient.right.Fold(-5,-8,5,12+29*tense);
            patient.left.Rest(patient.bed,.245f,.092f);
            patient.right.Rest(patient.bed,-.245f,.092f);
        }

        float biteStart=float.NegativeInfinity,biteInterval,biteAim,secondBite;
        bool biting;
        const float BiteDuration=1.98f;

        // Measure from the pad edges, so the approach from the foot also counts.
        internal bool ReactToApproach(Vector3 position,float now,bool canStart,float secondHit){
            var local=scopePatient.bed.InverseTransformPoint(position);
            float x=Max(0,Abs(local.x)-.34f),z=Max(0,Abs(local.z)-.9f);
            float distanceSq=x*x+z*z;
            // Backing off rearms sooner than lingering, but never cuts off a cry.
            if(distanceSq>1.5f*1.5f)biteInterval=2.6f;
            bool start=canStart&&distanceSq<1.05f*1.05f&&now-biteStart>=biteInterval;
            if(start){
                biting=true;
                biteStart=now;
                secondBite=secondHit;
                biteInterval=5.8f;
                biteAim=Clamp(Atan2(-local.x,Max(.1f,-local.z))*Rad2Deg,-76,76);
            }
            PoseScopeRest(scopePatient);
            float tense=0;
            if(biting){
                float t=now-biteStart;
                tense=PoseBite(t);
                biting=t<BiteDuration;
            }
            PoseScopeIdle(scopePatient,now,1-tense,tense);
            return start;
        }

        float PoseBite(float t){
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float Pulse(float a,float b,float c,float d)=>E(a,b)-E(c,d);
            float lift=Pulse(.12f,.33f,secondBite+.16f,BiteDuration);
            float Snap(float at)=>Pulse(at-.11f,at+.055f,at+.1f,at+.32f);
            float Clench(float at)=>Pulse(at+.02f,at+.09f,at+.16f,at+.29f);
            float snap=Snap(.3f)+.9f*Snap(secondBite);
            float clench=Clench(.3f)+Clench(secondBite);
            float tense=Pulse(0,.15f,secondBite+.24f,1.89f);
            float shake=Sin(t*43)*lift;
            var p=scopePatient;
            // Drive the shoulders against the waist binding, then let the neck follow through.
            p.chest.localRotation*=Quaternion.Euler(39*lift+27*snap,0,-biteAim*.16f*lift);
            p.neck.localRotation=Quaternion.Euler(10*lift+7*snap,biteAim*.36f*tense,3*shake);
            p.head.localRotation=Quaternion.Euler(9-9*tense+7*clench-6*snap+2*shake,
                Lerp(34,biteAim*.64f,tense),4-9*snap+3*shake);
            if(biteShape>=0)scopeSkin.SetBlendShapeWeight(biteShape,145*clench-50*tense);
            return tense;
        }

        // Copy only the skeleton and skinned surface. No controller, animation,
        // footsteps, AI or damage receiver can wake up when the floor is enabled.
        sealed class Patient {
            internal readonly Transform bed,root,hip,chest,head,neck;
            internal readonly Limb left,right,legL,legR;
            internal readonly Transform[] tube;
            internal Quaternion gaze=Quaternion.identity;
            internal Patient(Transform bed,SkinnedMeshRenderer src,float scale){
                this.bed=bed;
                root=new GameObject("Bedridden "+src.name).transform;
                root.SetParent(bed,false);
                root.localScale=Vector3.one*scale;
                var source=src.bones;
                var bones=new Transform[source.Length];
                var bind=src.sharedMesh.bindposes;
                for(int i=0;i<bones.Length;i++)bones[i]=new GameObject(source[i].name).transform;
                // These rigs have identity bind rotations. Recover offsets from the
                // mesh even if the source is in the middle of an attack or fall.
                for(int i=0;i<bones.Length;i++){
                    int parent=Array.IndexOf(source,source[i].parent);
                    bones[i].SetParent(parent<0?root:bones[parent],false);
                    if(parent>=0)bones[i].localPosition=bind[parent].MultiplyPoint3x4(bind[i].inverse.MultiplyPoint3x4(Vector3.zero));
                }
                Transform Bone(string name)=>Array.Find(bones,b=>b.name==name);
                hip=Bone("Hip");chest=Bone("Chest");head=Bone("Head");neck=Bone("Neck");
                Limb Arm(string side)=>new(Bone("Arm"+side+"Tip"));
                Limb Leg(string side)=>new(Bone("Leg"+side+"0Tip"));
                left=Arm("L");right=Arm("R");legL=Leg("L");legR=Leg("R");
                if(Bone("Hose")){
                    tube=new Transform[OxygenHose.Count];
                    for(int i=0;i<tube.Length;i++)tube[i]=Bone(OxygenHose.Name(i));
                }
                var skin=root.gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=src.sharedMesh;skin.sharedMaterials=src.sharedMaterials;
                skin.bones=bones;skin.rootBone=hip;skin.quality=SkinQuality.Bone4;
                skin.localBounds=new Bounds(Vector3.zero,new Vector3(4,4,4));
            }
            internal void Lie(float x,float y,float z,float roll,float bend,float turn){
                root.localPosition=new Vector3(x,y,z);
                hip.localRotation=Quaternion.AngleAxis(roll,Vector3.forward)*Quaternion.Euler(-90,180,0);
                chest.localRotation=Quaternion.Euler(bend,turn,0);
            }
        }

        readonly struct Limb {
            internal readonly Transform top,mid,end;
            readonly Vector3 lower;
            internal readonly Vector3 socket;
            readonly Quaternion upperRest,lowerRest;
            internal Limb(Transform tip){
                end=tip;mid=end.parent;top=mid.parent;lower=end.localPosition;
                socket=top.localPosition;
                upperRest=Quaternion.FromToRotation(mid.localPosition,Vector3.down);
                lowerRest=Quaternion.FromToRotation(lower,Vector3.down);
            }
            internal void Fold(float lift,float flex,float spread,float curl=0){
                top.localRotation=Quaternion.Euler(lift,0,spread)*upperRest;
                mid.localRotation=Quaternion.Inverse(upperRest)*Quaternion.Euler(flex,0,0)*lowerRest;
                end.localRotation=Quaternion.Euler(curl,0,0);
            }
            // Lower the elbow and wrist to the sheet independently of the
            // shoulder's breathing. Preserve both bone lengths and the hand curl.
            internal void Rest(Transform bed,float side,float height){
                void Lower(Transform joint,Transform child,float x,float y){
                    var axis=child.position-joint.position;
                    var from=bed.InverseTransformPoint(joint.position);
                    var plane=Vector2.ClampMagnitude(new Vector2(x-from.x,y-from.y),axis.magnitude*.88f);
                    var dir=bed.TransformDirection(plane.x,plane.y,-Sqrt(Max(0,axis.sqrMagnitude-plane.sqrMagnitude)));
                    joint.rotation=Quaternion.FromToRotation(axis,dir)*joint.rotation;
                }
                Lower(top,mid,side*.92f,height);
                Lower(mid,end,side,height-.012f);
            }
            internal void Seize(Transform bed,Vector3 palm,Quaternion grip,float reach,float strain){
                var start=top.position;
                var aim=Vector3.Lerp(end.position,palm,reach)-start;
                float upper=Vector3.Distance(start,mid.position);
                float forearm=Vector3.Distance(mid.position,end.position);
                float d=Clamp(aim.magnitude,Abs(upper-forearm)+.001f,upper+forearm-.001f);
                var axis=aim.normalized;
                float along=(upper*upper-forearm*forearm+d*d)/(2*d);
                var pole=bed.TransformDirection(-.24f,-.58f+strain*.19f,1);
                pole=Vector3.Slerp((mid.position-start).normalized,pole,reach);
                var elbow=start+axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*Sqrt(Max(0,upper*upper-along*along));
                top.rotation=Quaternion.FromToRotation(mid.position-start,elbow-start)*top.rotation;
                mid.rotation=Quaternion.FromToRotation(end.position-mid.position,start+axis*d-mid.position)*mid.rotation;
                var turned=Quaternion.Slerp(end.rotation,grip,reach);
                // Share the roll with the forearm without moving either joint.
                var aligned=Quaternion.FromToRotation(turned*lower,end.position-mid.position)*turned;
                var fore=Quaternion.Slerp(mid.rotation,aligned,reach);
                var upperTurn=Quaternion.FromToRotation(fore*mid.localPosition,elbow-start)*fore;
                top.rotation=Quaternion.Slerp(top.rotation,upperTurn,reach*.68f);
                mid.rotation=fore;
                end.rotation=turned;
            }
        }

        // The front patient's reaching arm stays free of the thigh straps.
        void RestArms(){
            void Pin(Patient patient,float width,float height){
                patient.left.Rest(patient.bed,width,height);
                patient.right.Rest(patient.bed,-width,height);
            }
            Pin(oxygen,.288f,.112f);
            Pin(jaw,.327f,.104f);
            Pin(suture,.258f,.084f);
            Pin(ribs,.248f,.086f);
        }

        void Grab(float t,float r,float strain,Vector3 wrist,float limp,Vector3 forearmAxis,float watch,Vector3 target){
            float breath=Sin(t*2.7f);
            float wake=SmoothStep(0,1,r*1.55f);
            float pull=SmoothStep(0,1,r);
            float jolt=strain*pull;
            // The body settles before the head and fingers. At rest no time-driven
            // motion remains, including the breathing under the idle animation.
            float drop=SmoothStep(0,1,limp*1.35f);
            float slack=SmoothStep(0,1,(limp-.15f)/.85f);
            // Let the arm fall independently while the shoulders stay turned toward Horora.
            float lean=Lerp(pull,1,.62f*watch);
            grab.Lie(-.018f-.16f*lean,.164f+.026f*jolt-.018f*drop,-.026f-.05f*lean,4+25*lean-8*drop,
                (5+1.6f*breath)*(1-drop)+27*lean+6*jolt,3+12*lean-10*drop);
            grab.neck.localRotation=Quaternion.identity;
            grab.head.localRotation=Quaternion.Euler(4+17*wake-15*slack,32+19*wake+5*jolt-89*slack,8-12*lean-18*slack);
            if(watch>0){
                var turn=Quaternion.FromToRotation(grab.head.forward,target-grab.head.position);
                grab.neck.rotation=Quaternion.Slerp(Quaternion.identity,turn,.38f*watch)*grab.neck.rotation;
                grab.head.rotation=Quaternion.Slerp(Quaternion.identity,turn,.62f*watch)*grab.head.rotation;
            }
            grab.legL.Fold(1,8,-3,-8);
            grab.legR.Fold(-3-3*pull+2*drop,16+6*pull-5*drop,3,-13);
            grab.left.Fold(-9+19*pull+10*drop,-22-14*pull+23*drop,-2-4*drop,8+17*slack);
            grab.right.top.localPosition=grab.right.socket;
            grab.right.Fold(-4+10*drop,-6+13*drop,5+11*drop,13+21*slack);
            grab.left.Rest(grab.bed,.265f,.09f);
            grab.right.Rest(grab.bed,-.29f-.052f*drop,.102f-.02f*drop);
            if(gripShape>=0)gripSkin.SetBlendShapeWeight(gripShape,100*SmoothStep(0,1,InverseLerp(.80f,1,r)));
            if(r>0){
                // The closed hand wraps around local +Z. Match it to the player's
                // forearm, and put the hollow of the palm on the wrist.
                var grip=Quaternion.LookRotation(forearmAxis,-grab.bed.up-grab.bed.forward*.24f);
                var palm=wrist-grip*(new Vector3(.023f,-.079f,0)*grab.root.lossyScale.x);
                // Only move the shoulder once the target exceeds the arm span.
                var shoulder=grab.right.top;
                var delta=palm-shoulder.position;
                float span=Vector3.Distance(shoulder.position,grab.right.mid.position)
                    +Vector3.Distance(grab.right.mid.position,grab.right.end.position);
                shoulder.position+=delta.normalized*(pull*Clamp(delta.magnitude-span,0,.095f));
                grab.right.Seize(grab.bed,palm,grip,pull,jolt);
            }
        }

        // Work in the reclined chest frame. The pillow limits backward tilt and
        // the patients cannot turn through the wall or all the way behind the bed.
        internal void WatchAisle(Vector3 target,float dt){
            bool inAisle=target.x>-.45f&&target.x<2.45f&&target.z>33.6f&&target.z<42f;
            void Follow(Patient patient,float speed){
                var neck=patient.neck;
                var to=target-neck.position;
                float weight=inAisle?SmoothStep(1,0,InverseLerp(2.5f,4.8f,to.magnitude)):0;
                var dir=neck.parent.InverseTransformDirection(to);
                float yaw=Clamp(Atan2(dir.x,Max(.1f,dir.z))*Rad2Deg,-70,70);
                float pitch=Clamp(-Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Rad2Deg,-38,20);
                var goal=Quaternion.Euler(pitch,yaw,0);
                var rest=patient.head.localRotation;
                var turn=Quaternion.Slerp(rest,goal,weight)*Quaternion.Inverse(rest);
                patient.gaze=Quaternion.RotateTowards(patient.gaze,turn,speed*dt);
                neck.localRotation=Quaternion.Slerp(Quaternion.identity,patient.gaze,.38f);
                patient.head.localRotation=Quaternion.Inverse(neck.localRotation)*patient.gaze*rest;
            }
            Follow(jaw,116);
            Follow(ribs,82);
        }

        internal void Reel(float t){
            float force=SmoothStep(0,1,t/.085f)*(1-SmoothStep(0,1,(t-.11f)/.42f));
            grab.head.localRotation*=Quaternion.Euler(-24*force,-51*force,14*force);
            grab.chest.localRotation*=Quaternion.Euler(-9*force,-14*force,0);
            grab.right.mid.localRotation*=Quaternion.Euler(-36*force,0,0);
        }

        internal void Sample(float reach,float struggle,Vector3 wrist,float limp=0,Vector3 forearmAxis=default,
            float watch=0,Vector3 target=default){
            float t=Time.time;
            jaw.neck.localRotation=ribs.neck.localRotation=Quaternion.identity;
            Grab(t,Clamp01(reach),Clamp01(struggle),wrist,limp,forearmAxis,watch,target);
            float wheeze=Pow(.5f+.5f*Sin(t*2.36f),3);
            oxygen.Lie(.01f,.146f,.002f,1,-51+1.5f*wheeze,0);
            oxygen.neck.localRotation=Quaternion.Euler(17-3*wheeze,-12,0);
            oxygen.head.localRotation=Quaternion.Euler(3,-22,6);
            oxygen.left.Fold(55,-19,-4,11);
            oxygen.right.Fold(58,-5,6,9);
            oxygen.legL.Fold(1,9,5,-9);
            oxygen.legR.Fold(-3,13,1,-12);
            // Lay the corrugated line back over the ribs and down the flank.
            for(int i=1;i<oxygen.tube.Length;i++){
                float u=i/(float)(oxygen.tube.Length-1);
                var link=oxygen.tube[i];
                var dir=oxygen.bed.TransformDirection(-.56f*Cos(PI*u),-.29f+.065f*wheeze-.43f*Cos(PI*u)+.18f*Cos(2*PI*u),-1);
                link.parent.rotation=Quaternion.FromToRotation(link.localPosition,dir);
            }
            jaw.Lie(-.01f,.157f,-.02f,0,1+.95f*Sin(2.14f*t),0);
            jaw.head.localRotation=Quaternion.Euler(-4,28,-7);
            jaw.left.Fold(-7,-12,-5,11);
            jaw.right.Fold(-5,-10,3,6);
            jaw.legL.Fold(-2,11,-3,-8);
            jaw.legR.Fold(1,7,2,-7);

            suture.Lie(0,.137f,-.012f,-2,2+1.4f*Sin(t*1.8f),4);
            suture.head.localRotation=Quaternion.Euler(9,28,12);
            suture.left.Fold(-11,-13,-6,16);
            suture.right.Fold(-5,-8,5,12);
            suture.legL.Fold(-4,15,-4,-12);
            suture.legR.Fold(1,12,-1,-9);

            ribs.Lie(.018f,.135f,.012f,3,2+1.4f*Sin(t*2.18f),6);
            ribs.head.localRotation=Quaternion.Euler(-5,16,13);
            ribs.left.Fold(-12,-27,-8,18);
            ribs.right.Fold(-2,-15,3,12);
            ribs.legL.Fold(-3,12,-2,-11);
            ribs.legR.Fold(0,9,2,-10);
            RestArms();
        }
    }
}
