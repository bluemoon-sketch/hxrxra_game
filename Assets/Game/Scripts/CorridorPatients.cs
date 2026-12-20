using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Bed space is in metres, centred on the mattress with +Z at the pillow.
    internal sealed partial class CorridorPatients {
        readonly Patient grab,oxygen,jaw,suture,ribs;
        internal Vector3 Face=>grab.head.position;

        internal CorridorPatients(Transform[] beds,WardMonster[] upperActors){
            SkinnedMeshRenderer Model(string id)=>Resources.Load<GameObject>("LandingPatients/"+id).GetComponent<SkinnedMeshRenderer>();
            var masked=Array.Find(upperActors,m=>m.upperKind==UpperKind.Oxygen);
            grab=new Patient(beds[0],Model("Clutch"),.945f);
            oxygen=new Patient(beds[1],masked.GetComponent<SkinnedMeshRenderer>(),.91f);
            jaw=new Patient(beds[2],Model("Jaw"),1);
            suture=new Patient(beds[3],Model("Suture"),1);
            ribs=new Patient(beds[4],Model("Ribs"),.96f);
            Sample(0,0,Vector3.zero);
            FitLinen();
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
            internal void Seize(Transform bed,Vector3 wrist,float reach,float strain){
                var start=top.position;
                var direction=(wrist-start).normalized;
                var palm=wrist-direction*.117f;
                var aim=Vector3.Lerp(end.position,palm,reach)-start;
                float upper=Vector3.Distance(start,mid.position);
                float forearm=Vector3.Distance(mid.position,end.position);
                float d=Clamp(aim.magnitude,Abs(upper-forearm)+.001f,upper+forearm-.001f);
                var axis=aim.normalized;
                float along=(upper*upper-forearm*forearm+d*d)/(2*d);
                var pole=bed.TransformDirection(-.24f,.77f+strain*.35f,-1);
                var elbow=start+axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*Sqrt(Max(0,upper*upper-along*along));
                top.rotation=Quaternion.FromToRotation(mid.position-start,elbow-start)*top.rotation;
                mid.rotation=Quaternion.FromToRotation(end.position-mid.position,start+axis*d-mid.position)*mid.rotation;
                var hook=Quaternion.FromToRotation(end.TransformDirection(lower),direction)*end.rotation;
                end.rotation=Quaternion.Slerp(end.rotation,hook,reach*.84f);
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

        void Grab(float t,float r,float strain,Vector3 wrist,float limp){
            float breath=Sin(t*2.7f);
            float wake=SmoothStep(0,1,r*1.55f);
            float pull=SmoothStep(0,1,r);
            float jolt=strain*pull;
            // The body settles before the head and fingers. At rest no time-driven
            // motion remains, including the breathing under the idle animation.
            float drop=SmoothStep(0,1,limp*1.35f);
            float slack=SmoothStep(0,1,(limp-.15f)/.85f);
            grab.Lie(-.018f-.16f*pull,.164f+.026f*jolt-.018f*drop,-.026f-.05f*pull,4+25*pull-8*drop,
                (5+1.6f*breath)*(1-drop)+27*pull+6*jolt,3+12*pull-10*drop);
            grab.head.localRotation=Quaternion.Euler(4+17*wake-15*slack,32+19*wake+5*jolt-89*slack,8-12*pull-18*slack);
            grab.legL.Fold(1,8,-3,-8);
            grab.legR.Fold(-3-3*pull+2*drop,16+6*pull-5*drop,3,-13);
            grab.left.Fold(-9+19*pull+10*drop,-22-14*pull+23*drop,-2-4*drop,8+17*slack);
            grab.right.top.localPosition=grab.right.socket;
            grab.right.Fold(-4+10*drop,-6+13*drop,5+11*drop,13+21*slack);
            grab.left.Rest(grab.bed,.265f,.09f);
            grab.right.Rest(grab.bed,-.29f-.052f*drop,.102f-.02f*drop);
            if(r>0){
                // Follow the rising wrist through the shoulder before solving the
                // elbow. Keep both upper and lower arm lengths fixed.
                var shoulder=grab.right.top;
                var delta=wrist-shoulder.position;
                float span=Vector3.Distance(shoulder.position,grab.right.mid.position)
                    +Vector3.Distance(grab.right.mid.position,grab.right.end.position)+.117f;
                shoulder.position+=delta.normalized*(pull*Clamp(delta.magnitude-span,0,.095f));
                grab.right.Seize(grab.bed,wrist,pull,jolt);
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

        internal void Sample(float reach,float struggle,Vector3 wrist,float limp=0){
            float t=Time.time;
            jaw.neck.localRotation=ribs.neck.localRotation=Quaternion.identity;
            Grab(t,Clamp01(reach),Clamp01(struggle),wrist,limp);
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
