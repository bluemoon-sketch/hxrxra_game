using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // Measure the turn after AI movement. Keep the controller, hit arcs and
        // attack clocks on their authored headings, posing only the visual rig.
        struct TurnGait {
            Vector3 previous;
            float heading;
            int frame;
            internal float lead,phase,plant;

            internal void Sample(Transform root,bool allowed,bool pivot,float step){
                float dt=Time.deltaTime;
                float yaw=root.eulerAngles.y;
                float delta=Mathf.DeltaAngle(heading,yaw);
                float distance=Flat(root.position-previous).magnitude;
                bool reset=frame!=Time.frameCount-1||!allowed||Abs(delta)>75||distance>.55f;
                frame=Time.frameCount;
                previous=root.position;
                heading=yaw;
                if(reset){lead=phase=plant=0;return;}
                if(dt<=0)return;
                float speed=Abs(delta)/dt;
                float intensity=SmoothStep(0,1,InverseLerp(15,142,speed));
                lead=Lerp(lead,Sign(delta)*intensity,1-Exp(-dt*14));
                float stationary=pivot?1:1-SmoothStep(0,1,InverseLerp(.14f,.8f,distance/dt));
                float target=intensity*stationary;
                // At half phase both yaw offsets are zero. Starting there keeps
                // the support foot from jumping sideways on the first frame.
                if(plant==0)phase=delta<0?1.5f:.5f;
                plant=MoveTowards(plant,target,dt*(target>plant?12:5.5f));
                if(plant>0)phase=Repeat(phase+delta/step,2);
            }
        }

        TurnGait turnGait;
        Transform turnHip,turnChest,turnHead;
        Transform[] turnLegs;

        void PoseFacingChange(){
            bool spider=upperKind==UpperKind.Spider;
            bool pivot=spider&&spiderStage==SpiderStage.Pivot;
            bool moving=Motion is "Walk" or "Run" or "DuckWalk";
            bool allow=pivot||(!attacking&&!Stunned&&!holdingHorora&&!wardenEscaping&&
                !Biting&&!inLoungeScene&&!windowPose&&doorTime<0&&pattern==Pattern.None&&
                (moving||Motion is "Idle" or "Crouch")&&(body.enabled||spider&&nest&&nest.Introducing));
            float step=spider?33:45;
            turnGait.Sample(transform,allow,pivot,step);
            float lead=turnGait.lead;
            float load=turnGait.plant;
            if(Abs(lead)+load<.001f)return;
            if(!turnHip){
                turnHip=transform.Find("Hip");
                turnChest=turnHip.Find("Chest");
                turnHead=turnChest.Find(Upper?"Neck/Head":"Head");
                turnLegs=new Transform[spider?8:2];
                for(int i=0;i<turnLegs.Length;i++){
                    string side=i%2==0?"L":"R";
                    turnLegs[i]=turnHip.Find(Upper?"Leg"+side+i/2:"Thigh"+side);
                }
            }
            // Lead with eyes and shoulder. Leave the walk and run support solves
            // in charge once a forward stride is carrying the body.
            turnChest.localRotation*=Quaternion.Euler(4*load,lead*(spider?12:10),-5*lead);
            if(turnHead)turnHead.localRotation*=Quaternion.Euler(-3*load,lead*13,3*lead);
            if(load<=.001f)return;
            float phase=turnGait.phase;
            float transfer=Sin(PI*phase);
            var shift=new Vector3(-transfer*(spider?.075f:.044f),-.023f-.033f*Abs(transfer),.016f)*load;
            turnHip.localPosition+=shift;
            for(int i=0;i<turnLegs.Length;i++){
                var leg=turnLegs[i];
                if(!leg)continue;
                var knee=leg.GetChild(0);
                var foot=knee.GetChild(0);
                int pair=i/2,side=i%2==0?-1:1;
                float cycle=Repeat(phase+((side>0?0:1)+pair%2)-pair*.056f,2);
                float lift=Max(0,Sin(PI*Clamp01(cycle)));
                // The stance half cancels the actor's yaw. The other half swings
                // ahead, alternating diagonal groups on the eight-legged rig.
                float angle=step*(2*SmoothStep(0,1,cycle)-cycle-.5f);
                var turn=Quaternion.AngleAxis(angle,Vector3.up);
                var local=transform.InverseTransformPoint(foot.position)-shift;
                // Compensate the hip dip during the IK crossfade as well as at full weight.
                float height=spider?.146f:upperKind==UpperKind.IV?.063f:.098f;
                var goal=turn*local+new Vector3(side*.033f,height,0)*lift;
                goal.y-=shift.y*(1-load);
                var pole=spider?transform.InverseTransformDirection(Vector3.ProjectOnPlane(knee.position-leg.position,foot.position-leg.position)):
                    new Vector3(.21f*side,0,1);
                var sole=foot.rotation;
                new HororaTumble.Limb(leg,knee,foot).Reach(transform,goal,turn*pole,load);
                foot.rotation=Quaternion.AngleAxis(angle*load,transform.up)*sole;
            }
        }
    }
}

