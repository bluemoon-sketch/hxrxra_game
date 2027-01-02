using UnityEngine;
using UnityEngine.Rendering;

namespace Ponyeo {
    public sealed partial class WardMonster {
        // The roster's parent shares the floor plan's local X/Z coordinates.
        // Standalone preview actors have no assigned room.
        internal Rect theatreBounds;
        bool OutsideTheatre(){
            if(theatreBounds.width<=0)return false;
            if(tour.level!=1)return true;
            var p=transform.parent.InverseTransformPoint(tour.player.transform.position);
            return !theatreBounds.Contains(new Vector2(p.x,p.z));
        }

        void PatrolTheatre(float dt){
            if(Pursuing||attacking||surgeonChain!=null||throwingBottle||closedDoors.Count>0||sweep!=Sweep.None){
                ClearDoors();
                path.Reset();
                Pursuing=attacking=contact=false;
                CancelSurgery();
                recover=idle=0;
                Play("Idle",.1f,true);
            }
            if(tour.BlockMonsters)return;
            cooldown-=dt;
            FollowRoute(dt);
        }

        // Stop the entire controller inside the room even if a committed
        // rush misses the player or a grab pulls towards the open threshold.
        Vector3 TheatrePoint(Vector3 world,float inset){
            if(theatreBounds.width<=0)return world;
            var frame=transform.parent;
            var p=frame.InverseTransformPoint(world);
            p.x=Mathf.Clamp(p.x,theatreBounds.xMin+inset,theatreBounds.xMax-inset);
            p.z=Mathf.Clamp(p.z,theatreBounds.yMin+inset,theatreBounds.yMax-inset);
            return frame.TransformPoint(p);
        }
        void MoveInTheatre(Vector3 step){
            body.Move(TheatrePoint(transform.position+step,body.radius)-transform.position);
        }

        void CancelSurgery(){
            returnMove=ReturnMove.None;
            CancelBottle();
            if(dose!=null)dose.cancelled=true;
            CancelSpotlight();
            surgeonChain=null;
            RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
        }

        // Reuse the baked contact poses. A new tool starts winding up during the
        // previous tool's follow-through, without restarting the attack voice.
        static readonly string[] chargeCuts={"AttackScalpel","AttackForceps","AttackHeavySaw","AttackScalpel","AttackHeavyCross"};
        static readonly string[] counterCuts={"AttackScalpel","AttackHeavySaw","AttackScalpel"};
        static readonly string[] huntCuts={"AttackForceps","AttackScalpel","AttackForceps","AttackHeavySaw","AttackSawReturn"};
        static readonly float[] chargeTimes={.55f,.77f,.99f,1.21f,1.43f};
        static readonly float[] lateChargeTimes={.55f,.77f,1.10f,1.32f,1.54f};
        static readonly float[] counterTimes={.23f,.42f,.61f};
        static readonly float[] lateCounterTimes={.23f,.42f,.705f};
        static readonly float[] huntTimes={.43f,.81f,1.19f,1.85f,2.54f};
        static readonly float[] lateHuntTimes={.43f,.81f,1.19f,2.14f,2.71f};
        // Keep the saw cocked through beat three while the empty hand strikes.
        static readonly string[] staggerCuts={"AttackScalpel","AttackForceps","AttackHeavySaw","AttackHeavySaw"};
        static readonly float[] staggerTimes={.35f,.65f,1.35f,2.10f};
        // A 300 ms beat, then a half-beat delay on the third stab and a two-beat cross.
        static readonly string[] crossCuts={"AttackForceps","AttackScalpel","AttackForceps","AttackHeavyCross"};
        static readonly float[] crossTimes={.35f,.65f,1.10f,1.70f};
        static readonly string[] pivotCuts={"AttackHeavySaw"};

