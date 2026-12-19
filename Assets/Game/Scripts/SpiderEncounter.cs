using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class WardMonster {
        internal SpiderNest nest;
        enum SpiderStage { Ground, Pivot, Volley, Rush, Bite, Climbing, Hidden, Brood, Returning }
        SpiderStage spiderStage;
        int broods,shots;
        float stageTime,webReady;
        bool silkCaught,webBound;
        Quaternion pivotFrom,pivotTo;
        Vector3 takeoff;
        SkinnedMeshRenderer spiderSkin;
        internal bool SpiderAbove=>spiderStage>=SpiderStage.Climbing;
        internal bool Bound=>webBound;
        internal bool Feeding=>spiderStage==SpiderStage.Bite;
        internal Vector3 SpiderHead=>patientHead.position;
        Vector3 Spinneret=>hip.TransformPoint(0,.055f,-.51f);
        Transform leftToe,rightToe,leftClaw,rightClaw;
        void TraceSpider(){
            bool rake=Motion=="AttackPin";
            bool active=attacking&&spiderStage==SpiderStage.Ground&&attackTime>=clips[Motion].length*(strike.start-.13f)
                &&attackTime<=clips[Motion].length*(strike.end+.09f);
            nest.Swipe(active,rake?leftClaw.position:leftToe.position,rake?rightClaw.position:rightToe.position);
        }
        void ResetSpider(){
            leftToe=hip.Find("LegL0/LegL0Mid/LegL0Tip");
            rightToe=hip.Find("LegR0/LegR0Mid/LegR0Tip");
            leftClaw=hip.Find("Chest/ArmL/ArmLMid/ArmLTip");
            rightClaw=hip.Find("Chest/ArmR/ArmRMid/ArmRTip");
            spiderSkin=GetComponent<SkinnedMeshRenderer>();
            spiderSkin.enabled=true;
            spiderStage=SpiderStage.Ground;
            broods=shots=0;
            webReady=0;
            webBound=silkCaught=false;
        }
        void StopSpider(){
            if(SpiderAbove)transform.position=takeoff;
            if(spiderSkin)spiderSkin.enabled=true;
            webBound=false;
            spiderStage=SpiderStage.Ground;
            nest.ClearFight();
        }
        void ChangeStage(SpiderStage stage,string motion){
            stageTime=0;
            spiderStage=stage;
            Play(motion,.09f,true);
        }
        void GroundSpider(){
            webBound=attacking=false;
            ChangeStage(SpiderStage.Ground,"Idle");
            cooldown=.69f;
            webReady=Time.time+7;
            path.Reset();
        }
        bool TryVolley(bool visible,Vector3 delta,float distance){
            if(!visible||cooldown>0||Time.time<webReady||distance>10||distance<1.68f||
               !Clear(tour.player.transform.position,.87f))return false;
            attacking=true;
            shots=0;
            silkCaught=false;
            pivotFrom=transform.rotation;
            pivotTo=Quaternion.LookRotation(-delta);
            ChangeStage(SpiderStage.Pivot,"Walk");
            clips[Motion].speed=1.7f;
            return true;
        }
        void Ascend(){
            broods++;
            takeoff=transform.position;
            ClearDoors();
            StopPounding();
            recover=0;
            attacking=contact=false;
            nest.ClearFight();
            body.enabled=false;
            ChangeStage(SpiderStage.Climbing,"Ascend");
        }
        void UpdateBrood(float dt){
            var high=nest.AboveHole;
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,stageTime));
            if(spiderStage==SpiderStage.Climbing){
                float lift=Ease(.44f,1.62f);
                transform.position=nest.Flight(takeoff,lift);
                if(stageTime>.14f)nest.Tether(Spinneret,Ease(.14f,.43f),1-lift);
                if(stageTime<clips["Ascend"].length)return;
                spiderSkin.enabled=false;
                ChangeStage(SpiderStage.Hidden,"Idle");
                nest.EggSound(false);
            }else if(spiderStage==SpiderStage.Hidden){
                nest.PulseEggs(stageTime/3);
                if(stageTime<3)return;
                nest.Hatch();
                ChangeStage(SpiderStage.Brood,"Idle");
            }else if(spiderStage==SpiderStage.Brood){
                if(stageTime<5){nest.Swarm(dt,stageTime);return;}
                nest.Despawn();
                takeoff=nest.SafeLanding(nest.Center,tour.player.transform.position);
                transform.position=high;
                spiderSkin.enabled=true;
                ChangeStage(SpiderStage.Returning,"Descend");
            }else{
                float down=Ease(.06f,1.19f);
                transform.position=nest.Flight(takeoff,1-down);
                nest.Tether(Spinneret,1,1-Ease(1.09f,1.39f));
                if(stageTime>=1.16f&&!contact){
                    contact=true;
                    nest.Burst(takeoff+Vector3.up*.12f,1.3f);
                    nest.LandingSound(takeoff,spiderLand);
                }
                if(stageTime<clips["Descend"].length)return;
                transform.position=takeoff;
                body.enabled=true;
                GroundSpider();
            }
        }
        bool UpdateSpider(float dt){
            if(nest.Introducing)return true;
            stageTime+=dt;
            if(SpiderAbove){UpdateBrood(dt);return true;}
            var p=tour.player;
            // Integer comparisons avoid re-triggering a threshold on the next hit.
            if(broods<2&&HP*100<=maxHP*(broods==0?66:33)&&!tour.BlockInput&&!tour.Hidden){
                // Move under the breach before reeling in so no legs cross the slab.
                if(Flat(transform.position-nest.Center).sqrMagnitude>1.6f*1.6f){
                    if(spiderStage!=SpiderStage.Ground||attacking){
                        nest.ClearFight();
                        GroundSpider();
                    }
                    var goal=nest.Center;
                    var toward=Flat(goal-transform.position).normalized;
                    var obstacle=Flat(p.transform.position-transform.position);
                    float forward=Vector3.Dot(obstacle,toward);
                    if(forward>0&&forward<1.5f&&(obstacle-toward*forward).sqrMagnitude<.83f*.83f){
                        var right=Vector3.Cross(Vector3.up,toward);
                        goal=transform.position+toward*.34f+right*(Vector3.Dot(obstacle,right)>0?-1:1);
                    }
                    MoveToward(goal,dt);
                    return true;
                }
                Ascend();
                return true;
            }
            if(spiderStage==SpiderStage.Ground)return false;
            if(!webBound&&(tour.BlockInput||tour.Hidden||p.hp<=0)){
                nest.ClearFight();
                GroundSpider();
                return true;
            }
            var delta=Flat(p.transform.position-transform.position);
            if(spiderStage==SpiderStage.Pivot){
                transform.rotation=Quaternion.Slerp(pivotFrom,pivotTo,Mathf.SmoothStep(0,1,stageTime/.47f));
                if(stageTime>=.47f)ChangeStage(SpiderStage.Volley,"AttackWeb");
            }else if(spiderStage==SpiderStage.Volley){
                float phase=stageTime/clips["AttackWeb"].length;
                while(shots<3&&phase>=.28f+.22f*shots){
                    // Snapshot each aim. Strafing after release always works.
                    var aim=p.transform.position+Vector3.up*(p.Crouched?.67f:1.02f)-Spinneret;
                    var forward=-transform.forward;
                    aim=Vector3.RotateTowards(forward,aim.normalized,.69f,0);
                    nest.Shoot(shots++,Spinneret,aim);
                }
                if(nest.AdvanceShots(dt,webBound)&&!silkCaught&&p.CanBeDrained){
                    webBound=silkCaught=true;
                    tour.StartCoroutine(tour.SpiderBinding(this,spiderBite));
                }
                if(phase>=1&&(!nest.InFlight||webBound)){
                    if(webBound){
                        nest.StopShots();
                        path.Reset();
                        ChangeStage(SpiderStage.Rush,"Walk");
                        clips[Motion].speed=2.7f;
                    }else GroundSpider();
                }
            }else if(spiderStage==SpiderStage.Rush){
                if(!webBound||stageTime>3.1f){GroundSpider();return true;}
                var target=p.transform.position;
                var step=Flat(path.Next(transform.position,target)-transform.position);
                Turn(step,dt*1.8f);
                if(delta.magnitude<=1.29f&&Clear(target,.84f)){
                    if(Vector3.Dot(delta.normalized,transform.forward)>.94f)
                        ChangeStage(SpiderStage.Bite,"AttackBite");
                }else if(Vector3.Dot(step.normalized,transform.forward)>.68f)
                    body.Move(Vector3.ClampMagnitude(step,Mathf.Min(dt*7.4f,Mathf.Max(0,delta.magnitude-1.07f)))+Vector3.down*(2*dt));
            }else if(Feeding&&stageTime>=clips["AttackBite"].length)GroundSpider();
            return true;
        }
        internal void CutSilk(){
            webBound=false;
            if(nest)nest.ReleaseWrap();
            if(spiderStage is SpiderStage.Rush or SpiderStage.Bite)GroundSpider();
        }
    }
    public sealed partial class HospitalTour {
        internal IEnumerator SpiderBinding(WardMonster hunter,AudioClip sound){
            if(InSequence||oxygenSequence){hunter.CutSilk();yield break;}
            InSequence=oxygenSequence=true;
            struggleTaps=lastTap=0;pressedAt=-10;
            player.PrepareForBite();
            var victim=player.transform;
            var view=player.view.transform;
            var start=view.position;
            if(!biteInk)biteInk=new Material(Resources.Load<Shader>("MatronBlood"));
            var prompt=new DrainPrompt(player.view,biteInk,hidePrompt,Binding(Key.A),Binding(Key.D));
            var fill=new GameObject("Silk bounce").AddComponent<Light>();
            fill.color=new Color(.70f,.84f,.96f);fill.range=3.8f;fill.intensity=2.9f;
            float time=0,bite=0;
            int bites=0;
            Vector3 offset=Vector3.zero;
            try{
                while(hunter&&hunter.isActiveAndEnabled&&hunter.Bound&&!ending&&player.hp>0){
                    float dt=Time.deltaTime;
                    time+=dt;
                    var axis=Vector3.ProjectOnPlane(hunter.transform.position-victim.position,Vector3.up).normalized;
                    victim.rotation=Quaternion.RotateTowards(victim.rotation,Quaternion.LookRotation(axis),dt*490);
                    if(!hunter.Feeding){
                        ReadEscape();
                        if(struggleTaps>=EscapeTaps)break;
                        if(time>0&&Mathf.FloorToInt(time*2.2f)!=Mathf.FloorToInt((time-dt)*2.2f))player.Struggle();
                        prompt.Update(head.position,hunter.SpiderHead,time,lastTap,Time.time-pressedAt);
                    }else{
                        prompt.HideKeys();
                        bite+=dt;
                        if(bites<2&&bite>=(bites==0?.73f:1.44f)){
                            player.WardDamage(sound,12);
                            player.Struggle();bloodAt=Time.time;
                            hunter.nest.Burst(victim.position+Vector3.up*1.22f+axis*.17f,.53f,true);
                            bites++;
                        }
                    }
                    hunter.nest.Wrap(victim,time,struggleTaps/(float)EscapeTaps);
                    biteInk.SetFloat("_Age",BloodOnScreen?Time.time-bloodAt:10);
                    biteInk.SetFloat("_Aspect",player.view.aspect);
                    biteInk.SetFloat("_Seed",BloodOnScreen?Mathf.Repeat(bloodAt,1):0);
                    var focus=victim.position+Vector3.up*1.05f+axis*.43f;
                    float Room(Vector3 dir)=>Physics.SphereCast(focus,.16f,dir,out var hit,2.35f,1,QueryTriggerInteraction.Ignore)
                        ?Mathf.Max(.16f,hit.distance-.06f):2.35f;
                    if(offset==Vector3.zero){
                        var side=Vector3.Cross(Vector3.up,axis);
                        offset=(side*(Room(side)>Room(-side)?1:-1)-axis*.42f+Vector3.up*.17f).normalized;
                    }
                    float kick=BloodOnScreen?Mathf.Exp(-12*(Time.time-bloodAt)):0;
                    var dest=focus+offset*(Room(offset)*(1-.22f*Mathf.SmoothStep(0,1,bite*2)));
                    view.position=Vector3.Lerp(start,dest,Mathf.SmoothStep(0,1,time/.23f));
                    view.LookAt(focus+Vector3.up*(.052f*kick*Mathf.Sin(time*89)));
                    view.Rotate(0,0,4*kick+lastTap*2*Mathf.Exp(-12*(Time.time-pressedAt)));
                    fill.transform.position=Vector3.Lerp(view.position,focus,.36f)+Vector3.up*.53f;
                    yield return null;
                }
            }finally{
                if(hunter)hunter.CutSilk();
                prompt.Dispose();
                Destroy(fill.gameObject);
                oxygenSequence=false;
                if(!ending&&player.hp>0){
                    InSequence=false;
                    player.Animate("Idle",.12f);
                    player.ShowEquipment(true);
                    player.flashlight.enabled=player.lightOn;
                    player.PlaceCamera(1);
                }
            }
        }
    }
}
