using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Shared with UpperWardRig.Feet. One loop covers two ground contacts.
        public const float OxygenStepLength=.65f,CastStepLength=.68f,IVStepLength=.60f;
        PatientFoot leftFoot,rightFoot;

        void WalkPatient(float actualSpeed){
            bool start=Motion!="Walk";
            if(start)Play("Walk");
            var walk=clips["Walk"];
            if(start){
                // The cast patient rests with the left leg well behind the right.
                walk.normalizedTime=upperKind==UpperKind.Cast?.45f:.25f;
                leftFoot=rightFoot=default;
            }
            float stepLength=upperKind switch {
                UpperKind.Cast=>CastStepLength, UpperKind.IV=>IVStepLength, _=>OxygenStepLength
            };
            walk.speed=actualSpeed*walk.length/(2*stepLength);
        }

        void PlantPatientFeet(){
            if(Motion!="Walk"||Time.deltaTime<=0)return;
            var walk=clips["Walk"];
            float phase=Mathf.Repeat(walk.normalizedTime,1)*2;
            // A backwards step starts at the other end of the same contact interval.
            if(walk.speed<0)phase=Mathf.Repeat(1-phase,2);
            leftFoot.Pose(hip,"LegL0",phase);
            rightFoot.Pose(hip,"LegR0",Mathf.Repeat(phase+1,2));
        }

        // Distance matching fixes forward travel. Around a door, keep the planted
        // foot in world space while the body turns and release it on the upswing.
        struct PatientFoot {
            Transform thigh,knee,ankle;
            Vector3 anchor,offset;
            Quaternion facing,twist;
            bool planted;

            internal void Pose(Transform hip,string name,float phase){
                if(!thigh){
                    if(phase>=1)return;
                    thigh=hip.Find(name);
                    knee=thigh.GetChild(0);
                    ankle=knee.GetChild(0);
                }
                float weight=1;
                if(phase<1){
                    if(!planted){
                        anchor=ankle.position;
                        facing=ankle.rotation;
                        planted=true;
                    }
                    offset=Vector3.ClampMagnitude(Flat(anchor-ankle.position),.32f);
                    twist=Quaternion.RotateTowards(Quaternion.identity,facing*Quaternion.Inverse(ankle.rotation),48);
                }else{
                    planted=false;
                    if(phase>=1.56f)return;
                    weight=1-Mathf.SmoothStep(0,1,(phase-1)/.56f);
                }

                var rotation=Quaternion.Slerp(Quaternion.identity,twist,weight)*ankle.rotation;
                var delta=ankle.position+offset*weight-thigh.position;
                float upper=knee.localPosition.magnitude,lower=ankle.localPosition.magnitude;
                float reach=Mathf.Clamp(delta.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
                var dir=delta.normalized;
                float along=(upper*upper-lower*lower+reach*reach)/(2*reach);
                var bend=Vector3.ProjectOnPlane(knee.position-thigh.position,(ankle.position-thigh.position).normalized);
                bend=Vector3.ProjectOnPlane(bend,dir).normalized;
                var joint=dir*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
                thigh.rotation=Quaternion.FromToRotation(knee.position-thigh.position,joint)*thigh.rotation;
                knee.rotation=Quaternion.FromToRotation(ankle.position-knee.position,dir*reach-joint)*knee.rotation;
                ankle.rotation=rotation;
            }
        }
    }
}