        // Pick once, when a combo actually starts. Each pair includes both rhythms,
        // with a shuffled order after the first pair and no mid-swing rerolls.
        struct RhythmPair {
            int count;
            bool alternate;
            public bool Next(){
                if((count&1)==0)alternate=count>0&&Random.value<.5f;
                else alternate=!alternate;
                count++;
                return alternate;
            }
        }
        RhythmPair chargeRhythm,counterRhythm,huntRhythm,closeRhythm;
        float[] cutTimes;
        const float ChargeReach=1.62f,ChargeTravel=3.96f,ChargeWidth=.89f;
        const float CounterReach=1.36f,ChargeWindup=.36f;
        static readonly float CounterCos=Mathf.Cos(68*Mathf.Deg2Rad);
        string[] surgeonChain;
        int cutIndex;
        int heldCut;
        StrikeAudio cutAudio;
        float nextCharge,nextCounter,nextHunt,chargeLimit,chargeTravel,strideTravel;
        bool SecondPhase=>halfGrabUsed&&HP<=maxHP/2;
        bool CrossFinish=>surgeonChain==crossCuts;
        bool Offbeat=>surgeonChain==staggerCuts||CrossFinish;
        bool PerCutWarning=>Shoving||Hunting||Offbeat||Pivoting||surgeonChain==counterCuts&&cutTimes==lateCounterTimes;
        bool Pivoting=>surgeonChain==pivotCuts;
        float nextOffbeat;
        Quaternion pivotStart;
        bool Hunting=>surgeonChain==huntCuts;
        bool WideCut=>Hunting&&cutIndex>=3;
        float ArcReach=>Shoving?ShoveReach:Pivoting?2.6f:Offbeat?(cutIndex<3?1.72f:CrossFinish?1.91f:2.24f):
            Hunting?(WideCut?2.23f:1.67f):CounterReach;
        float ArcCos=>Pivoting?Mathf.Cos(135*Mathf.Deg2Rad):
            Offbeat?Mathf.Cos((cutIndex<3?38:CrossFinish?76:51)*Mathf.Deg2Rad):
            Hunting?Mathf.Cos((WideCut?78:31)*Mathf.Deg2Rad):CounterCos;
        float CutAt(int index)=>Pivoting?.6f:cutTimes[index];
        public const float SurgeonWalkStep=.56f,SurgeonRunStep=.91f,SurgeonRunStance=.73f;
        AnimationState surgeonStride;
        void MoveSurgeonFeet(float speed){
            bool run=speed>(Motion=="Run"?1.24f:1.52f);
            string gait=run?"Run":"Walk";
            if(Motion!=gait){
                Play(gait,.09f);
                leftFoot=rightFoot=default;
            }
            var state=clips[gait];
            state.speed=state.length*speed/(2*(run?SurgeonRunStep:SurgeonWalkStep));
        }

        void PlantSurgeonFeet(){
            if(Time.deltaTime<=0)return;
            bool overlay=surgeonStride!=null&&surgeonStride.enabled&&surgeonStride.weight>.5f;
            if(!overlay&&Motion is not ("Walk" or "Run")){
                leftFoot=rightFoot=default;
                return;
            }
            var state=overlay?surgeonStride:clips[Motion];
            float phase=2*Mathf.Repeat(state.normalizedTime,1);
            float stance=state.clip.name=="Run"?SurgeonRunStance:1;
            leftFoot.Pose(hip,"LegL0",phase,stance);
            rightFoot.Pose(hip,"LegR0",Mathf.Repeat(phase+1,2),stance);
        }
        bool RushingSurgeon=>surgeonChain==chargeCuts;
        float FirstCut=>CutAt(0);

