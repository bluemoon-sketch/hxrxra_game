using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Shared with UpperWardRig.Feet. One loop covers two ground contacts.
        public const float OxygenStepLength=.65f,CastStepLength=.68f,IVStepLength=.60f;
        public const float OxygenStride=.98f,OxygenStance=.72f;
        PatientFoot leftFoot,rightFoot;
        const float BreakoutRange=10;
        float breakoutDistance;
        bool ChargingFromBed=>upperKind==UpperKind.Oxygen&&Pursuing&&breakoutDistance>0;
        float BreakoutSpeed=>Mathf.Lerp(3.18f,4.12f,(BreakoutRange-breakoutDistance)/.9f);

        void WalkPatient(float actualSpeed){
            bool sprint=ChargingFromBed;
            string gait=sprint?"Run":"Walk";
            bool start=Motion!=gait;
            if(start)Play(gait,sprint?.065f:.12f);
            var walk=clips[gait];
            if(start){
                // The cast patient rests with the left leg well behind the right.
                walk.normalizedTime=sprint?0:upperKind==UpperKind.Cast?.45f:.25f;
                leftFoot=rightFoot=default;
            }
            float stepLength=upperKind switch {
                UpperKind.Cast=>CastStepLength, UpperKind.IV=>IVStepLength, _=>OxygenStepLength
            };
            if(sprint){
                stepLength=OxygenStride;
                breakoutDistance=Mathf.Max(0,breakoutDistance-actualSpeed*Time.deltaTime);
            }
            walk.speed=actualSpeed*walk.length/(2*stepLength);
        }

        void PlantPatientFeet(){
            if(Motion is not ("Walk" or "Run")||Time.deltaTime<=0)return;
            var walk=clips[Motion];
            float phase=Mathf.Repeat(walk.normalizedTime,1)*2;
            // A backwards step starts at the other end of the same contact interval.
            if(walk.speed<0)phase=Mathf.Repeat(1-phase,2);
            float stance=Motion=="Run"?OxygenStance:1;
            leftFoot.Pose(hip,"LegL0",phase,stance);
            rightFoot.Pose(hip,"LegR0",Mathf.Repeat(phase+1,2),stance);
        }

        // Distance matching fixes forward travel. Around a door, keep the planted
        // foot in world space while the body turns and release it on the upswing.
        struct PatientFoot {
            Transform thigh,knee,ankle;
            Vector3 anchor,offset;
            Quaternion facing,twist;
            bool planted;

            internal void Pose(Transform hip,string name,float phase,float stance){
                if(!thigh){
                    if(phase>=stance)return;
                    thigh=hip.Find(name);
                    knee=thigh.GetChild(0);
                    ankle=knee.GetChild(0);
                }
                float weight=1;
                if(phase<stance){
                    if(!planted){
                        anchor=ankle.position;
                        facing=ankle.rotation;
                        planted=true;
                    }
                    offset=Vector3.ClampMagnitude(Flat(anchor-ankle.position),.32f);
                    twist=Quaternion.RotateTowards(Quaternion.identity,facing*Quaternion.Inverse(ankle.rotation),48);
                }else{
                    planted=false;
                    if(phase>=stance+.56f)return;
                    weight=1-Mathf.SmoothStep(0,1,(phase-stance)/.56f);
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
