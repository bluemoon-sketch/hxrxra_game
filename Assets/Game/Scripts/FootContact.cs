using UnityEngine;
using System.Linq;

namespace Ponyeo {
    [DefaultExecutionOrder(-20)]
    public sealed class FootContact : MonoBehaviour {
        public HororaPlayer player;
        CharacterController motor;
        Transform hips,spine,chest,head;
        class Leg {
            public Transform thigh,shin,ankle;
            public Vector3 target;
            public float correction;
        }
        Leg[] legs;
        float pelvis;
        void Start(){
            motor=GetComponent<CharacterController>();
            var bones=player.visual.GetComponentsInChildren<Transform>();
            hips=bones.First(b=>b.name=="Hips");
            spine=bones.First(b=>b.name=="Spine");
            chest=bones.First(b=>b.name=="Chest");
            head=bones.First(b=>b.name=="Head");
            legs=new[]{"L","R"}.Select(s=>new Leg{
                thigh=bones.First(b=>b.name=="Thigh."+s),
                shin=bones.First(b=>b.name=="Shin."+s),
                ankle=bones.First(b=>b.name=="Foot."+s)
            }).ToArray();
        }
        void LateUpdate(){
            if(Time.deltaTime<=0)return;
            float stride=player.SideStride;
            bool side=stride!=0;
            float run=player.SideRun;
            float bodyTurn=player.TravelYaw;
            bool homeStep=(side||run!=0||bodyTurn!=0)&&player.tour.InFlashback;
            if(!motor.isGrounded||player.Busy||(player.tour.InSequence&&!homeStep)||!player.enabled){
                pelvis=0;foreach(var leg in legs)leg.correction=0;return;
            }
            // Cancel only the diagonal body turn, preserving the clip's own head motion.
            float headTurn=-bodyTurn;
            if(run!=0){
                // Turn the legs before sampling the feet. The chest retains 38 degrees
                // of yaw. Let the head follow partway without moving the torch arm.
                hips.rotation=Quaternion.AngleAxis(88*run,Vector3.up)*hips.rotation;
                spine.rotation=Quaternion.AngleAxis(-26*run,Vector3.up)*spine.rotation;
                chest.rotation=Quaternion.AngleAxis(-24*run,Vector3.up)*chest.rotation;
                float glance=Mathf.SmoothStep(-16f,16f,(run+1f)*.5f);
                headTurn+=glance-38*run;
            }
            if(headTurn!=0)head.rotation=Quaternion.AngleAxis(headTurn,Vector3.up)*head.rotation;
            float blend=1-Mathf.Exp(-26*Time.deltaTime);
            float low=0;
            float phase=player.SidePhase;
            float weight=side?Mathf.Sin(Mathf.PI*phase):0;
            var right=Quaternion.Euler(0,player.yaw,0)*Vector3.right;
            foreach(var leg in legs){
                Vector3 ankle=leg.ankle.position;
                if(side){
                    // Lead with the outside foot, then close the stance. Subtract the
                    // root's travel so the supporting shoe stays planted in the world.
                    bool lead=(stride>0)==(leg==legs[1]);
                    float swing=Mathf.Clamp01(phase*2-(lead?0:1));
                    float offset=Mathf.SmoothStep(0,1,swing)-player.SideProgress;
                    float lift=Mathf.Sin(swing*Mathf.PI);
                    ankle+=right*(stride*offset)+Vector3.up*(.052f*lift*lift);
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
            hips.position+=Vector3.up*(pelvis-.036f*weight*weight);
            if(side)hips.position-=right*(stride*.065f*Mathf.Sin(phase*2*Mathf.PI));
            foreach(var leg in legs){
                if(!side&&Mathf.Abs(leg.correction-pelvis)<.0005f)continue;
                var rotation=leg.ankle.rotation;
                var a=leg.thigh.position;var b=leg.shin.position;var c=leg.ankle.position;
                float upper=Vector3.Distance(a,b),lower=Vector3.Distance(b,c);
                var axis=(leg.target-a).normalized;
                float len=Mathf.Clamp((leg.target-a).magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.0001f);
                float along=(upper*upper+len*len-lower*lower)/(2*len);
                var pole=Vector3.ProjectOnPlane(b-a,c-a).normalized;
                if(pole.sqrMagnitude<.1f) pole=transform.forward;
                var knee=a+axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
                leg.thigh.rotation=Quaternion.FromToRotation(b-a,knee-a)*leg.thigh.rotation;
                leg.shin.rotation=Quaternion.FromToRotation(leg.ankle.position-leg.shin.position,leg.target-leg.shin.position)*leg.shin.rotation;
                leg.ankle.rotation=rotation;
            }
        }
    }
}