        bool TrySurgeonCombo(Vector3 delta){
            float distance=delta.magnitude;
            bool rush=distance>=2.28f;
            bool far=distance>SurgeonFarRange;
            bool hunt=!rush&&distance>CounterReach;
            bool offbeat=SecondPhase&&!rush&&distance<=1.72f&&Time.time>=nextOffbeat;
            bool follow=SecondPhase&&rushNextAtRange&&rush;
            bool rushBlocked=far||follow ? (!rushNextAtRange||distance>=PursuitSight)
                                 : (distance>ChargeTravel+ChargeReach||Time.time<nextCharge);
            if(cooldown>0||recover>0||tour.BlockMonsters||tour.Hidden||tour.player.hp<=0||
               !offbeat&&(rush?rushBlocked:
                     hunt?Time.time<nextHunt:Time.time<nextCounter)||
               Vector3.Dot(transform.forward,delta.normalized)<(rush?.985f:.55f)||
               !Clear(tour.player.transform.position,.73f)||!tour.SoundPathOpen(transform.position))return false;

            strikeOrigin=transform.position;
            strikeForward=rush?delta.normalized:transform.forward;
            transform.rotation=Quaternion.LookRotation(strikeForward);
            if(rush){
                chargeTravel=far||follow?distance-.87f:ChargeTravel;
                chargeLimit=chargeTravel+ChargeReach;
                if(theatreBounds.width>0){
                    var frame=transform.parent;
                    var origin=frame.InverseTransformPoint(strikeOrigin);
                    var dir=frame.InverseTransformVector(strikeForward);
                    if(dir.z>.0001f)chargeLimit=Mathf.Min(chargeLimit,(theatreBounds.yMax-origin.z)/dir.z);
                }
                if(Physics.Raycast(strikeOrigin+Vector3.up*.73f,strikeForward,out var hit,
                                   chargeLimit,1,QueryTriggerInteraction.Ignore))chargeLimit=hit.distance;
                surgeonChain=chargeCuts;
                cutTimes=chargeRhythm.Next()?lateChargeTimes:chargeTimes;
                nextCharge=Time.time+7;
                rushNextAtRange=false;
            }else if(offbeat){
                surgeonChain=closeRhythm.Next()?staggerCuts:crossCuts;
                cutTimes=CrossFinish?crossTimes:staggerTimes;
                nextOffbeat=Time.time+9;
            }else if(hunt){
                surgeonChain=huntCuts;
                cutTimes=huntRhythm.Next()?lateHuntTimes:huntTimes;
                nextHunt=Time.time+8;
                if(!clips.GetClip("AttackSawReturn"))clips.AddClip(clips.GetClip("AttackHeavySaw"),"AttackSawReturn");
            }else{
                surgeonChain=counterCuts;
                cutTimes=counterRhythm.Next()?lateCounterTimes:counterTimes;
                nextCounter=Time.time+4.2f;
            }
            if(SecondPhase&&BottleReady&&(RushingSurgeon||Hunting))BeginVolley(3);
            if(!rush)shovePrimed=true;
            strideTravel=0;
            cutIndex=0;
            attacking=true;
            contact=false;
            attackTime=0;
            Play(surgeonChain[0],.055f,true);
            ArmCutWarning();
            return true;
        }

        void ArmCutWarning(){
            heldCut=-1;
            cutAudio??=new StrikeAudio();
            PrepareCutAudio();
            // The same floor shader and projection as the Warden, without its impact pass.
            if(!warning)warning=new Material(Resources.Load<Shader>("WardenWarning"));
            var floor=strikeOrigin;
            floor.y+=.055f;
            warning.SetTexture("_Clearance",Texture2D.whiteTexture);
            warning.SetVector("_Origin",floor);
            warning.SetVector("_Forward",strikeForward);
            warning.SetVector("_Zone",new Vector4(CounterReach,ChargeWidth,RushingSurgeon?chargeLimit:1,RushingSurgeon?1:0));
            warning.SetFloat("_SwipeCos",RushingSurgeon?-1:CounterCos);
            warning.SetFloat("_ImpactTime",-1);
            RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
            RenderPipelineManager.beginCameraRendering+=DrawSurgeonWarning;
        }

        void DrawSurgeonWarning(ScriptableRenderContext context,Camera camera){
            if(!attacking||HP<=0||surgeonChain==null||!warning||camera!=tour.player.view||tour.MonsterSequence)return;
            if(cutIndex>=surgeonChain.Length)return;
            if(PerCutWarning){
                float start=cutIndex==0?0:CutAt(cutIndex-1)+.075f;
                if(attackTime<start)return;
                warning.SetVector("_Origin",transform.position+Vector3.up*.055f);
                warning.SetVector("_Forward",Pivoting?strikeForward:transform.forward);
                warning.SetVector("_Zone",new Vector4(ArcReach,1,1,0));
                warning.SetFloat("_SwipeCos",ArcCos);
                warning.SetFloat("_Progress",Mathf.InverseLerp(start,CutAt(cutIndex),attackTime));
            }else warning.SetFloat("_Progress",Mathf.Clamp01(attackTime/(RushingSurgeon?ChargeWindup:FirstCut)));
            var center=RushingSurgeon?strikeOrigin+strikeForward*(chargeLimit*.5f):strikeOrigin;
            var draw=new RenderParams(warning){
                camera=tour.player.view,worldBounds=new Bounds(center,Vector3.one*13),receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6);
        }

