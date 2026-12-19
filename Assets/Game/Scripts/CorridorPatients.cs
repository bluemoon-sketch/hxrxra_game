using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // Bed space is in metres, centred on the mattress with +Z at the pillow.
    internal sealed class CorridorPatients {
        readonly Patient grab,oxygen,cast,drip,crawler;
        internal Vector3 Face=>grab.head.position;

        internal CorridorPatients(Transform[] beds,WardMonster[] upperActors){
            var first=upperActors[0].tour.floors[0].GetComponentsInChildren<WardMonster>(true);
            WardMonster First(WardVoice voice)=>Array.Find(first,m=>m.voice==voice&&!m.showcase);
            WardMonster Upper(UpperKind kind)=>Array.Find(upperActors,m=>m.upperKind==kind);
            grab=new Patient(beds[0],First(WardVoice.WardPatient),.84f);
            oxygen=new Patient(beds[1],Upper(UpperKind.Oxygen),.91f);
            cast=new Patient(beds[2],Upper(UpperKind.Cast),.91f);
            drip=new Patient(beds[3],Upper(UpperKind.IV),.84f);
            crawler=new Patient(beds[4],First(WardVoice.Crawler),1);

            // Distort the bedside silhouettes only. The gas mask and hose keep their original fit.
            grab.head.localScale=new Vector3(1.09f,1.13f,.98f);
            grab.right.end.localScale=new Vector3(1.09f,1.06f,1.11f);
            cast.legR.mid.localScale=new Vector3(1.24f,1,1.19f);
            cast.head.localScale=new Vector3(.92f,1.08f,1);
            drip.neck.localScale=new Vector3(.86f,1.28f,.9f);
            drip.left.mid.localScale=new Vector3(.77f,1.12f,.78f);
            crawler.chest.localScale=new Vector3(1.13f,.95f,1.08f);
            Sample(0,0,Vector3.zero);
        }

        // Copy only the skeleton and skinned surface. No controller, animation,
        // footsteps, AI or damage receiver can wake up when the floor is enabled.
        sealed class Patient {
            internal readonly Transform bed,root,hip,chest,head,neck;
            internal readonly Limb left,right,legL,legR;
            internal readonly Transform[] tube;
            internal Patient(Transform bed,WardMonster actor,float scale){
                this.bed=bed;
                root=new GameObject("Bedridden "+actor.name).transform;
                root.SetParent(bed,false);
                root.localScale=Vector3.one*scale;
                var src=actor.GetComponent<SkinnedMeshRenderer>();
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
                Limb Arm(string side)=>new(Bone("Arm"+side+"Tip")??Bone("Wrist"+side));
                Limb Leg(string side)=>new(Bone("Leg"+side+"0Tip")??Bone("Foot"+side));
                left=Arm("L");right=Arm("R");legL=Leg("L");legR=Leg("R");
                if(actor.upperKind==UpperKind.Oxygen){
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
            internal Limb(Transform tip){
                end=tip;mid=end.parent;top=mid.parent;lower=end.localPosition;
            }
            internal void Fold(float lift,float flex,float spread,float curl=0){
                top.localRotation=Quaternion.Euler(lift,0,spread);
                mid.localRotation=Quaternion.Euler(flex,0,0);
                end.localRotation=Quaternion.Euler(curl,0,0);
            }
            internal void Rest(Transform bed,Vector3 upper,Vector3 fore){
                var rest=top.parent.rotation;
                top.rotation=Quaternion.FromToRotation(rest*mid.localPosition,bed.TransformDirection(upper))*rest;
                mid.rotation=Quaternion.FromToRotation(top.rotation*lower,bed.TransformDirection(fore))*top.rotation;
                end.localRotation=Quaternion.identity;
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

        void Grab(float t,float r,float strain,Vector3 wrist){
            float breath=Sin(t*2.7f);
            float wake=SmoothStep(0,1,r*1.55f);
            float pull=SmoothStep(0,1,r);
            float jolt=strain*pull;
            grab.Lie(-.035f-.12f*pull,.148f+.017f*jolt,-.043f-.054f*pull,8+16*pull,
                -11+1.4f*breath+31*pull+6*jolt,6+19*pull);
            grab.head.localRotation=Quaternion.Euler(-17-21*wake+7*jolt,24+23*wake,11-23*pull+8*jolt);
            grab.legL.Fold(-1,15,3,-4);
            grab.legR.Fold(-16-10*pull,43+16*pull,-5,-19);
            grab.left.Fold(19,-14-13*pull,5,14);
            grab.right.Fold(10,-8,-3,4);
            if(r>0)grab.right.Seize(grab.bed,wrist,pull,jolt);
        }

        internal void Sample(float reach,float struggle,Vector3 wrist){
            float t=Time.time;
            Grab(t,Clamp01(reach),Clamp01(struggle),wrist);
            float wheeze=Pow(.5f+.5f*Sin(t*2.36f),3);
            oxygen.Lie(.01f,.156f,.006f,-4,-41+3*wheeze,-4);
            oxygen.neck.localRotation=Quaternion.Euler(11-6*wheeze,9,0);
            oxygen.head.localRotation=Quaternion.Euler(-7,8,12);
            oxygen.left.Fold(40,-12,5);
            oxygen.right.Fold(42,-18,-3);
            oxygen.legL.Fold(3,-2,-3);
            oxygen.legR.Fold(-7,28,5);
            // Lay the corrugated line back over the ribs and down the flank.
            for(int i=1;i<oxygen.tube.Length;i++){
                float u=i/(float)(oxygen.tube.Length-1);
                var link=oxygen.tube[i];
                var dir=oxygen.bed.TransformDirection(-.56f*Cos(PI*u),-.27f+.15f*wheeze+.46f*Cos(2*PI*u),-1);
                link.parent.rotation=Quaternion.FromToRotation(link.localPosition,dir);
            }
            float spasm=Pow(Max(0,Sin(t*1.57f)),16)*Sin(t*27);
            cast.Lie(-.04f,.172f,.05f,-4,-17+2*spasm,5);
            cast.head.localRotation=Quaternion.Euler(-6,19,-17+7*spasm);
            cast.left.Fold(32,-14,-8,-5);
            cast.right.Fold(17,-20-14*spasm,7);
            cast.legL.Fold(-20,22,-6);
            cast.legR.Fold(-25,57,6,-21);
            float drift=Sin(t*1.63f);
            drip.Lie(0,.18f,-.04f,4,16+1.6f*drift,0);
            drip.head.localRotation=Quaternion.Euler(-9,41+3*drift,16);
            drip.left.Fold(-4,-19,-5);
            drip.right.Fold(-9+3*drift,5,5,-19);
            drip.legL.Fold(-21,45,10);
            drip.legR.Fold(-1,10,1);

            // The crawler curls onto its side, knees drawn up under the ribs.
            float heave=Pow(Max(0,Sin(1.91f*t)),5);
            crawler.root.localPosition=new Vector3(.12f,.243f,-.125f);
            crawler.hip.localRotation=Quaternion.Euler(0,0,-91)*Quaternion.Euler(-22,0,0);
            crawler.chest.localRotation=Quaternion.Euler(12-9*heave,0,3);
            crawler.head.localRotation=Quaternion.Euler(-22-7*heave,-24,-12);
            var bed=crawler.bed;
            crawler.left.Rest(bed,new Vector3(-.22f,-.046f,-.22f),new Vector3(-.13f,-.23f,.32f));
            crawler.right.Rest(bed,new Vector3(-.28f,.04f,-.12f),new Vector3(-.02f,.015f,.41f));
            crawler.legL.Rest(bed,new Vector3(-.23f,-.04f,-.12f),new Vector3(.15f,-.18f,-.21f));
            crawler.legR.Rest(bed,new Vector3(-.14f,.07f,-.24f),new Vector3(.16f,-.032f,-.24f));
        }
    }
}

