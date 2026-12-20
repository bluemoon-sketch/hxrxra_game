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
            public Vector3 target,stepOffset;
            public Quaternion footTurn;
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
        static float Pulse(float t,float peak,float hold,float end){
            return Mathf.SmoothStep(0,1,t/peak)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(hold,end,t)));
        }
        void PoseStep(){
            float t=player.StepPhase;
            var dir=player.DodgeDirection;
            var axis=Vector3.Cross(Vector3.up,dir);
            var input=player.StepInput;
            if(input.y<0){
                float reach=Mathf.Sin(Mathf.PI*t);
                spine.rotation=Quaternion.AngleAxis(14*reach,axis)*spine.rotation;
                head.rotation=Quaternion.AngleAxis(-10*reach,axis)*head.rotation;
                var lead=Vector3.Dot(dir,transform.right)<0?legs[0]:legs[1];
                foreach(var leg in legs){
                    float rise=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t*1.55f-(leg==lead?0:.55f)));
                    leg.stepOffset=dir*(leg==lead?.19f:-.16f)*reach+Vector3.up*(.064f*rise);
                    leg.footTurn=Quaternion.identity;
                }
                return;
            }

            // Lead with the shoulder, then bring it back over the planted knee to brake.
            bool forward=input.y>0;
            float drive=Pulse(t,.32f,.37f,.84f);
            float brake=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.61f,1,t));
            float lean=(forward?31:23)*drive-(forward?0:5)*brake;
            float turn=(forward?-12:16*input.x)*drive;
            spine.rotation=Quaternion.AngleAxis(lean,axis)*Quaternion.AngleAxis(turn,Vector3.up)*spine.rotation;
            head.rotation=Quaternion.AngleAxis(-lean*.72f,axis)*Quaternion.AngleAxis(-turn*.8f,Vector3.up)*head.rotation;

            // Land as the body slows. Keep the trailing heel up until the feet close.
            var first=input.x>0?legs[1]:legs[0];
            var last=first==legs[0]?legs[1]:legs[0];
            float length=forward?.315f:.24f;
            float lift=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(0,.58f,t));
            float follow=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.24f,.94f,t));
            first.stepOffset=dir*(length*Pulse(t,.42f,.55f,1))+Vector3.up*(.085f*lift);
            last.stepOffset=-dir*(length*.86f*Pulse(t,.35f,.35f,.9f))+Vector3.up*(.115f*follow);
            first.footTurn=Quaternion.AngleAxis(input.x*18*drive,Vector3.up)*Quaternion.AngleAxis(-9*lift,axis);
            last.footTurn=Quaternion.AngleAxis((forward?27:17)*follow,axis);
        }
        void LateUpdate(){
            if(Time.deltaTime<=0)return;
            float lateral=player.LateralBlend;
            float bodyTurn=player.TravelYaw;
            bool homeStep=(lateral!=0||bodyTurn!=0)&&player.tour.InFlashback;
            // The forward burst shares the dodge pose, but has no damage immunity.
            bool stepping=player.Stepping;
            if(!motor.isGrounded||(player.Busy&&!player.CutterStride&&!stepping)||(player.tour.InSequence&&!homeStep)||!player.enabled){
                pelvis=0;foreach(var leg in legs)leg.correction=0;return;
            }
            // Use the same leg direction for walking and running. Limit the combined
            // turn when switching between a diagonal and a lateral stride.
            if(lateral!=0){
                float legTurn=Mathf.Clamp(bodyTurn+88f*lateral,-88f,88f)-bodyTurn;
                hips.rotation=Quaternion.AngleAxis(legTurn,Vector3.up)*hips.rotation;
                spine.rotation=Quaternion.AngleAxis(62f*lateral-legTurn,Vector3.up)*spine.rotation;
                chest.rotation=Quaternion.AngleAxis(-24f*lateral,Vector3.up)*chest.rotation;
            }
            // Preserve the clip's head motion and keep the glance independent of the torch.
            float headTurn=player.GlanceYaw-bodyTurn-38f*lateral;
            if(headTurn!=0)head.rotation=Quaternion.AngleAxis(headTurn,Vector3.up)*head.rotation;
            if(stepping)PoseStep();
            float blend=1-Mathf.Exp(-26*Time.deltaTime);
            float low=0;
            foreach(var leg in legs){
                Vector3 ankle=leg.ankle.position;
                if(stepping)ankle+=leg.stepOffset;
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
            hips.position+=Vector3.up*pelvis;
            foreach(var leg in legs){
                if(!stepping&&Mathf.Abs(leg.correction-pelvis)<.0005f)continue;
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
                leg.ankle.rotation=stepping?leg.footTurn*rotation:rotation;
            }
        }
    }
}
