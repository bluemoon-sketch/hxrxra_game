using UnityEngine;
using System.Linq;

namespace Ponyeo {
    [DefaultExecutionOrder(-20)]
    public sealed class FootContact : MonoBehaviour {
        public HororaPlayer player;
        CharacterController motor;
        Transform hips;
        class Leg {
            public Transform thigh,shin,ankle;
            public Vector3 target;
            public float correction;
        }
        Leg[] legs;
        float pelvis,sideWeight,phase;
        Vector3 strideAxis=Vector3.right;
        void Start(){
            motor=GetComponent<CharacterController>();
            var bones=player.visual.GetComponentsInChildren<Transform>();
            hips=bones.First(b=>b.name=="Hips");
            legs=new[]{"L","R"}.Select(s=>new Leg{
                thigh=bones.First(b=>b.name=="Thigh."+s),
                shin=bones.First(b=>b.name=="Shin."+s),
                ankle=bones.First(b=>b.name=="Foot."+s)
            }).ToArray();
        }
        void LateUpdate(){
            if(!motor.isGrounded||player.Busy||player.tour.InSequence||!player.enabled){
                pelvis=sideWeight=phase=0;foreach(var leg in legs)leg.correction=0;return;
            }
            PlaceFeet(player.GaitVelocity,Time.deltaTime);
        }
        void PlaceFeet(Vector3 localVelocity,float dt){
            float speed=localVelocity.magnitude;
            float lateral=Mathf.Abs(localVelocity.x);
            float side=speed>.1f?Mathf.InverseLerp(.2f,.7f,lateral/speed):0;
            sideWeight=Mathf.MoveTowards(sideWeight,side,dt*8);
            float run=Mathf.InverseLerp(1.35f,player.runSpeed,speed);
            float stride=Mathf.Lerp(.60f,.86f,run);
            // Reverse the same cycle for A. Starting at zero lifts the leading
            // foot first and reversing mid-step keeps both ankles continuous.
            if(side>0){
                float sign=Mathf.Sign(localVelocity.x);
                var heading=localVelocity.normalized*sign;
                strideAxis=sideWeight<=dt*8?heading:Vector3.RotateTowards(strideAxis,heading,dt*10,0);
                phase=Mathf.Repeat(phase+sign*speed*dt/stride,1);
            }else if(sideWeight==0)phase=0;
            float blend=1-Mathf.Exp(-26*dt);
            float low=0;
            foreach(var leg in legs){
                Vector3 ankle=leg.ankle.position;
                if(sideWeight>0){
                    float sign=leg==legs[0]?-1:1;
                    float swing=.5f+.15f*run;
                    float t=Mathf.Repeat(phase+(sign<0?.5f:0)+(swing-.5f)*.5f,1);
                    float u=Mathf.Clamp01(t/swing);
                    // While planted, subtract exactly the distance travelled by
                    // the root. The other foot passes above the floor.
                    float offset=(Mathf.SmoothStep(0,1,u)-.5f-t+.5f*swing)*stride;
                    float lift=(.055f+.041f*run)*Mathf.Pow(Mathf.Sin(Mathf.PI*u),2);
                    var step=new Vector3(sign*(.213f+.016f*run),.09f+lift,-.029f)+strideAxis*offset;
                    ankle=Vector3.Lerp(ankle,transform.TransformPoint(step),sideWeight);
                }
                float sole=transform.position.y+.09f;
                float contact=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.092f,ankle.y-sole));
                float dy=0;
                var probe=ankle+transform.forward*.043f;
                probe.y=transform.position.y+.265f;
                if(Physics.SphereCast(probe,.043f,Vector3.down,out var hit,.69f,1,QueryTriggerInteraction.Ignore)&&hit.normal.y>.7f){
                    float step=hit.point.y-transform.position.y;
                    if(Mathf.Abs(step)<.235f)dy=step*contact;
                }
                leg.correction=Mathf.Lerp(leg.correction,dy,blend);
                low=Mathf.Min(low,leg.correction);
                leg.target=ankle+Vector3.up*leg.correction;
            }
            pelvis=Mathf.Lerp(pelvis,low,blend);
            if(sideWeight>0){
                float bounce=Mathf.Sin(phase*2*Mathf.PI);
                var center=new Vector3(-.016f*bounce,.821f+.018f*bounce*bounce,0);
                center=Vector3.Lerp(center,new Vector3(-.022f*bounce,.576f,-.126f),player.CrouchAmount);
                hips.position=Vector3.Lerp(hips.position,transform.TransformPoint(center),sideWeight);
            }
            hips.position+=Vector3.up*pelvis;
            foreach(var leg in legs){
                if(sideWeight==0&&Mathf.Abs(leg.correction-pelvis)<.0005f)continue;
                var rotation=leg.ankle.rotation;
                if(sideWeight>0){
                    var sole=transform.TransformDirection(0,-.05f,.137f);
                    rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(leg.ankle.up,sole),sideWeight)*rotation;
                }
                var a=leg.thigh.position;var b=leg.shin.position;var c=leg.ankle.position;
                float upper=Vector3.Distance(a,b),lower=Vector3.Distance(b,c);
                var axis=(leg.target-a).normalized;
                float len=Mathf.Clamp((leg.target-a).magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.0001f);
                float along=(upper*upper+len*len-lower*lower)/(2*len);
                var pole=Vector3.ProjectOnPlane(b-a,c-a).normalized;
                if(pole.sqrMagnitude<.1f) pole=transform.forward;
                var outward=transform.right*(leg==legs[0]?-.18f:.18f);
                pole=Vector3.Lerp(pole,transform.forward+outward,sideWeight);
                var knee=a+axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
                leg.thigh.rotation=Quaternion.FromToRotation(b-a,knee-a)*leg.thigh.rotation;
                leg.shin.rotation=Quaternion.FromToRotation(leg.ankle.position-leg.shin.position,leg.target-leg.shin.position)*leg.shin.rotation;
                leg.ankle.rotation=rotation;
            }
        }
    }
}
