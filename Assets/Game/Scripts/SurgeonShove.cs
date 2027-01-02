using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class WardMonster {
        static readonly string[] shoveCuts={"AttackGrab"};
        static readonly float[] shoveTimes={.46f};
        const float ShoveReach=1.78f;
        bool Shoving=>surgeonChain==shoveCuts;
        bool shovePrimed;
        Vector3 backstep;

        // Prefer a straight withdrawal, then try diagonal lanes within the theatre.
        bool TryShoveLeap(Vector3 delta){
            if(!shovePrimed||Time.time<nextSpotlight||cooldown>0||recover>0||
                delta.sqrMagnitude>ShoveReach*ShoveReach||Vector3.Dot(transform.forward,delta.normalized)<.74f||
                tour.BlockMonsters||tour.Hidden||tour.player.hp<=0||!Clear(tour.player.transform.position,.73f)||
                !tour.SoundPathOpen(transform.position))return false;
            var start=transform.position;
            var away=-delta.normalized;
            var bottom=start+Vector3.up*(body.radius+.08f);
            var top=start+Vector3.up*(body.height-body.radius);
            for(int i=0;i<5;i++){
                float yaw=(i%2==0?1:-1)*((i+1)/2)*29;
                var dir=Quaternion.AngleAxis(yaw,Vector3.up)*away;
                var step=TheatrePoint(start+dir*4.5f,body.radius+.06f)-start;
                if(step.magnitude<4||Physics.CapsuleCast(bottom,top,body.radius,step.normalized,step.magnitude,1,QueryTriggerInteraction.Ignore))continue;
                backstep=step;
                strikeOrigin=start;
                strikeForward=delta.normalized;
                transform.rotation=Quaternion.LookRotation(strikeForward);
                surgeonChain=shoveCuts;
                cutTimes=shoveTimes;
                cutIndex=0;
                attackTime=0;
                attacking=true;
                contact=shovePrimed=false;
                nextSpotlight=Time.time+18;
                Play("AttackGrab",.08f,true);
                ArmCutWarning();
                return true;
            }
            return false;
        }

        void AdvanceShoveLeap(float dt){
            var target=tour.player;
            float before=attackTime;
            attackTime+=dt;
            float hit=shoveTimes[0];
            if(before<hit&&attackTime>=hit){
                cutIndex=1;
                RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
                var d=Flat(target.transform.position-strikeOrigin);
                if(d.magnitude<=ShoveReach&&Vector3.Dot(strikeForward,d.normalized)>=CounterCos&&
                    Mathf.Abs(target.transform.position.y-strikeOrigin.y)<1.05f&&
                    Clear(target.transform.position,.73f)&&Clear(target.transform.position,target.Crouched?.75f:1.06f)&&
                    target.ComboImpact(this,contactSound,10,0,true,1,true)){
                    contact=true;
                    target.ShoveBack(strikeOrigin,3);
                    SurgeonHitFX(target.transform.position);
                }
                TheatreSound("HeavyAirA",.62f);
            }
            float Travel(float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1.19f,t));
            MoveInTheatre(backstep*(Travel(attackTime)-Travel(before)));
            if(attackTime>.55f)Turn(Flat(target.transform.position-transform.position),dt);
            clips[Motion].normalizedTime=attackTime<hit?Mathf.Lerp(.08f,.42f,attackTime/hit):
                Mathf.Lerp(.42f,.96f,(attackTime-hit)/.83f);
            if(attackTime<1.29f)return;
            surgeonChain=null;
            var aim=transform.position+Flat(target.transform.position-transform.position);
            if(target.hp>0&&!tour.Hidden&&!tour.BlockMonsters&&FindLanding(aim,out leapTile)){
                StartSpotlight(aim,1.14f);
            }else{
                attacking=false;
                cooldown=.57f;
                StartReturn(ReturnMove.Brake,contact);
                Play("Idle",.13f);
            }
        }

        void PoseShoveLeap(){
            float E(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,attackTime));
            float load=E(0,.28f)*(1-E(.28f,.46f));
            float drive=E(.28f,.46f)*(1-E(.52f,.81f));
            float hop=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.55f,1.19f,attackTime));
            float sink=E(1.09f,1.2f)*(1-E(1.2f,1.29f));
            var offset=new Vector3(0,.47f*hop-.11f*(sink+load),.16f*drive-.07f*load);
            hip.localPosition+=offset;
            var chest=hip.Find("Chest");
            chest.localRotation*=Quaternion.Euler(14*drive-13*hop+17*sink,19*load-24*drive,7*hop);
            patientHead.localRotation*=Quaternion.Euler(-9*drive+9*hop,16*drive-13*load,0);
            var upper=chest.Find("AuxL");
            var lower=upper.Find("AuxLMid");
            var palm=new HororaTumble.Limb(upper,lower,lower.Find("AuxLTip"));
            palm.Reach(transform,new Vector3(-.09f,1.18f,1.54f),new Vector3(-1,-.44f,-.2f),drive);
            void Fold(string name,float side){
                var thigh=hip.Find(name);
                var knee=thigh.Find(name+"Mid");
                var foot=knee.Find(name+"Tip");
                var goal=transform.InverseTransformPoint(foot.position)-offset+
                    new Vector3(side*.07f,.58f+.11f*side,.23f*side)*hop;
                new HororaTumble.Limb(thigh,knee,foot).Reach(transform,goal,new Vector3(.32f*side,0,1),1,true);
            }
            Fold("LegL0",-1);
            Fold("LegR0",1);
        }
    }
}