        void MoveSurgeon(float from,float to){
            if(Pivoting){
                transform.rotation=Quaternion.Slerp(pivotStart,Quaternion.LookRotation(strikeForward),Mathf.SmoothStep(0,1,to/.38f));
                return;
            }
            if((Hunting||Offbeat)&&cutIndex<surgeonChain.Length){
                var d=Flat(tour.player.transform.position-transform.position);
                float lockLead=Offbeat&&cutIndex==3?.34f:WideCut?(cutTimes==lateHuntTimes?.29f:.19f):.095f;
                float dt=Mathf.Max(0,Mathf.Min(CutAt(cutIndex)-lockLead,to)-from);
                if(dt>0&&d.sqrMagnitude>.01f)
                    transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),(WideCut?115:160)*dt);
                strikeForward=transform.forward;
                var before=transform.position;
                if(Vector3.Dot(strikeForward,d)>.98f)
                    MoveInTheatre(strikeForward*Mathf.Min(dt*.88f,d.magnitude-.98f));
                Stride(Flat(transform.position-before).magnitude,to-from);
                return;
            }
            if(!RushingSurgeon||to<=ChargeWindup)return;
            // A delayed saw slows the stride, not the distance travelled at each cut.
            float Travel(float t){
                if(t<FirstCut)return 1.1f*Mathf.InverseLerp(ChargeWindup,FirstCut,t);
                for(int i=1;i<chargeCuts.Length;i++){
                    if(t>CutAt(i))continue;
                    float beat=i-1+Mathf.InverseLerp(CutAt(i-1),CutAt(i),t);
                    return Mathf.Lerp(1.1f,chargeTravel,beat/(chargeCuts.Length-1));
                }
                return chargeTravel;
            }
            float step=Travel(to)-Travel(from);
            if(step<=0)return;
            // Keep the original line even if the player sidesteps. Don't slide along a wall.
            float along=Vector3.Dot(transform.position-strikeOrigin,strikeForward);
            var delta=Flat(tour.player.transform.position-transform.position);
            float ahead=Vector3.Dot(delta,strikeForward);
            step=Mathf.Min(step,chargeLimit-ChargeReach-along);
            if(ahead>=0&&Mathf.Abs(Vector3.Dot(delta,transform.right))<=ChargeWidth)
                step=Mathf.Min(step,ahead-.87f);
            var start=transform.position;
            if(step>0)MoveInTheatre(strikeForward*step);
            float moved=Vector3.Dot(transform.position-start,strikeForward);
            if(moved<step*.65f)chargeLimit=along+moved+ChargeReach;
            Stride(moved,to-from);
        }

        void Stride(float moved,float dt){
            strideTravel+=moved;
            bool slow=Hunting||Offbeat;
            string name=slow?"HuntSteps":"RushSteps";
            if(surgeonStride==null||surgeonStride.name!=name){
                if(surgeonStride!=null)surgeonStride.enabled=false;
                if(!clips.GetClip(name))clips.AddClip(clips.GetClip(slow?"Walk":"Run"),name);
                surgeonStride=clips[name];
                surgeonStride.layer=1;
                surgeonStride.speed=0;
                surgeonStride.weight=0;
                surgeonStride.AddMixingTransform(hip.Find("LegR0"));
                surgeonStride.AddMixingTransform(hip.Find("LegL0"));
            }
            surgeonStride.enabled=true;
            surgeonStride.normalizedTime=Mathf.Repeat(strideTravel/(2*(slow?SurgeonWalkStep:SurgeonRunStep)),1);
            surgeonStride.weight=Mathf.MoveTowards(surgeonStride.weight,moved>.0001f?1:0,dt*13);
        }

        bool FistBeat=>surgeonChain==staggerCuts&&cutIndex==2;
        bool sawWhooshPending;
        bool SawCut=>!FistBeat&&surgeonChain[cutIndex] is "AttackHeavySaw" or "AttackSawReturn";
        bool HeavyBeat=>!FistBeat&&surgeonChain[cutIndex] is "AttackHeavySaw" or "AttackSawReturn" or "AttackHeavyCross";
        void PrepareCutAudio(){
            int tool=FistBeat?0:surgeonChain[cutIndex]=="AttackScalpel"?2:1;
            cutAudio.Begin(tool,HeavyBeat);
            sawWhooshPending=SawCut;
        }

        void SurgeonContact(){
            var player=tour.player;
            var target=player.transform.position;
            var d=Flat(target-transform.position);
            float forward=Vector3.Dot(d,strikeForward);
            if(RushingSurgeon){
                if(forward<0||forward>ChargeReach||Mathf.Abs(Vector3.Dot(d,transform.right))>ChargeWidth||
                   Vector3.Dot(target-strikeOrigin,strikeForward)>chargeLimit)return;
            }else if(d.magnitude>ArcReach||forward<ArcCos*d.magnitude)return;
            if(Mathf.Abs(target.y-transform.position.y)>1.05f||!Clear(target,.73f)||
               !Clear(target,player.Crouched?.75f:1.06f)||!tour.SoundPathOpen(transform.position))return;
            // Leave a dodge window before the next beat. Skip the brief flinch if a
            // long frame already consumed that window, so it cannot swallow the next hit.
            bool last=cutIndex==surgeonChain.Length-1;
            float damage=Pivoting?12:Offbeat?(cutIndex<2?6:cutIndex==2?8:15):RushingSurgeon?7:Hunting?(WideCut?10:7):8;
            float side=surgeonChain[cutIndex] switch {
                "AttackForceps" or "AttackSawReturn"=>-1,
                "AttackHeavySaw" when FistBeat=>-1,
                "AttackHeavySaw" when Pivoting=>1,
                "AttackHeavySaw"=>.35f,
                "AttackHeavyCross"=>0,
                _=>1
            };
            float stagger=last?(HeavyBeat?.44f:.32f):0;
            if(HeavyBeat&&!last){
                float available=CutAt(cutIndex+1)-attackTime-.10f;
                // The added half beat is time to react, not extra stun.
                float cap=Hunting?.28f:RushingSurgeon?.12f:.09f;
                if(available>=.06f)stagger=Mathf.Min(cap,available);
            }
            // Only the opening pair chains. The saw releases before either third-hit rhythm.
            bool counter=surgeonChain==counterCuts;
            float link=counter&&cutIndex==0?Mathf.Max(.001f,CutAt(1)-attackTime):0;
            float push=last?(RushingSurgeon?1.85f:HeavyBeat?1.65f:1.1f):0;
            if(player.ComboImpact(this,null,damage,stagger,last,side,HeavyBeat,push,counter?cutIndex:-1,link)){
                contact=true;
                heldCut=cutIndex;
                if(FistBeat||!SurgeonFoley(tour.cues,SawCut?"SurgeonSawHit":"SurgeonCut",SawCut?.42f:HeavyBeat?.48f:.38f))
                    cutAudio.Impact(tour.cues,true);
                CutImpactFX(target,side,HeavyBeat,last);
            }
        }

        void PoseSawSweep(){
            if(spotlight){PoseLeap();return;}
            if(Shoving){PoseShoveLeap();return;}
            if(attacking&&Pivoting){
                float sweep=Mathf.SmoothStep(0,1,(attackTime-.42f)/.36f);
                float amount=Mathf.SmoothStep(0,1,attackTime/.23f)*(1-Mathf.SmoothStep(0,1,(attackTime-.75f)/.25f));
                var chest=hip.Find("Chest");
                var saw=chest.Find("AuxR");
                float turn=Mathf.Lerp(1,-1,sweep)*amount;
                chest.rotation=Quaternion.AngleAxis(36*turn,Vector3.up)*chest.rotation;
                saw.rotation=Quaternion.AngleAxis(69*turn,Vector3.up)*saw.rotation;
                return;
            }
            if(!attacking)return;
            if(ChoreographedSaw)PoseSawChain();
            else if(surgeonChain!=null||throwingBottle)PoseSurgeonWeight();
        }

        bool TryPivot(){
            var d=Flat(tour.player.transform.position-transform.position);
            if(!SecondPhase||d.sqrMagnitude<.01f||tour.player.hp<=0||
               (Vector3.Dot(d,strikeForward)>0&&Mathf.Abs(Vector3.Dot(d,transform.right))<=ChargeWidth))return false;
            CancelBottle();
            pivotStart=transform.rotation;
            strikeOrigin=transform.position;
            strikeForward=d.normalized;
            surgeonChain=pivotCuts;
            cutIndex=0;
            attackTime=0;
            contact=false;
            Play("AttackHeavySaw",.08f,true);
            ArmCutWarning();
            sawSkid??=new SurgicalStroke(transform,3);
            sawSkid.Burst(strikeOrigin+transform.right*.62f+Vector3.up*.06f,Vector3.up,.82f);
            return true;
        }

        void AdvanceSurgeonCombo(float dt){
            if(Shoving){AdvanceShoveLeap(dt);return;}
            float previous=attackTime;
            float from=previous;
            attackTime+=dt;
            if(surgeonChain==staggerCuts&&previous<.94f&&attackTime>=.94f)
                SurgeonFoley(throat,"SurgeonFeint",.63f);
            // Split long frames at each impact so a hitch never skips or duplicates a cut.
            while(cutIndex<surgeonChain.Length){
                float at=CutAt(cutIndex);
                if(sawWhooshPending&&at-attackTime<=.17f){
                    sawWhooshPending=false;
                    if(!SurgeonFoley(throat,"SurgeonSawSwing",.63f))cutAudio.Swing(throat,0);
                }else if(!SawCut)cutAudio.Swing(throat,at-attackTime);
                if(attackTime<at)break;
                MoveSurgeon(from,at);
                from=at;
                SurgeonContact();
                ++cutIndex;
                if(cutIndex<surgeonChain.Length)PrepareCutAudio();
            }
            MoveSurgeon(from,attackTime);
            float last=CutAt(surgeonChain.Length-1);
            if(attackTime>=last&&surgeonStride!=null)surgeonStride.weight=Mathf.MoveTowards(surgeonStride.weight,0,dt*9);
            float warningEnd=PerCutWarning?last:RushingSurgeon?ChargeWindup:FirstCut;
            if(attackTime>=warningEnd&&previous<warningEnd)
                RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
            if(RushingSurgeon&&attackTime>=last+.08f&&previous<last+.08f&&TryPivot())return;
            if(attackTime>=last+(Pivoting?.42f:.32f)){
                attacking=false;
                CancelBottle();
                cooldown=RushingSurgeon||Pivoting?.83f:.64f;
                StartReturn(ChainReturn,heldCut==surgeonChain.Length-1);
                surgeonChain=null;
                Play("Idle",.09f);
                return;
            }
            int beat=0;
            while(beat<surgeonChain.Length-1&&attackTime>=CutAt(beat)+.073f)beat++;
            string clip=surgeonChain[beat];
            if(Motion!=clip){
                Motion=clip;
                clips.CrossFade(clip,.067f);
            }
            // Briefly hold only the striking pose. The movement, warning and dodge clocks
            // keep running and the clip catches up before the next wind-up.
            float t=attackTime-CutAt(beat);
            float release=beat==surgeonChain.Length-1?.32f:.073f;
            float hold=heldCut==beat?(beat==surgeonChain.Length-1?.055f:.029f):0;
            float follow=release*Mathf.InverseLerp(hold,release,t);
            if(ChoreographedSaw){
                // Leg and arm targets take over in LateUpdate. Let the clip follow through
                // on release so blending back to locomotion doesn't replay the wind-up.
                clips[clip].normalizedTime=.1f+.87f*Mathf.InverseLerp(0,.32f,attackTime-last);
                return;
            }
            float wind=beat==0?CutAt(0):CutAt(beat)-CutAt(beat-1)-.073f;
            // Load the weapon, hesitate just short of the trail, then commit.
            // Stretching the entire clip evenly makes the actual strike look slow.
            if(t<0&&CrossFinish&&beat>=2){
                float snap=beat==2?.14f:.21f;
                float load=Mathf.InverseLerp(-wind,-snap,t);
                clips[clip].normalizedTime=t < -snap?Mathf.SmoothStep(.12f,.29f,load):
                    Mathf.SmoothStep(.29f,.49f,1+t/snap);
                return;
            }
            clips[clip].normalizedTime=t<0?
                Mathf.Lerp(beat==0?.04f:.25f,.49f,1+t/wind):
                Mathf.Lerp(.49f,.96f,follow/.32f);
        }
    }

    public partial class HororaPlayer {
        internal bool ComboImpact(WardMonster source,AudioClip sound,float damage,float stagger,
                                  bool last=false,float? cutSide=null,bool heavyCut=false,
                                  float push=0,int beat=-1,float link=0){
            if(Dodging||tour.BlockMonsters||tour.Hidden||hp<=0)return false;
            // A link only bypasses its own hitstun, never a dodge or a missed hit test.
            bool linked=beat>0&&beat==nextLinkedHit&&source==chainAttacker&&Time.time<staggerUntil;
            if(Time.time<staggerUntil&&!linked)return false;
            // Consume the link even if a long frame also crossed the next dodge window.
            if(linked){staggerUntil=0;chainAttacker=null;}
            if(cutSide.HasValue){
                if(!tour.InSequence)KickHitCamera(damage+(last?12:4)+(heavyCut?3:0),cutSide.Value);
                WardDamage(sound,damage,last?.46f:.28f,cameraKick:false);
            }else WardDamage(sound,damage);
            if(hp<=0||ultimate)return true;
            if(push>0)BossPush(source,push,stagger);
            else if(link>0&&(beat==0||linked)){
                WardRecoil(source.transform.position,link+.045f);
                recoil=Vector3.zero;
                chainAttacker=source;
                nextLinkedHit=beat+1;
            }else if(stagger>0)WardRecoil(source.transform.position,stagger);
            return true;
        }
    }
}
