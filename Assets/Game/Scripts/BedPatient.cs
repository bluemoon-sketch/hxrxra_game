using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // A visual double shares WardPatient's exact mesh, bones and run clip without waking its AI.
    sealed class BedPatient {
        public readonly Transform root;
        readonly Transform[] joints;
        readonly PatientScream jaw;
        public void Release()=>jaw.Release();
        public Vector3 Face=>joints[2].TransformPoint(0,.10f,.11f);
        readonly AnimationClip run;
        readonly Vector3 bed,exit;
        public const float StartRun=10.86f, Impact=11.92f;
        public BedPatient(WardMonster source,Transform mattress,Transform doorway){
            bed=mattress.position;
            exit=doorway.position;
            root=new GameObject("Patient on stretcher").transform;
            root.SetParent(mattress.parent,false);
            root.gameObject.layer=source.gameObject.layer;
            var original=source.GetComponent<SkinnedMeshRenderer>();
            var skeleton=Object.Instantiate(original.rootBone,root,false);
            skeleton.name=original.rootBone.name;
            var byName=skeleton.GetComponentsInChildren<Transform>().ToDictionary(b=>b.name);
            joints=original.bones.Select(b=>byName[b.name]).ToArray();
            jaw=new PatientScream(joints[2]);
            var actor=root.gameObject.AddComponent<SkinnedMeshRenderer>();
            actor.sharedMesh=original.sharedMesh;
            actor.sharedMaterials=original.sharedMaterials;
            var night=new MaterialPropertyBlock();
            night.SetColor("_EmissionColor",new Color(.023f,.032f,.045f));
            actor.SetPropertyBlock(night);
            actor.bones=joints;
            actor.rootBone=skeleton;
            actor.localBounds=new Bounds(Vector3.zero,Vector3.one*5);
            actor.updateWhenOffscreen=true;
            run=source.GetComponent<Animation>().GetClip("Run");
            Pose(0);
        }
        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        static float Jerk(float t,float a,float b,float c)=>Ease(t,a,b)*(1-Ease(t,b,c));
        void Bend(int i,float x,float y=0,float z=0)=>joints[i].localRotation=Quaternion.Euler(x,y,z);

        public void Pose(float t,Transform camera=null){
            float cryOpen=Ease(t,5.09f,5.23f)*(1-Ease(t,5.68f,5.98f));
            jaw.Pose(cryOpen*(.94f+.06f*Sin(55*t)));
            var landing=bed+new Vector3(1.25f,.015f,-.49f);
            if(t>=StartRun){
                // Thread the gap to the right of the IV stand, ram the leaves and turn up the hall.
                var impactPoint=exit+new Vector3(-.42f,0,-.025f);
                var turn=exit+new Vector3(1.49f,0,.14f);
                float first=InverseLerp(StartRun,Impact,t);
                float rush=InverseLerp(Impact,Impact+.59f,t);
                float away=Max(0,t-Impact-.59f);
                Vector3 pos=Vector3.Lerp(landing,impactPoint,first);
                pos.x-=.12f*Sin(PI*first);
                pos=Vector3.Lerp(pos,turn,rush);
                pos.z+=away*3.48f;
                // Clear the fallen file cart beyond the opening before vanishing up the corridor.
                float leap=Clamp01((away-.19f)/.96f);
                pos.y+=1.28f*4*leap*(1-leap);
                float yaw=29+61*Ease(t,11.54f,11.98f)-90*Ease(t,12.31f,12.69f);
                root.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
                root.localScale=Vector3.one;
                run.SampleAnimation(root.gameObject,Repeat((t-StartRun)*1.25f,run.length));
                float tuck=Sin(leap*PI);
                for(int leg=6;leg<=12;leg+=6){
                    joints[leg].localRotation*=Quaternion.Euler(-45*tuck,0,0);
                    joints[leg+1].localRotation*=Quaternion.Euler(86*tuck,0,0);
                }
                float brace=Jerk(t,11.49f,11.91f,12.24f);
                joints[1].localRotation*=Quaternion.Euler(19*brace,-29*brace,14*brace);
                joints[3].localRotation*=Quaternion.Euler(-67*brace,0,24*brace);
                joints[9].localRotation*=Quaternion.Euler(-50*brace,0,-18*brace);
                return;
            }

            float breath=Sin(t*3.4f)+.35f*Sin(t*6.2f);
            float rise=Ease(t,4.98f,5.31f),overshoot=Jerk(t,5.13f,5.33f,5.78f);
            // A two-frame recoil, then a rigid hold. Each joint gives way at a different time.
            float Lock(float at,float until){
                float catchUp=Ease(t,at-.06f,at+.02f)+.11f*Jerk(t,at-.01f,at+.034f,at+.109f);
                return catchUp*(1-Ease(t,until-.055f,until+.045f));
            }
            float snap=Lock(6.1f,6.97f),shoulder=Lock(6.29f,7.02f);
            float elbow=Lock(6.47f,7.07f),arch=Lock(7,7.69f);
            float reverse=Lock(7.22f,7.74f),wrench=Lock(7.7f,8.27f);
            float freeze=Lock(8.09f,8.28f);
            float stare=Ease(t,8.34f,8.53f)*(1-Ease(t,9.36f,9.79f));
            float tremor=(Sin(46*t)+.6f*Sin(83*t))*(shoulder+arch+wrench)*(1-freeze);
            float coil=Jerk(t,9.19f,9.64f,10.04f);
            float vault=Ease(t,9.48f,10.42f),land=Jerk(t,10.19f,10.44f,StartRun);
            float push=Jerk(t,9.61f,10.01f,10.42f);
            float release=Ease(t,9.27f,10.16f);
            float pitch=Lerp(-91,-10,rise)+12*overshoot+14*coil+10*vault+18*land;
            var hip=Vector3.Lerp(bed+new Vector3(0,.808f,.018f),landing+Vector3.up*1.0f,vault);
            hip.y+=.012f*breath*(1-rise)+.115f*arch+.36f*push-.265f*land;
            hip.x-=.12f*shoulder+.14f*arch+.23f*wrench-.12f*coil;
            root.localScale=Vector3.one*Lerp(.91f,1,vault);
            root.SetPositionAndRotation(hip,Quaternion.Euler(0,180-151*Ease(t,9.45f,10.73f),0));
            joints[0].localPosition=Vector3.zero;
            Bend(0,pitch);
            Bend(1,-16+1.3f*breath+15*rise-43*arch+8*wrench+21*coil+12*vault,
                -47*shoulder+74*arch-78*wrench+2*tremor,23*shoulder-31*arch-13*wrench-6*stare);
            Bend(2,8-28*Jerk(t,5,5.27f,5.74f)-17*stare-9*vault,12-10*rise,-13+10*rise+23*stare);
            // The head catches up with the torso in a snap, then goes still before the neck twists.
            float scream=Ease(t,5.1f,5.26f)*(1-Ease(t,5.68f,5.99f));
            if(scream>0&&camera){
                float strain=Jerk(t,5.21f,5.3f,5.61f);
                var gaze=Quaternion.LookRotation(camera.position-joints[2].position);
                var cry=gaze*Quaternion.Euler(-29-7*strain,0,-6+3*Sin(t*65)*strain);
                joints[2].rotation=Quaternion.Slerp(joints[2].rotation,cry,scream);
            }
            // The face stays trained on the doorway while the ribs rotate underneath it.
            float possessed=Ease(t,6.035f,6.115f)*(1-Ease(t,8.235f,8.334f));
            if(possessed>0&&camera){
                float roll=-88*snap-15*elbow+60*arch+36*reverse+139*wrench+34*freeze+2*tremor;
                var gaze=Quaternion.LookRotation(camera.position-joints[2].position);
                var skull=gaze*Quaternion.AngleAxis(roll,Vector3.forward)*Quaternion.Euler(-29+2*tremor,0,0);
                joints[2].rotation=Quaternion.Slerp(joints[2].rotation,skull,possessed);
            }
            for(int a=3;a<=9;a+=6){
                float s=a==3?1:-1,jerk=s>0?shoulder:wrench,fold=s>0?elbow:reverse;
                float reach=Jerk(t,5.02f,5.43f,5.99f);
                Bend(a,7-12*rise-74*reach-86*jerk+51*arch-36*push-17*vault,
                    s*(14*rise-63*jerk+24*arch),s*(-16+23*rise+41*jerk+64*arch+27*push)+tremor*5);
                Bend(a+1,2-21*rise-14*reach-56*jerk+57*arch-42*coil-16*vault,
                    s*66*fold,s*(86*fold-45*jerk+28*arch));
                Bend(a+2,10+68*jerk-62*arch+8*tremor,s*48*jerk,-s*71*fold);
                Bend(a+3,-pitch-90+4*(1-release)+release*(78-22*land)+s*(4*rise+26*push)-23*coil,
                    s*6,s*(-3+16*push));
                Bend(a+4,7+19*coil+release*(48*land+38*push));
                Bend(a+5,-7-16*land);
            }
        }
    }
}
