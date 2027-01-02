using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // The tail begins during the last frames of the attack. Once the AI releases
        // the clip, use its remaining cooldown so an interrupt never delays a counter.
        enum ReturnMove { None, Brake, Saw, Sweep, Tools, Land, Vial, Grip, Rake, Pounce, Web, Bite, Brood }
        ReturnMove returnMove;
        bool landedStrike,returnHit;
        float returnLength;
        int recoveryTake;
        ReturnMove ChainReturn=>RushingSurgeon?ReturnMove.Brake:surgeonChain==staggerCuts?ReturnMove.Saw:
            Hunting||Pivoting||CrossFinish?ReturnMove.Sweep:ReturnMove.Tools;
        ReturnMove StrikeReturn=>strike.clip switch {
            "AttackHeavySaw"=>ReturnMove.Saw,"AttackHeavyCross"=>ReturnMove.Sweep,
            "AttackGrab"=>ReturnMove.Grip,"AttackPounce"=>ReturnMove.Pounce,
            "AttackScythe" or "AttackPin"=>ReturnMove.Rake,_=>ReturnMove.Tools
        };
        void StartReturn(ReturnMove move,bool hit){
            returnMove=move;
            returnLength=cooldown;
            returnHit=hit;
            recoveryTake=(recoveryTake+1)%3;
        }

        float LookBackYaw(){
            if(!tour||!tour.player||tour.Hidden)return 0;
            var d=transform.InverseTransformDirection(tour.player.transform.position-transform.position);
            return Mathf.Clamp(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,-42,42);
        }

        void PoseBossReturn(){
            if(HP<=0||Time.deltaTime<=0||!tour||holdingHorora)return;
            // The bite clip ends during Horora's throw, while combat cooldowns are paused.
            if(nest&&returnMove==ReturnMove.Bite&&tour.MonsterSequence&&spiderStage==SpiderStage.Ground){
                float release=stageTime/1.42f;
                PoseReturn(returnMove,true,release,1-BiteRamp(release,.63f,1),recoveryTake);
                if(release>=1)returnMove=ReturnMove.None;
                return;
            }
            if(tour.Hidden||tour.MonsterSequence&&!Feeding){returnMove=ReturnMove.None;return;}
            if(attacking||nest&&spiderStage!=SpiderStage.Ground){
                returnMove=ReturnMove.None;
                // Sample the start of the same pose while the outgoing clip still has weight.
                void Lead(ReturnMove move,float left,bool hit,float overlap=.18f){
                    if(left>=overlap)return;
                    PoseReturn(move,hit,0,BiteRamp(overlap-left,0,overlap),(recoveryTake+1)%3);
                }
                if(nest){
                    if(spiderStage==SpiderStage.Melee&&!Evading)
                        Lead(ReturnMove.Rake,Beats[^1]+(Flurry?.35f:.44f)-stageTime,landedStrike);
                    else if(Feeding)Lead(ReturnMove.Bite,clips["AttackBite"].length-stageTime,true,.26f);
                    else if(spiderStage==SpiderStage.Returning)
                        Lead(ReturnMove.Brood,clips["Descend"].length-stageTime,false);
                    else if(spiderStage==SpiderStage.Volley)
                        Lead(ReturnMove.Web,clips["AttackWeb"].length-stageTime,false);
                    else if(spiderStage==SpiderStage.Ground)Lead(StrikeReturn,clips[Motion].length-attackTime,landedStrike);
                }else if(spotlight)Lead(ReturnMove.Land,Touchdown+1.08f-attackTime,contact,.52f);
                else if(throwingBottle)Lead(ReturnMove.Vial,LastThrow+.33f-attackTime,false,.24f);
                else if(surgeonChain!=null){
                    if(!Shoving)Lead(ChainReturn,CutAt(surgeonChain.Length-1)+(Pivoting?.42f:.32f)-attackTime,
                        heldCut==surgeonChain.Length-1);
                }else Lead(StrikeReturn,clips[Motion].length-attackTime,landedStrike);
                return;
            }
            if(returnMove==ReturnMove.None)return;
            if(cooldown<=0||cooldown>returnLength||doorTime>=0){returnMove=ReturnMove.None;return;}
            if(tour.BlockMonsters)return;
            float t=1-cooldown/returnLength;
            float weight=1-BiteRamp(t,.54f,1);
            if(returnMove==ReturnMove.Grip)weight*=BiteRamp(t,0,Motion=="HitHeavy"?.47f:.16f);
            PoseReturn(returnMove,returnHit,t,weight,recoveryTake);
        }

        void PoseReturn(ReturnMove move,bool hit,float t,float weight,int take){
            BindUpperBody();
            float sign=take==1?-1:1;
            float energy=(hit?.84f:1.09f)*(take==2?.87f:1);
            float glance=LookBackYaw()*BiteRamp(t,0,.48f);
            if(nest)SpiderReturn(move,t,weight,energy,sign,glance);
            else SurgeonReturn(move,t,weight,energy,sign,glance);
        }

        void SurgeonReturn(ReturnMove move,float t,float w,float energy,float sign,float glance){
            float E(float a,float b)=>BiteRamp(t,a,b);
            float rise=E(.08f,.63f),catchUp=E(.22f,.74f);
            float pull=Mathf.Sin(Mathf.PI*rise);
            bool brake=move==ReturnMove.Brake,land=move==ReturnMove.Land,saw=move==ReturnMove.Saw;
            bool sweep=move==ReturnMove.Sweep,vial=move==ReturnMove.Vial,grip=move==ReturnMove.Grip;
            float breath=vial?Mathf.Sin(19*t):Mathf.Sin(7*t);
            float twist=brake?sign*(26-34*rise):saw?-18+35*rise:sweep?39-54*rise:
                vial?-14+26*rise:grip?-23+31*rise:sign*(14-21*rise);
            float drop=land?.085f:brake?.17f:saw?.21f:sweep?.125f:.063f;
            float lean=land?9:brake?26:saw?30:sweep?14:grip?16:8;
            float bank=(saw? -11:sweep?14:sign*8)*(1-1.36f*rise);
            float load=(1-.82f*rise)*energy;
            var before=hip.position;
            var pose=hip.rotation;
            hip.localPosition+=new Vector3(.003f*twist,-drop*load+.023f*breath,
                (brake?.21f:.09f)*load-.06f*pull)*w;
            hip.localRotation*=Quaternion.Euler(0,twist*.34f*w,bank*.31f*w);
            chestJoint.localRotation*=Quaternion.Euler(new Vector3(lean*load-8*pull+(vial?6:2)*breath,
                twist*.7f+glance*.23f,bank)*w);
            patientHead.parent.localRotation*=Quaternion.Euler(new Vector3(-lean*.58f*load-7*pull,
                -twist*.63f+glance*.34f,-bank*.48f)*w);
            patientHead.localRotation*=Quaternion.Euler(new Vector3((vial?7:-4)*breath,glance*.46f,
                grip?sign*(15-22*catchUp):bank*.26f)*w);

            // Restore the sampled foot targets under the displaced hips. Stagger the
            // two braking steps, but yield to the real stride if pursuit has started.
            for(int i=0;i<2;i++){
                float side=i==0?1:-1;
                var leg=hip.Find(i==0?"LegR0":"LegL0");
                var knee=leg.GetChild(0);
                var ankle=knee.GetChild(0);
                var unturn=pose*Quaternion.Inverse(hip.rotation);
                var goal=transform.InverseTransformPoint(before+unturn*(ankle.position-hip.position));
                var sole=unturn*ankle.rotation;
                if(Motion is not ("Run" or "Walk")){
                    float delay=side==sign?0:.35f;
                    float step=E(delay,delay+.33f);
                    float lift=Mathf.Sin(Mathf.PI*step);
                    if(brake||sweep||grip&&energy>.9f)
                        goal+=new Vector3(side*.085f*step,.14f*lift,(side==sign?.22f:-.14f)*step)*(w*energy);
                }
                new HororaTumble.Limb(leg,knee,ankle).Reach(transform,goal,new Vector3(side*.36f,0,1),1);
                ankle.rotation=sole;
                float lag=E(i*.14f,.52f+i*.14f);
                float regrip=move==ReturnMove.Tools?Mathf.Sin(lag*Mathf.PI):0;
                shoulders[i].localRotation*=Quaternion.Euler(new Vector3(-twist*side*.64f-14*regrip,
                    -twist*.46f,side*(16+10*pull-21*lag))*w);
                elbows[i].localRotation*=Quaternion.Euler(new Vector3(-19*regrip+14*lag,side*13*pull,-side*15*lag)*w);
                wrists[i].localRotation*=Quaternion.Euler(new Vector3(17*lag,side*24*pull,
                    side*(52*regrip+13*breath))*w);
            }
            var free=chestJoint.Find("AuxL");
            var elbow=free.GetChild(0);
            var hand=elbow.GetChild(0);
            var guard=vial?new Vector3(-.12f-.68f*rise,1.55f-.54f*rise,.89f-.6f*catchUp):
                grip?new Vector3(-.38f-.25f*rise,1.11f+.34f*pull,1.02f-.69f*rise):
                new Vector3(-.94f+.34f*catchUp,1.04f+.39f*pull,(sweep||brake?-.23f:.19f)+.54f*rise);
            new HororaTumble.Limb(free,elbow,hand).Reach(transform,guard,new Vector3(-1,-.29f,-.42f),w);
            hand.rotation=Quaternion.Slerp(hand.rotation,transform.rotation*Quaternion.Euler(
                -62+53*catchUp,21-38*rise,grip?43*pull:-18),w);
            if(!saw&&!sweep&&!land)return;
            var shoulder=chestJoint.Find("AuxR");
            var mid=shoulder.GetChild(0);
            var wrist=mid.GetChild(0);
            float draw=E(.12f,.69f);
            var blade=Quaternion.Euler(sweep?-82-20*pull:-24-59*draw,sweep?58-34*draw:-9+46*draw,-13);
            var target=new Vector3(sweep?.96f-.29f*draw:.21f+.45f*draw,
                sweep?.96f+.36f*pull:.48f+.68f*draw,.89f-.46f*draw);
            target.y=Mathf.Max(target.y,.045f-(blade*SawBladeTip).y);
            new HororaTumble.Limb(shoulder,mid,wrist).Reach(transform,target,new Vector3(1,-.34f,-.45f),w);
            wrist.rotation=Quaternion.Slerp(wrist.rotation,transform.rotation*blade,w);
        }

        void SetFrontToe(Transform toe,Vector3 offset,float weight){
            var knee=toe.parent;
            var top=knee.parent;
            var goal=transform.InverseTransformPoint(toe.position)+offset;
            float rest=hipRest.y+top.localPosition.y+knee.localPosition.y+toe.localPosition.y;
            goal.y=Mathf.Max(goal.y,rest);
            var pole=Vector3.ProjectOnPlane(knee.position-top.position,toe.position-top.position);
            new HororaTumble.Limb(top,knee,toe).Reach(transform,goal,transform.InverseTransformDirection(pole),weight,true);
        }

        void SpiderReturn(ReturnMove move,float t,float w,float energy,float sign,float glance){
            float E(float a,float b)=>BiteRamp(t,a,b);
            bool leap=move==ReturnMove.Pounce,web=move==ReturnMove.Web;
            bool brood=move==ReturnMove.Brood,bite=move==ReturnMove.Bite;
            float pull=E(.03f,.54f);
            float arch=Mathf.Sin(Mathf.PI*pull);
            float wave=sign*Mathf.Sin((bite?14:7)*t);
            float lean=leap?15-24*pull:web?8+6*arch:brood?-18*pull:bite?-8-4*arch:9-18*pull;
            float sink=leap?-.145f+.21f*pull:brood?.14f*pull:web?-.096f-.052f*arch:.07f*arch-.05f;
            float spread=leap?.245f:brood?.19f:.105f;
            // The hind legs brace first. Alternate sides before moving the next pair.
            for(int j=0;j<6;j++){
                int pair=j%3,side=j<3?-1:1;
                float delay=.11f*(2-pair)+((pair==1?-side:side)==sign?0:.18f);
                float u=E(delay,delay+.3f);
                float lift=4*u*(1-u);
                spiderFeet[j]=new Vector3(side*spread*(leap?1-u:.83f*u),
                    lift*(brood?.19f:.12f),(.12f*lift-.12f*u)*(pair-1))*energy;
            }
            var left=leftToe.position;
            var right=rightToe.position;
            PoseSpiderBase(new Vector3(.085f*wave,sink,(web?-.1f:.11f)-.23f*pull)*energy,
                new Vector3(lean*.52f,6*wave,4*wave),w);
            chestJoint.localRotation*=Quaternion.Euler(new Vector3(lean*.73f,glance*.3f+7*wave,-5*wave)*w);
            patientHead.localRotation*=Quaternion.Euler(new Vector3(-lean*.74f-7*arch,
                glance*.68f+(bite?21:5)*wave,(bite?11:4)*wave)*w);
            for(int i=0;i<2;i++){
                float side=i==0?1:-1;
                float u=side==sign?pull:E(.16f,.69f);
                float lift=4*u*(1-u);
                var toe=i==0?rightToe:leftToe;
                var offset=transform.InverseTransformVector((i==0?right:left)-toe.position);
                offset+=new Vector3(side*(spread*(1-u)+.16f*lift),
                    (brood?.58f:web?.16f:.32f)*lift,(leap?.11f:.21f)-.34f*u)*energy;
                SetFrontToe(toe,offset,w);
                shoulders[i].localRotation*=Quaternion.Euler(new Vector3((brood?-45:-18)*lift,
                    side*21*u,side*(brood?43:18)*lift)*w);
                elbows[i].localRotation*=Quaternion.Euler(23*lift*w,0,-side*15*w*u);
                wrists[i].localRotation*=Quaternion.Euler(-24*w*u,side*w*12*arch,0);
            }
        }
    }
}
