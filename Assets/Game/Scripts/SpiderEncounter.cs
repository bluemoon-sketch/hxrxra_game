using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class WardMonster {
        internal SpiderNest nest;
        enum SpiderStage { Ground, Melee, Pivot, Volley, Rush, Bite, Regroup, Climbing, Hidden, Brood, Returning }
        SpiderStage spiderStage;
        int broods,shots;
        float stageTime,webReady;
        bool webBound;
        // Compress only the lead-in. Preserve contact windows and the spacing of later strikes.
        static float SpiderWindup(float t,float hit,float dt)=>dt+.2f*Mathf.Clamp(hit-t,0,dt*1.25f);
        Vector3 webLeapFrom,webLeapTo;
        Quaternion pivotFrom,pivotTo;
        const float SpiderPace=1.38f;
        const float WebFirst=.28f,WebInterval=.22f;
        Vector3 takeoff;
        bool BroodDue=>broods<2&&HP*100<=maxHP*(broods==0?66:33);
        SkinnedMeshRenderer spiderSkin;
        internal bool SpiderAbove=>spiderStage>=SpiderStage.Climbing;
        internal bool Bound=>webBound;
        internal bool Feeding=>spiderStage==SpiderStage.Bite;
        internal Vector3 SpiderHead=>patientHead.position;
        Vector3 Spinneret=>hip.TransformPoint(0,.055f,-.51f);
        Transform leftToe,rightToe,leftClaw,rightClaw;
        internal const float FirstClamp=.73f, SecondClamp=1.44f, ThrowAt=2.04f;
        internal float BiteTime=>stageTime;
        HororaTumble webReaction;
        Transform bittenShoulder;
        Vector3 biteSide;
        internal void AimThroat(Transform shoulder,Vector3 side){
            webReaction??=new HororaTumble(tour.player);
            bittenShoulder=shoulder;
            biteSide=side;
        }
        static float BiteRamp(float t,float start,float end)
            =>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        // The rush stops at different distances. Match the front rim of the mouth to
        // the near shoulder after animation sampling, leaving the eight feet planted.
        void PoseThroatBite(){
            if(webReaction==null)return;
            float t=stageTime;
            var victim=tour.player.transform;
            webReaction.WebStruggle(t,Vector3.Dot(biteSide,victim.right)>0?1:-1);
            var bitePoint=bittenShoulder.position+victim.forward*.085f+biteSide*.032f;
            float grip=BiteRamp(t,0,.4f)*(1-BiteRamp(t,1.91f,2.33f));
            float ClampAt(float hit)=>BiteRamp(t,hit-.26f,hit)*(1-BiteRamp(t,hit+.13f,hit+.42f));
            float clamp=Mathf.Max(ClampAt(FirstClamp),ClampAt(SecondClamp));
            var neck=patientHead.parent;
            var chest=neck.parent;
            float sign=Vector3.Dot(biteSide,transform.right)>0?1:-1;
            neck.rotation=Quaternion.AngleAxis(sign*grip*(31-14*clamp),Vector3.up)*neck.rotation;
            var rim=Vector3.Lerp(neck.position,patientHead.position,.51f)+neck.forward*.078f;
            var goal=bitePoint-transform.forward*(.32f*(1-clamp))+Vector3.up*(.065f*(1-clamp));
            chest.position+=Vector3.ClampMagnitude(goal-rim,.32f)*grip;
        }

        void TraceSpider(){
            if(spiderStage==SpiderStage.Melee){PoseSpiderMove();return;}
            PoseSpiderAttack();
            if(Feeding&&webBound)PoseThroatBite();
            if(webBound)tour.player.FitToolToHand(1);
            bool rake=Motion=="AttackPin";
            bool active=attacking&&spiderStage==SpiderStage.Ground&&attackTime>=clips[Motion].length*(strike.start-.13f)
                &&attackTime<=clips[Motion].length*(strike.end+.09f);
            bool leap=attacking&&spiderStage==SpiderStage.Ground&&Motion=="AttackPounce";
            bool flying=leap&&attackTime>=clips[Motion].length*.26f&&attackTime<clips[Motion].length*.48f;
            int mask=flying||active?(Motion=="AttackScythe"?2:3):0;
            nest.Swipe(mask,rake?leftClaw.position:leftToe.position,rake?rightClaw.position:rightToe.position,
                flying?.63f:leap?1.56f:1,leap?Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.25f,.59f,attackTime/clips[Motion].length)):0,
                Spinneret,transform.forward);
        }
        void ResetSpider(){
            nest.ClearGuards();
            spiderFeet??=new Vector3[6];
            supportLegs??=new[]{hip.Find("LegL1"),hip.Find("LegL2"),hip.Find("LegL3"),
                               hip.Find("LegR1"),hip.Find("LegR2"),hip.Find("LegR3")};
            leftToe=hip.Find("LegL0/LegL0Mid/LegL0Tip");
            rightToe=hip.Find("LegR0/LegR0Mid/LegR0Tip");
            leftClaw=hip.Find("Chest/ArmL/ArmLMid/ArmLTip");
            rightClaw=hip.Find("Chest/ArmR/ArmRMid/ArmRTip");
            spiderSkin=GetComponent<SkinnedMeshRenderer>();
            spiderSkin.enabled=true;
            spiderStage=SpiderStage.Ground;
            broods=shots=0;
            pressure=evadeCount=spiderChoice=0;
            pressureUntil=evadeReady=0;
            classicNext=false;
            webReady=0;
            webBound=false;
        }
        void StopSpider(){
            nest.ClearGuards();
            RenderPipelineManager.beginCameraRendering-=DrawSpiderAim;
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
            var previous=spiderStage;
            webBound=attacking=false;
            ChangeStage(SpiderStage.Ground,"Idle");
            cooldown=.54f;
            if(previous==SpiderStage.Returning)StartReturn(ReturnMove.Brood,false);
            else if(previous==SpiderStage.Bite)StartReturn(ReturnMove.Bite,true);
            else if(previous==SpiderStage.Volley)StartReturn(ReturnMove.Web,false);
            webReady=Time.time+7;
            path.Reset();
        }
        bool TryVolley(bool visible,Vector3 delta,float distance){
            if(!visible||cooldown>0||Time.time<webReady||distance>10||distance<1.68f||
               !Clear(tour.player.transform.position,.87f))return false;
            attacking=true;
            shots=0;
            pivotFrom=transform.rotation;
            pivotTo=Quaternion.LookRotation(-delta);
            // In-place volley turn uses alternating diagonal supports.
            ChangeStage(SpiderStage.Pivot,"Idle");
            return true;
        }
        void FireWeb(){
            // Snapshot each aim. Strafing after release always works.
            var p=tour.player;
            var aim=p.transform.position+Vector3.up*(p.Crouched?.67f:1.02f)-Spinneret;
            nest.Shoot(shots++,Spinneret,Vector3.RotateTowards(-transform.forward,aim.normalized,.69f,0));
        }
        void BeginBroodRegroup(){
            if(spiderStage==SpiderStage.Regroup||SpiderAbove)return;
            RenderPipelineManager.beginCameraRendering-=DrawSpiderAim;
            // Only these two hits can interrupt an attack or a volley.
            attacking=contact=webBound=false;
            recover=0;
            ClearDoors();
            StopPounding();
            path.Reset();
            nest.ClearFight();
            ChangeStage(SpiderStage.Regroup,"Idle");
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
                nest.Hatch(broods-1);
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
            if(spiderStage==SpiderStage.Melee&&!Evading){
                dt=SpiderWindup(stageTime,Beats[0],dt);
                if(Flurry&&stageTime<Beats[0])clips[Motion].time=(stageTime+dt)*clips[Motion].speed;
            }
            if(spiderStage==SpiderStage.Volley&&shots==0){
                stageTime+=SpiderWindup(stageTime,clips[Motion].length*WebFirst,dt);
                clips[Motion].time=stageTime;
            }else stageTime+=dt;
            if(SpiderAbove){UpdateBrood(dt);return true;}
            var p=tour.player;
            // Catch a second threshold crossed during the previous retreat.
            if(BroodDue&&spiderStage==SpiderStage.Ground&&!tour.BlockMonsters&&!tour.Hidden)BeginBroodRegroup();
            if(spiderStage==SpiderStage.Regroup){
                if(tour.BlockMonsters||tour.Hidden)return true;
                // Move under the breach before reeling in so no legs cross the slab.
                if(Flat(transform.position-nest.Center).sqrMagnitude>1.6f*1.6f){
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
            if(spiderStage==SpiderStage.Melee){
                if(tour.BlockMonsters||tour.Hidden||tour.MonsterSequence||p.hp<=0)EndSpiderMove();
                else AdvanceSpiderMove(dt);
                return true;
            }
            // The victim is already airborne. Finish the spider's follow-through independently.
            if(Feeding&&!webBound){
                if(stageTime>=clips["AttackBite"].length)GroundSpider();
                return true;
            }
            if(!webBound&&(tour.BlockMonsters||tour.Hidden||p.hp<=0)){
                nest.ClearFight();
                GroundSpider();
                return true;
            }
            var delta=Flat(p.transform.position-transform.position);
            if(spiderStage==SpiderStage.Pivot){
                const float pivotDuration=.31f;
                transform.rotation=Quaternion.Slerp(pivotFrom,pivotTo,Mathf.SmoothStep(0,1,stageTime/pivotDuration));
                if(stageTime>=pivotDuration)ChangeStage(SpiderStage.Volley,"AttackWeb");
            }else if(spiderStage==SpiderStage.Volley){
                float phase=stageTime/clips["AttackWeb"].length;
                while(shots<3&&phase>=WebFirst+WebInterval*shots)FireWeb();
                if(nest.AdvanceShots(dt)&&p.CanBeDrained){
                    nest.StopShots();
                    path.Reset();
                    webBound=true;
                    ChangeStage(SpiderStage.Rush,"Walk");
                    clips[Motion].speed=2.7f*SpiderPace;
                    tour.StartCoroutine(tour.SpiderBinding(this,spiderBite,spiderBitePull));
                }else if(phase>=1&&!nest.InFlight)GroundSpider();
            }else if(spiderStage==SpiderStage.Rush){
                if(!webBound||p.hp<=0){GroundSpider();return true;}
                var target=p.transform.position;
                // If furniture stops the rush, vault to the nearest open bite position.
                const float vaultAt=1.75f;
                if(stageTime>=vaultAt){
                    if(stageTime-dt<vaultAt){
                        webLeapFrom=transform.position;
                        webLeapTo=target-delta.normalized*1.07f;
                        for(int i=0;i<16;i++){
                            int stepAngle=(i%2==0?1:-1)*((i+1)/2);
                            var tile=target-Quaternion.Euler(0,stepAngle*22.5f,0)*delta.normalized*1.07f;
                            if(!ClearLanding(tile)||Physics.Linecast(tile+Vector3.up*.84f,target+Vector3.up*.84f,1,QueryTriggerInteraction.Ignore))continue;
                            webLeapTo=tile;
                            break;
                        }
                    }
                    float u=Mathf.Clamp01((stageTime-vaultAt)/.45f);
                    transform.position=Vector3.Lerp(webLeapFrom,webLeapTo,u)+Vector3.up*(4*u*(1-u));
                    Turn(Flat(target-webLeapTo),dt*2);
                    if(u>=1)ChangeStage(SpiderStage.Bite,"AttackBite");
                    return true;
                }
                var step=Flat(path.Next(transform.position,target)-transform.position);
                Turn(step,dt*1.8f);
                if(delta.magnitude<=1.29f&&Clear(target,.84f)){
                    if(Vector3.Dot(delta.normalized,transform.forward)>.94f)
                        ChangeStage(SpiderStage.Bite,"AttackBite");
                }else if(Vector3.Dot(step.normalized,transform.forward)>.68f)
                    body.Move(Vector3.ClampMagnitude(step,Mathf.Min(dt*7.4f*SpiderPace,Mathf.Max(0,delta.magnitude-1.07f)))+Vector3.down*(2*dt));
            }
            return true;
        }
        internal void CutSilk(bool throwing=false){
            webReaction=null;
            bittenShoulder=null;
            webBound=false;
            if(nest)nest.ReleaseWrap();
            if(!throwing&&(spiderStage is SpiderStage.Rush or SpiderStage.Bite))GroundSpider();
        }
    }
    public sealed partial class HospitalTour {
        internal IEnumerator SpiderBinding(WardMonster hunter,AudioClip biteSound,AudioClip pullSound){
            if(InSequence||oxygenSequence){hunter.CutSilk();yield break;}
            InSequence=oxygenSequence=true;
            player.PrepareForBite();
            player.ShowEquipment(true);
            var victim=player.transform;
            var view=player.view.transform;
            var start=view.position;
            EnsureBiteInk();
            var splashes=new DrainPrompt(player.view,biteInk);
            var fill=new GameObject("Silk bounce").AddComponent<Light>();
            fill.color=new Color(.70f,.84f,.96f);fill.range=3.8f;fill.intensity=2.9f;
            float time=0,bite=0;
            int bites=0;
            SpiderThroat throat=null;
            Vector3 offset=Vector3.zero;
            try{
                while(hunter&&hunter.isActiveAndEnabled&&hunter.Bound&&!ending&&player.hp>0){
                    float dt=Time.deltaTime;
                    time+=dt;
                    var axis=Vector3.ProjectOnPlane(hunter.transform.position-victim.position,Vector3.up).normalized;
                    victim.rotation=Quaternion.RotateTowards(victim.rotation,Quaternion.LookRotation(axis),dt*490);
                    if(!hunter.Feeding){
                        if(time>0&&Mathf.FloorToInt(time*2.2f)!=Mathf.FloorToInt((time-dt)*2.2f))player.Struggle();
                    }else{
                        bite=hunter.BiteTime;
                        if(throat==null){
                            throat=new SpiderThroat(hunter);
                            player.Animate("Idle",.12f);
                        }
                        float Rise(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,bite));
                        float Jaw(float at)=>Rise(at-.48f,at-.22f)*(1-.86f*Rise(at-.105f,at+.025f));
                        const float first=WardMonster.FirstClamp,second=WardMonster.SecondClamp;
                        float stretch=Rise(.04f,.42f)*(1-Rise(1.76f,WardMonster.ThrowAt));
                        float open=Mathf.Max(Jaw(first),Jaw(second))*(1-Rise(1.63f,1.89f));
                        throat.Pose(stretch,open);
                        var near=Vector3.Cross(Vector3.up,axis);
                        if(Vector3.Dot(near,offset)<0)near=-near;
                        var shoulder=Vector3.Dot(near,victim.right)>0?arm:player.leftShoulder;
                        var contact=shoulder.position+axis*.085f+near*.032f;
                        player.webGrip=Rise(0,.38f)*(1-Rise(1.89f,WardMonster.ThrowAt));
                        hunter.AimThroat(shoulder,near);
                        while(bites<2&&player.hp>0&&bite>=(bites==0?first:second)){
                            player.WardDamage(bites==0?biteSound:pullSound,12);
                            bloodAt=Time.time;
                            hunter.nest.Burst(contact,.53f,true);
                            bites++;
                        }
                        if(bites==2&&player.hp>0&&bite>=WardMonster.ThrowAt){
                            hunter.CutSilk(throwing:true);
                            FilmSound("WardAudio/SpiderLift",.62f);
                            yield return ThrowAfterBite(hunter,fill,offset,victim.rotation,
                                t=>{
                                    biteInk.SetFloat("_Age",Time.time-bloodAt);
                                    float pant=Mathf.SmoothStep(0,1,t/.23f)*(1-Mathf.SmoothStep(0,1,(t-.27f)/.49f));
                                    throat.Pose(.21f*pant,.38f*pant);
                                },true);
                            player.yaw=victim.eulerAngles.y;
                            break;
                        }
                    }
                    hunter.nest.Wrap(victim,time,Mathf.InverseLerp(1.85f,WardMonster.ThrowAt,bite));
                    biteInk.SetFloat("_Age",BloodOnScreen?Time.time-bloodAt:10);
                    biteInk.SetFloat("_Aspect",player.view.aspect);
                    biteInk.SetFloat("_Seed",BloodOnScreen?Mathf.Repeat(bloodAt,1):0);
                    float close=Mathf.SmoothStep(0,1,bite/.48f)*(1-Mathf.SmoothStep(0,1,(bite-1.85f)/.55f));
                    var focus=victim.position+Vector3.up*(1.05f+.21f*close)+axis*(.43f-.16f*close);
                    float Room(Vector3 dir)=>Physics.SphereCast(focus,.16f,dir,out var hit,2.35f,1,QueryTriggerInteraction.Ignore)
                        ?Mathf.Max(.16f,hit.distance-.06f):2.35f;
                    if(offset==Vector3.zero){
                        var side=Vector3.Cross(Vector3.up,axis);
                        offset=(side*(Room(side)>Room(-side)?1:-1)-axis*.42f+Vector3.up*.17f).normalized;
                    }
                    float kick=BloodOnScreen?Mathf.Exp(-12*(Time.time-bloodAt)):0;
                    var dest=focus+offset*(Room(offset)*(1-.39f*close));
                    view.position=Vector3.Lerp(start,dest,Mathf.SmoothStep(0,1,time/.23f));
                    view.LookAt(focus+Vector3.up*(.052f*kick*Mathf.Sin(time*89)));
                    view.Rotate(0,0,4*kick);
                    fill.transform.position=Vector3.Lerp(view.position,focus,.36f)+Vector3.up*.53f;
                    yield return null;
                }
            }finally{
                player.webGrip=0;
                throat?.Dispose();
                if(hunter&&hunter.Bound)hunter.CutSilk();
                splashes.Dispose();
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
